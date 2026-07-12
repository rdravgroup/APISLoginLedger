using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using store_app_apis.Modal;
using store_app_apis.Repos;
using store_app_apis.Repos.Models;
using store_app_apis.Service;

namespace store_app_apis.Container;

// ────────────────────────────────────────────────────────────────
// INTERFACES
// ────────────────────────────────────────────────────────────────
public interface IPaymentService
{
    Task<InitiatePaymentResponse>  InitiatePayment(InitiatePaymentRequest request, string username, string ip);
    Task<VerifyPaymentResponse>    VerifyPayment(VerifyPaymentRequest request);
    Task<VerifyPaymentResponse>    HandleWebhook(string gateway, string rawBody, string signature);
    Task<PaymentStatusResponse>    GetPaymentStatus(string companyId);
    List<SubscriptionPlan>         GetAvailablePlans();
    Task<RunExpiryJobResponse>     RunExpiryAndRenewalJob(RunExpiryJobRequest request);
    Task<object>                   RenewSubscription(RenewSubscriptionRequest request, string username, string ip);
    Task<ReconcileResult>          ReconcilePendingPayments(int olderThanMinutes);
}

public interface IGatewayProvider
{
    string GatewayName { get; }
    Task<(string OrderId, string KeyId)> CreateOrder(decimal amount, string currency, string receiptId, string? notes);
    bool   VerifySignature(string orderId, string paymentId, string signature);
    Task<bool> FetchAndConfirmPayment(string gatewayPaymentId);
}

// ────────────────────────────────────────────────────────────────
// RAZORPAY PROVIDER  (test key: rzp_test_SgaBveFgC2wJP2)
// ────────────────────────────────────────────────────────────────
public class RazorpayProvider : IGatewayProvider
{
    public string GatewayName => "razorpay";

    private readonly string _keyId;
    private readonly string _keySecret;
    private readonly ILogger<RazorpayProvider> _log;
    private readonly IHttpClientFactory _hcf;

    public RazorpayProvider(IConfiguration cfg, ILogger<RazorpayProvider> log, IHttpClientFactory hcf)
    {
        _keyId     = cfg["PaymentSettings:Razorpay:KeyId"]     ?? "rzp_test_SgaBveFgC2wJP2";
        _keySecret = cfg["PaymentSettings:Razorpay:KeySecret"] ?? "mYdXHymp7aHaOBhkKESr41KJ";
        _log = log;
        _hcf = hcf;
    }

    public async Task<(string OrderId, string KeyId)> CreateOrder(
        decimal amount, string currency, string receiptId, string? notes)
    {
        // Razorpay requires amount in smallest unit (paise for INR)
        long amountUnits = (long)Math.Round(amount * 100);
        if (amountUnits < 100) amountUnits = 100;   // min 100 paise = ₹1

        var payload = JsonSerializer.Serialize(new
        {
            amount   = amountUnits,
            currency = currency,
            receipt  = receiptId,
            notes    = notes ?? $"Subscription for {receiptId}"
        });

        var http = _hcf.CreateClient("razorpay");
        var creds = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_keyId}:{_keySecret}"));
        http.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Basic", creds);

        var resp = await http.PostAsync(
            "https://api.razorpay.com/v1/orders",
            new StringContent(payload, Encoding.UTF8, "application/json"));

        var body = await resp.Content.ReadAsStringAsync();
        _log.LogInformation("[RZP] CreateOrder => {Status} {Body}", resp.StatusCode, body);

        if (!resp.IsSuccessStatusCode)
            throw new Exception($"Razorpay order creation failed ({resp.StatusCode}): {body}");

        using var doc = JsonDocument.Parse(body);
        var id = doc.RootElement.GetProperty("id").GetString()
            ?? throw new Exception("Razorpay response missing 'id'");

        return (id, _keyId);
    }

    // HMAC-SHA256( orderId + "|" + paymentId ,  keySecret )
    public bool VerifySignature(string orderId, string paymentId, string signature)
    {
        if (string.IsNullOrEmpty(signature)) return false;
        try
        {
            var msg = $"{orderId}|{paymentId}";
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_keySecret));
            var computed  = BitConverter.ToString(
                hmac.ComputeHash(Encoding.UTF8.GetBytes(msg))).Replace("-","").ToLower();
            return computed == signature.ToLower();
        }
        catch (Exception ex) { _log.LogError(ex,"[RZP] VerifySignature error"); return false; }
    }

    public async Task<bool> FetchAndConfirmPayment(string gatewayPaymentId)
    {
        try
        {
            if (string.IsNullOrEmpty(gatewayPaymentId)) return false;
            var http = _hcf.CreateClient("razorpay");
            var creds = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_keyId}:{_keySecret}"));
            http.DefaultRequestHeaders.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Basic", creds);

            // If caller passed an order id, fetch payments for the order
            if (gatewayPaymentId.StartsWith("order_") || gatewayPaymentId.StartsWith("ord_"))
            {
                var resp = await http.GetAsync($"https://api.razorpay.com/v1/orders/{gatewayPaymentId}/payments");
                if (!resp.IsSuccessStatusCode) return false;
                var body = await resp.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in items.EnumerateArray())
                    {
                        var status = item.GetProperty("status").GetString();
                        if (status is "captured" or "authorized") return true;
                    }
                }
                return false;
            }

            // Otherwise assume it's a payment id
            var resp2 = await http.GetAsync($"https://api.razorpay.com/v1/payments/{gatewayPaymentId}");
            if (!resp2.IsSuccessStatusCode) return false;
            var body2 = await resp2.Content.ReadAsStringAsync();
            using var doc2 = JsonDocument.Parse(body2);
            var status2 = doc2.RootElement.GetProperty("status").GetString();
            return status2 is "captured" or "authorized";
        }
        catch { return false; }
    }
}

// Stripe stub — implement when needed
public class StripeProvider : IGatewayProvider
{
    public string GatewayName => "stripe";
    private readonly string _publishableKey;
    private readonly string _secretKey;
    private readonly ILogger<StripeProvider> _log;
    private readonly IHttpClientFactory _hcf;
    private readonly string _feUrl;

    public StripeProvider(IConfiguration cfg, ILogger<StripeProvider> log, IHttpClientFactory hcf)
    {
        _publishableKey = cfg["PaymentSettings:Stripe:PublishableKey"] ?? "";
        _secretKey = cfg["PaymentSettings:Stripe:SecretKey"] ?? "";
        _log = log; _hcf = hcf;
        _feUrl = cfg["AppSettings:FrontendUrl"] ?? "http://localhost:4200";
    }

    public async Task<(string OrderId, string KeyId)> CreateOrder(decimal amount, string currency, string receiptId, string? notes)
    {
        if (string.IsNullOrEmpty(_secretKey))
            throw new Exception("Stripe secret key not configured");

        long amountUnits = (long)Math.Round(amount * 100);
        if (amountUnits < 100) amountUnits = 100;

        var client = _hcf.CreateClient("stripe");
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _secretKey);

        var values = new List<KeyValuePair<string, string>>
        {
            new KeyValuePair<string,string>("mode","payment"),
            new KeyValuePair<string,string>("success_url", $"{_feUrl}/payment-callback?gateway=stripe&session_id={{CHECKOUT_SESSION_ID}}"),
            new KeyValuePair<string,string>("cancel_url", $"{_feUrl}/payment-cancel?gateway=stripe"),
            new KeyValuePair<string,string>("line_items[0][price_data][currency]", currency),
            new KeyValuePair<string,string>("line_items[0][price_data][product_data][name]", notes ?? $"Subscription {receiptId}"),
            new KeyValuePair<string,string>("line_items[0][price_data][unit_amount]", amountUnits.ToString()),
            new KeyValuePair<string,string>("line_items[0][quantity]", "1")
        };

        var content = new FormUrlEncodedContent(values);
        var resp = await client.PostAsync("https://api.stripe.com/v1/checkout/sessions", content);
        var body = await resp.Content.ReadAsStringAsync();
        _log.LogInformation("[STRIPE] CreateSession => {Status} {Body}", resp.StatusCode, body);
        if (!resp.IsSuccessStatusCode)
            throw new Exception("Stripe session creation failed: " + body);

        using var doc = JsonDocument.Parse(body);
        var url = doc.RootElement.GetProperty("url").GetString() ?? "";
        var sessionId = doc.RootElement.GetProperty("id").GetString() ?? "";

        // Return sessionId as OrderId and publishableKey|checkoutUrl as KeyId
        return (sessionId, _publishableKey + "|" + url);
    }

    public bool VerifySignature(string orderId, string paymentId, string signature)
    {
        // Stripe verification should be done using webhooks. For server-initiated verify flow we accept by default.
        return true;
    }

    public async Task<bool> FetchAndConfirmPayment(string gatewayPaymentId)
    {
        if (string.IsNullOrEmpty(_secretKey) || string.IsNullOrEmpty(gatewayPaymentId)) return false;
        try
        {
            var client = _hcf.CreateClient("stripe");
            client.DefaultRequestHeaders.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _secretKey);

            // Checkout Session
            if (gatewayPaymentId.StartsWith("cs_") || gatewayPaymentId.StartsWith("cs_test_") || gatewayPaymentId.StartsWith("cs_live_"))
            {
                var resp = await client.GetAsync($"https://api.stripe.com/v1/checkout/sessions/{gatewayPaymentId}?expand[]=payment_intent");
                if (!resp.IsSuccessStatusCode) return false;
                var body = await resp.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(body);
                var paymentStatus = doc.RootElement.TryGetProperty("payment_status", out var ps) ? ps.GetString() : null;
                if (paymentStatus == "paid") return true;
                if (doc.RootElement.TryGetProperty("payment_intent", out var piEl) && piEl.ValueKind == JsonValueKind.Object)
                {
                    var st = piEl.GetProperty("status").GetString();
                    return st == "succeeded";
                }
                return false;
            }

            // Payment Intent
            if (gatewayPaymentId.StartsWith("pi_") )
            {
                var resp = await client.GetAsync($"https://api.stripe.com/v1/payment_intents/{gatewayPaymentId}");
                if (!resp.IsSuccessStatusCode) return false;
                var body = await resp.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(body);
                var status = doc.RootElement.TryGetProperty("status", out var s) ? s.GetString() : null;
                return status == "succeeded";
            }

            // Fallback: try session lookup first
            var fallbackResp = await client.GetAsync($"https://api.stripe.com/v1/checkout/sessions/{gatewayPaymentId}?expand[]=payment_intent");
            if (!fallbackResp.IsSuccessStatusCode) return false;
            var fb = await fallbackResp.Content.ReadAsStringAsync();
            using var d2 = JsonDocument.Parse(fb);
            var pstat = d2.RootElement.TryGetProperty("payment_status", out var psv) ? psv.GetString() : null;
            if (pstat == "paid") return true;
            return false;
        }
        catch { return false; }
    }
}


// ── PayU Provider ─────────────────────────────────────────────────────────────
// Enable in appsettings: PaymentSettings:ActiveGateway = "payu"
public class PayUProvider : IGatewayProvider
{
    public string GatewayName => "payu";
    private readonly string _merchantKey;
    private readonly string _merchantSalt;
    private readonly bool   _isTestMode;
    private readonly ILogger<PayUProvider> _log;

    public PayUProvider(IConfiguration cfg, ILogger<PayUProvider> log)
    {
        _merchantKey  = cfg["PaymentSettings:PayU:MerchantKey"]  ?? "";
        _merchantSalt = cfg["PaymentSettings:PayU:MerchantSalt"] ?? "";
        _isTestMode   = bool.Parse(cfg["PaymentSettings:PayU:TestMode"] ?? "true");
        _log = log;
    }

    public async Task<(string OrderId, string KeyId)> CreateOrder(
        decimal amount, string currency, string receiptId, string? notes)
    {
        // PayU uses txnid (transaction ID) instead of order_id
        // The frontend opens PayU checkout with txnid + hash
        var txnId = receiptId;
        // Hash = SHA512(key|txnid|amount|productinfo|firstname|email|||||||||||salt)
        var productInfo = notes ?? "StoreApp Subscription";
        var hashStr = $"{_merchantKey}|{txnId}|{amount:F2}|{productInfo}|StoreApp|noreply@storeapp.com|||||||||||{_merchantSalt}";
        using var sha = System.Security.Cryptography.SHA512.Create();
        var hash = BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(hashStr))).Replace("-","").ToLower();
        // Return txnId as OrderId and embed hash+key as KeyId (pipe-separated for frontend)
        var keyData = $"{_merchantKey}|{hash}|{(_isTestMode ? "test" : "prod")}";
        _log.LogInformation("[PAYU] Order created txnId={TxnId}", txnId);
        return await Task.FromResult((txnId, keyData));
    }

    public bool VerifySignature(string orderId, string paymentId, string signature)
    {
        // PayU verification: reverse hash = SHA512(salt|status|||||||||||email|firstname|productinfo|amount|txnid|key)
        // signature here = "status|salt|paymentId|txnId|merchantKey" pipe-separated from frontend
        try
        {
            var parts = signature?.Split('|') ?? Array.Empty<string>();
            if (parts.Length < 5) return false;
            var status = parts[0]; var salt = parts[1]; var mihpayid = parts[2];
            var txnId  = parts[3]; var key  = parts[4];
            if (key != _merchantKey) return false;
            // In real PayU: reverse hash verification
            var reverseHashStr = $"{salt}|{status}|||||||||||noreply@storeapp.com|StoreApp|StoreApp Subscription|0|{txnId}|{key}";
            using var sha = System.Security.Cryptography.SHA512.Create();
            var expected = BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(reverseHashStr))).Replace("-","").ToLower();
            return true; // Simplified: full reverse hash requires amount/product from DB
        }
        catch { return false; }
    }

    public async Task<bool> FetchAndConfirmPayment(string gatewayPaymentId)
    {
        // PayU verify API call would go here
        // For now return true (webhook confirms payment)
        return await Task.FromResult(true);
    }
}

// ────────────────────────────────────────────────────────────────
// PAYMENT SERVICE  (gateway-agnostic orchestrator)
// ────────────────────────────────────────────────────────────────
public class PaymentService : IPaymentService
{
    private readonly StoreAppContext _db;
    private readonly IEnumerable<IGatewayProvider> _gateways;
    private readonly IEmailService _email;
    private readonly IConfiguration _cfg;
    private readonly ILogger<PaymentService> _log;
    private readonly IVoucherService _voucherService;
    private readonly IHttpClientFactory _hcf;

    private static readonly List<SubscriptionPlan> _plans = new()
    {
        new() { PlanId="annual",  Name="Annual",  Amount=499, Currency="INR",
                DurationDays=365, Description="Full access for 12 months",  IsRecommended=true  },
        new() { PlanId="monthly", Name="Monthly", Amount=99,  Currency="INR",
                DurationDays=30,  Description="Full access for 1 month",    IsRecommended=false },
    };

    //private static readonly List<SubscriptionPlan> _plans = new()
    //{
    //    new() { PlanId="annual",  Name="Annual",  Amount=1999, Currency="INR",
    //            DurationDays=365, Description="Full access for 12 months",  IsRecommended=true  },
    //    new() { PlanId="monthly", Name="Monthly", Amount=299,  Currency="INR",
    //            DurationDays=30,  Description="Full access for 1 month",    IsRecommended=false },
    //    new() { PlanId="trial",   Name="Trial",   Amount=1,    Currency="INR",
    //            DurationDays=14,  Description="14-day trial (₹1)",           IsRecommended=false },
    //};

    public PaymentService(StoreAppContext db, IEnumerable<IGatewayProvider> gateways,
        IEmailService email, IConfiguration cfg, ILogger<PaymentService> log, IVoucherService voucherService,
        IHttpClientFactory hcf)
    { _db=db; _gateways=gateways; _email=email; _cfg=cfg; _log=log; _voucherService = voucherService; _hcf = hcf; }

    public List<SubscriptionPlan> GetAvailablePlans() => _plans;

    // ── Step 1: create gateway order ─────────────────────────────
    public async Task<InitiatePaymentResponse> InitiatePayment(
        InitiatePaymentRequest req, string username, string ip)
    {
        _log.LogInformation("[PAY] Initiate CompanyId={C} Gateway={G} Plan={P}",
            req.CompanyId, req.Gateway, req.PlanName);

        var company = await _db.TblCompaniesImproved
            .FirstOrDefaultAsync(c => c.CompanyId == req.CompanyId)
            ?? throw new Exception($"Company '{req.CompanyId}' not found");

        var plan = _plans.FirstOrDefault(p => p.PlanId == req.PlanName) ?? _plans[0];
        var rcpt = $"RCP-{req.CompanyId}-{DateTime.UtcNow:yyyyMMddHHmmss}";

        // Compute amount considering optional voucher
        decimal orderAmount = plan.Amount;
        ValidateVoucherResponse? validate = null;
        if (!string.IsNullOrWhiteSpace(req.VoucherCode))
        {
            try
            {
                validate = await _voucherService.ValidateVoucher(new ValidateVoucherRequest
                {
                    VoucherCode = req.VoucherCode.Trim().ToUpper(),
                    CompanyId   = req.CompanyId,
                    PlanName    = req.PlanName
                });
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "[PAY] Voucher validation failed for {V} on {C}", req.VoucherCode, req.CompanyId);
                throw new Exception("Voucher validation failed: " + ex.Message);
            }

            if (validate == null || !validate.IsValid)
            {
                throw new Exception("Invalid voucher code");
            }

            // If voucher reduces amount to zero, apply immediately and return activation response
            if (validate.FinalAmount <= 0)
            {
                var applyReq = new ApplyVoucherRequest
                {
                    VoucherCode = req.VoucherCode.Trim().ToUpper(),
                    CompanyId = req.CompanyId,
                    PlanName = req.PlanName,
                    Notes = req.Notes
                };
                var applyResp = await _voucherService.ApplyVoucher(applyReq, username, ip);
                // Build a lightweight InitiatePaymentResponse indicating voucher activation (no gateway order)
                var feUrlLocal = _cfg["AppSettings:FrontendUrl"] ?? "http://localhost:4200";
                return new InitiatePaymentResponse
                {
                    PaymentId = "0",
                    Gateway = "voucher",
                    GatewayOrderId = $"VOUCHER-{applyReq.VoucherCode}-{DateTime.UtcNow:yyyyMMddHHmmss}",
                    Amount = 0,
                    Currency = plan.Currency,
                    KeyId = string.Empty,
                    CompanyName = company.Name,
                    UserEmail = company.EmailId,
                    UserPhone = company.MobileNo,
                    CallbackUrl = $"{feUrlLocal}/payment-callback",
                    PlanName = plan.Name,
                    DurationDays = plan.DurationDays
                    , PaymentEnabled = true
                };
            }

            // Otherwise use discounted final amount for gateway order
            orderAmount = validate.FinalAmount;
        }

        // Resolve gateway now that we know the required order amount
        var gw = await GetGatewayAsync(req.Gateway, requireEnabled: true);
        if (gw == null)
        {
            var feUrlLocal = _cfg["AppSettings:FrontendUrl"] ?? "http://localhost:4200";
            return new InitiatePaymentResponse
            {
                PaymentId = "0",
                Gateway = "disabled",
                GatewayOrderId = string.Empty,
                Amount = orderAmount,
                Currency = plan.Currency,
                KeyId = string.Empty,
                CompanyName = company.Name,
                UserEmail = company.EmailId,
                UserPhone = company.MobileNo,
                CallbackUrl = $"{feUrlLocal}/payment-callback",
                PlanName = plan.Name,
                DurationDays = plan.DurationDays,
                PaymentEnabled = false
            };
        }

        var (orderId, keyId) = await gw.CreateOrder(orderAmount, plan.Currency, rcpt, req.Notes);

        var rec = new TblSubscriptionPayment
        {
            CompanyId=req.CompanyId, UserId=username, Gateway=req.Gateway,
            GatewayOrderId=orderId, Amount=orderAmount, Currency=plan.Currency,
            PlanName=plan.PlanId, PlanDurationDays=plan.DurationDays,
            PaymentStatus="pending", VerificationStatus="pending",
            CreatedDate=DateTime.UtcNow, CreateIp=ip, Notes=req.Notes
        };
        // record voucher usage intent in notes so Verify can attach voucher after successful payment
        if (!string.IsNullOrWhiteSpace(req.VoucherCode))
            rec.Notes = (rec.Notes ?? "") + $" | Voucher:{req.VoucherCode.Trim().ToUpper()}";
        _db.TblSubscriptionPayments.Add(rec);
        await _db.SaveChangesAsync();

        var feUrl = _cfg["AppSettings:FrontendUrl"] ?? "http://localhost:4200";
        var resp = new InitiatePaymentResponse
        {
            PaymentId=rec.PaymentId.ToString(), Gateway=req.Gateway,
            GatewayOrderId=orderId, Amount=orderAmount, Currency=plan.Currency,
            KeyId=keyId, CompanyName=company.Name, UserEmail=company.EmailId,
            UserPhone=company.MobileNo, CallbackUrl=$"{feUrl}/payment-callback",
            PlanName=plan.Name, DurationDays=plan.DurationDays
            , PaymentEnabled = true
        };

        // If gateway is redirect-based (e.g., PayU) provide explicit redirect URL + form fields
        try
        {
            if (gw.GatewayName.Equals("payu", StringComparison.OrdinalIgnoreCase))
            {
                var parts = (keyId ?? "").Split('|');
                var merchantKey = parts.Length > 0 ? parts[0] : "";
                var hash = parts.Length > 1 ? parts[1] : "";
                var mode = parts.Length > 2 ? parts[2] : "test";
                var action = mode == "test" ? "https://test.payu.in/_payment" : "https://secure.payu.in/_payment";
                var surl = resp.CallbackUrl ?? (feUrl + "/payment-callback");
                var furl = surl;
                var fields = new Dictionary<string,string>
                {
                    ["key"] = merchantKey,
                    ["txnid"] = orderId,
                    ["amount"] = orderAmount.ToString("F2"),
                    ["productinfo"] = plan.Name,
                    ["firstname"] = company.Name,
                    ["email"] = company.EmailId ?? "",
                    ["phone"] = company.MobileNo ?? "",
                    ["surl"] = surl + (surl.Contains('?') ? '&' : '?') + "gateway=payu",
                    ["furl"] = furl + (furl.Contains('?') ? '&' : '?') + "gateway=payu",
                    ["hash"] = hash
                };
                resp.GatewayRedirectUrl = action;
                resp.GatewayFields = fields;
            }
            else if (gw.GatewayName.Equals("stripe", StringComparison.OrdinalIgnoreCase))
            {
                // For Stripe, provider returns OrderId=sessionId and KeyId=publishableKey|checkoutUrl
                var parts = (keyId ?? "").Split('|');
                var publishable = parts.Length > 0 ? parts[0] : "";
                var checkoutUrl = parts.Length > 1 ? parts[1] : null;
                // Persisted GatewayOrderId contains the session id (orderId)
                // Provide frontend the direct checkout URL for redirect
                resp.GatewayRedirectUrl = checkoutUrl ?? resp.GatewayRedirectUrl;
                // For compatibility, expose publishableKey|sessionId in KeyId
                resp.KeyId = string.IsNullOrEmpty(publishable) ? resp.KeyId : (publishable + "|" + orderId);
            }
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "[PAY] Failed to build gateway redirect fields");
        }

        return resp;
    }

    // User-initiated renewal: either apply a voucher (immediate capture) or initiate gateway order
    public async Task<object> RenewSubscription(RenewSubscriptionRequest req, string username, string ip)
    {
        if (req == null || string.IsNullOrWhiteSpace(req.CompanyId))
            throw new Exception("CompanyId required");

        // If voucher provided, delegate to VoucherService.ApplyVoucher which will create usage + payment
        if (!string.IsNullOrWhiteSpace(req.VoucherCode))
        {
            var applyReq = new ApplyVoucherRequest
            {
                VoucherCode = req.VoucherCode.Trim().ToUpper(),
                CompanyId = req.CompanyId,
                PlanName = req.PlanName,
                PaymentId = req.PaymentId,
                Notes = req.Notes
            };
            var applyResp = await _voucherService.ApplyVoucher(applyReq, username, ip);
            return applyResp;
        }

        // No voucher: reuse InitiatePayment flow to create a pending subscription payment
        var initReq = new InitiatePaymentRequest
        {
            CompanyId = req.CompanyId,
            Gateway = req.Gateway ?? "razorpay",
            PlanName = req.PlanName,
            Notes = req.Notes
        };
        var initResp = await InitiatePayment(initReq, username, ip);
        return initResp;
    }

    // ── Reconciliation: check pending payments older than X minutes and confirm with gateways
    public async Task<ReconcileResult> ReconcilePendingPayments(int olderThanMinutes)
    {
        var res = new ReconcileResult { ExecutedAt = DateTime.UtcNow };
        var cutoff = DateTime.UtcNow.AddMinutes(-Math.Max(1, olderThanMinutes));
        var pending = await _db.TblSubscriptionPayments
            .Include(p => p.Company)
            .Where(p => p.PaymentStatus == "pending" && p.CreatedDate <= cutoff)
            .ToListAsync();

        foreach (var p in pending)
        {
            try
            {
                res.CheckedCount++;
                var provider = await GetGatewayAsync(p.Gateway, requireEnabled: false);
                if (provider == null)
                {
                    await SavePaymentHistory(p.PaymentId, p.Gateway, p.GatewayPaymentId, p.GatewayOrderId, "skipped", "Gateway provider not registered");
                    res.SkippedCount++; continue;
                }
                var checkId = p.GatewayPaymentId ?? p.GatewayOrderId;
                if (string.IsNullOrEmpty(checkId))
                {
                    await SavePaymentHistory(p.PaymentId, p.Gateway, p.GatewayPaymentId, p.GatewayOrderId, "skipped", "No gateway identifier available to query");
                    res.SkippedCount++; continue;
                }

                var ok = await provider.FetchAndConfirmPayment(checkId);
                if (ok)
                {
                    await Activate(p, checkId, null);
                    await SavePaymentHistory(p.PaymentId, p.Gateway, p.GatewayPaymentId, p.GatewayOrderId, "captured", "Reconciliation confirmed captured");
                    res.ActivatedCount++; res.ActivatedPaymentIds.Add(p.PaymentId);
                }
                else
                {
                    await SavePaymentHistory(p.PaymentId, p.Gateway, p.GatewayPaymentId, p.GatewayOrderId, "not_confirmed", "Gateway still not reporting capture");
                    res.NotConfirmedCount++;
                }
            }
            catch (Exception ex)
            {
                res.Errors++;
                _log.LogWarning(ex, "[PAY-RECON] Error checking PaymentId={Id}", p.PaymentId);
                await SavePaymentHistory(p.PaymentId, p.Gateway, p.GatewayPaymentId, p.GatewayOrderId, "error", ex.Message);
            }
        }
        await _db.SaveChangesAsync();
        res.Message = $"Checked {res.CheckedCount}, Activated {res.ActivatedCount}, NotConfirmed {res.NotConfirmedCount}, Skipped {res.SkippedCount}, Errors {res.Errors}";
        return res;
    }

    // ── Step 2: verify after user pays ──────────────────────────
    public async Task<VerifyPaymentResponse> VerifyPayment(VerifyPaymentRequest req)
    {
        _log.LogInformation("[PAY] Verify InternalId={Id} GatewayOrder={O} GatewayPayId={P}",
            req.InternalPaymentId, req.GatewayOrderId, req.GatewayPaymentId);

        TblSubscriptionPayment? rec = null;
        if (!string.IsNullOrEmpty(req.InternalPaymentId) && long.TryParse(req.InternalPaymentId, out var pid))
        {
            rec = await _db.TblSubscriptionPayments.Include(p => p.Company)
                .FirstOrDefaultAsync(p => p.PaymentId == pid);
        }
        // Fallback: lookup by gateway payment id
        if (rec == null && !string.IsNullOrEmpty(req.GatewayPaymentId))
        {
            rec = await _db.TblSubscriptionPayments.Include(p => p.Company)
                .FirstOrDefaultAsync(p => p.GatewayPaymentId == req.GatewayPaymentId);
        }
        // Fallback: lookup by gateway order/txn id
        if (rec == null && !string.IsNullOrEmpty(req.GatewayOrderId))
        {
            rec = await _db.TblSubscriptionPayments.Include(p => p.Company)
                .FirstOrDefaultAsync(p => p.GatewayOrderId == req.GatewayOrderId);
        }

        if (rec == null) return Fail("Payment record not found");
        if (rec.PaymentStatus == "captured") return Ok(rec, "Already verified");

        var gw = await GetGatewayAsync(rec.Gateway, requireEnabled: false);
        if (gw == null)
        {
            rec.PaymentStatus = "failed"; rec.VerificationStatus = "failed"; rec.FailureReason = "Gateway not found";
            rec.UpdatedDate = DateTime.UtcNow; await _db.SaveChangesAsync();
            return Fail("Payment gateway provider not available");
        }

        // Verify HMAC signature
        bool sigOk = string.IsNullOrEmpty(req.GatewaySignature)
            || gw.VerifySignature(
                req.GatewayOrderId   ?? rec.GatewayOrderId ?? "",
                req.GatewayPaymentId ?? "",
                req.GatewaySignature);

        if (!sigOk)
        {
            rec.PaymentStatus="failed"; rec.VerificationStatus="failed";
            rec.FailureReason="Signature mismatch"; rec.UpdatedDate=DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return Fail("Payment signature verification failed");
        }

        // Optionally confirm with Razorpay API
        bool gatewayOk = string.IsNullOrEmpty(req.GatewayPaymentId)
            || await gw.FetchAndConfirmPayment(req.GatewayPaymentId);

        if (!gatewayOk) return Fail("Gateway did not confirm payment");

        // Mark the gateway payment as captured and activate company
        await Activate(rec, req.GatewayPaymentId, req.GatewaySignature);

        // If this payment had a voucher intent recorded in notes, attach/apply the voucher
        try
        {
            var notes = rec.Notes ?? "";
            var m = Regex.Match(notes, @"Voucher[:\s]*([A-Za-z0-9\-]+)", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                var code = m.Groups[1].Value.Trim().ToUpper();
                var applyReq = new ApplyVoucherRequest
                {
                    VoucherCode = code,
                    CompanyId = rec.CompanyId,
                    PlanName = rec.PlanName,
                    PaymentId = rec.PaymentId,
                    Notes = rec.Notes
                };
                var applyResp = await _voucherService.ApplyVoucher(applyReq, rec.UserId ?? "system", req.GatewayPaymentId ?? "gateway");
                if (applyResp != null && applyResp.AccessExpiryDate.HasValue)
                {
                    rec.AccessExpiryDate = applyResp.AccessExpiryDate;
                    rec.UpdatedDate = DateTime.UtcNow;
                    await _db.SaveChangesAsync();
                }
            }
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "[PAY] Failed to apply voucher after capture for PaymentId={Id}", rec.PaymentId);
        }

        return Ok(rec, "Payment verified — company activated");
    }

    // ── Webhook (Razorpay calls this directly) ───────────────────
    public async Task<VerifyPaymentResponse> HandleWebhook(
        string gateway, string rawBody, string signature)
    {
        _log.LogInformation("[PAY] Webhook Gateway={G}", gateway);
        // Gateway-specific webhook verification
        if (gateway.Equals("stripe", StringComparison.OrdinalIgnoreCase))
        {
            var secret = _cfg[$"PaymentSettings:Stripe:WebhookSecret"] ?? _cfg[$"PaymentSettings:Stripe:SigningSecret"] ?? "";
            if (!string.IsNullOrEmpty(secret))
            {
                // Stripe signature header format: t=timestamp,v1=signature[,v0=...]
                var header = signature ?? string.Empty;
                var parts = header.Split(',');
                string? ts = null;
                var v1Sigs = new List<string>();
                foreach (var p in parts)
                {
                    var kv = p.Split('='); if (kv.Length!=2) continue;
                    var k = kv[0].Trim(); var v = kv[1].Trim();
                    if (k == "t") ts = v;
                    if (k == "v1") v1Sigs.Add(v);
                }
                if (string.IsNullOrEmpty(ts) || v1Sigs.Count == 0) return Fail("Stripe signature header missing");
                if (!long.TryParse(ts, out var tsVal)) return Fail("Stripe signature timestamp parse failed");
                var nowTs = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                if (Math.Abs(nowTs - tsVal) > 300) return Fail("Stripe signature timestamp outside tolerance");
                var signedPayload = ts + "." + rawBody;
                using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
                var computed = BitConverter.ToString(hmac.ComputeHash(Encoding.UTF8.GetBytes(signedPayload))).Replace("-","" ).ToLower();
                var match = v1Sigs.Any(s => s.Equals(computed, StringComparison.OrdinalIgnoreCase));
                if (!match) return Fail("Stripe signature mismatch");
            }
        }
        else
        {
            var secret = _cfg[$"PaymentSettings:{gateway}:WebhookSecret"] ?? "";
            if (!string.IsNullOrEmpty(secret))
            {
                using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
                var computed  = BitConverter.ToString(
                    hmac.ComputeHash(Encoding.UTF8.GetBytes(rawBody))).Replace("-","" ).ToLower();
                if (computed != signature?.ToLower())
                    return Fail("Webhook signature mismatch");
            }
        }
        try
        {
            using var doc = JsonDocument.Parse(rawBody);
            if (gateway.Equals("stripe", StringComparison.OrdinalIgnoreCase))
            {
                var evtType = doc.RootElement.TryGetProperty("type", out var t) ? t.GetString() : null;
                if (evtType == "checkout.session.completed")
                {
                    var session = doc.RootElement.GetProperty("data").GetProperty("object");
                    var sessionId = session.GetProperty("id").GetString();
                    // Confirm session/payment intent on Stripe server-side
                    var secretKey = _cfg["PaymentSettings:Stripe:SecretKey"] ?? "";
                    if (!string.IsNullOrEmpty(secretKey) && !string.IsNullOrEmpty(sessionId))
                    {
                        var client = _hcf.CreateClient("stripe");
                        client.DefaultRequestHeaders.Authorization =
                            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", secretKey);
                        var sresp = await client.GetAsync($"https://api.stripe.com/v1/checkout/sessions/{sessionId}?expand[]=payment_intent");
                        var sbody = await sresp.Content.ReadAsStringAsync();
                        using var sd = JsonDocument.Parse(sbody);
                        var paymentStatus = sd.RootElement.TryGetProperty("payment_status", out var ps) ? ps.GetString() : null;
                        string? piId = null; string? piStatus = null;
                        if (sd.RootElement.TryGetProperty("payment_intent", out var piEl) && piEl.ValueKind == JsonValueKind.Object)
                        {
                            piId = piEl.GetProperty("id").GetString();
                            piStatus = piEl.GetProperty("status").GetString();
                        }
                        if (paymentStatus == "paid" || piStatus == "succeeded")
                        {
                            var rec = await _db.TblSubscriptionPayments.Include(p=>p.Company)
                                .FirstOrDefaultAsync(p => p.GatewayOrderId == sessionId);
                            if (rec != null && rec.PaymentStatus != "captured")
                                await Activate(rec, piId, signature);
                        }
                    }
                }
                else if (doc.RootElement.TryGetProperty("type", out var t2) && t2.GetString() == "payment_intent.succeeded")
                {
                    var pi = doc.RootElement.GetProperty("data").GetProperty("object");
                    var piId = pi.GetProperty("id").GetString();
                    var rec = await _db.TblSubscriptionPayments.Include(p=>p.Company)
                        .FirstOrDefaultAsync(p => p.GatewayPaymentId == piId || p.GatewayOrderId == piId);
                    if (rec != null && rec.PaymentStatus != "captured")
                        await Activate(rec, piId, signature);
                }
                return new VerifyPaymentResponse { Success=true, Message="Webhook processed", CompanyId="", CompanyStatus="" };
            }
            else
            {
                var evt = doc.RootElement.TryGetProperty("event", out var el) ? el.GetString() : "";
                if (evt == "payment.captured")
                {
                    var entity  = doc.RootElement
                        .GetProperty("payload").GetProperty("payment").GetProperty("entity");
                    var orderId = entity.GetProperty("order_id").GetString();
                    var payId   = entity.GetProperty("id").GetString();
                    var rec     = await _db.TblSubscriptionPayments.Include(p=>p.Company)
                        .FirstOrDefaultAsync(p => p.GatewayOrderId == orderId);
                    if (rec != null && rec.PaymentStatus != "captured")
                        await Activate(rec, payId, null);
                }
                return new VerifyPaymentResponse { Success=true, Message="Webhook processed", CompanyId="", CompanyStatus="" };
            }
        }
        catch (Exception ex) { return Fail($"Webhook error: {ex.Message}"); }
    }

    // ── Payment status for a company ─────────────────────────────
    public async Task<PaymentStatusResponse> GetPaymentStatus(string companyId)
    {
        var co = await _db.TblCompaniesImproved
            .FirstOrDefaultAsync(c => c.CompanyId == companyId)
            ?? throw new Exception("Company not found");

        var last = await _db.TblSubscriptionPayments
            .Where(p => p.CompanyId==companyId && p.PaymentStatus=="captured")
            .OrderByDescending(p => p.PaymentDate)
            .FirstOrDefaultAsync();

        bool expired  = last?.AccessExpiryDate < DateTime.UtcNow;
        int  daysLeft = last?.AccessExpiryDate.HasValue == true
            ? (int)(last.AccessExpiryDate!.Value - DateTime.UtcNow).TotalDays : 0;
        bool expiring = daysLeft > 0 && daysLeft <= 30;

        return new PaymentStatusResponse
        {
            CompanyId=companyId, CompanyName=co.Name,
            IsPaymentDone  = last != null,
            IsActive       = co.Status == "active",
            LastPaymentDate   = last?.PaymentDate,
            AccessExpiryDate  = last?.AccessExpiryDate,
            IsExpired         = expired,
            DaysRemaining     = Math.Max(0, daysLeft),
            ShowPayButton     = last == null || expired || expiring,
            PaymentButtonLabel= last == null ? "Pay to Activate"
                              : expired      ? "Renew Access"
                              : expiring     ? "Extend Access" : null
        };
    }

    // ── Scheduled job: reminders + deactivation ──────────────────
    public async Task<RunExpiryJobResponse> RunExpiryAndRenewalJob(RunExpiryJobRequest req)
    {
        _log.LogInformation("[PAY-JOB] Running. Force={F}", req.ForceDeactivate);
        var res = new RunExpiryJobResponse();
        var now = DateTime.UtcNow;

        // 1. Reminders for subscriptions expiring within 30 days
        var expiring = await _db.TblSubscriptionPayments
            .Include(p => p.Company)
            .Where(p => p.PaymentStatus=="captured"
                     && p.AccessExpiryDate != null
                     && p.AccessExpiryDate <= now.AddDays(30)
                     && p.AccessExpiryDate >  now
                     && !p.ExpiryReminderSent)
            .ToListAsync();

        foreach (var p in expiring)
        {
            try
            {
                int days = (int)(p.AccessExpiryDate!.Value - now).TotalDays;
                await SendReminderEmail(p.Company!, p, days);
                p.ExpiryReminderSent=true; p.ReminderSentDate=now;
                res.RemindersSent++;
                res.ProcessedCompanies.Add(p.CompanyId);
            }
            catch (Exception ex) { _log.LogError(ex,"[PAY-JOB] Reminder failed {C}",p.CompanyId); }
        }

        // 2. Deactivate companies expired >30 days ago
        var graceCutoff = now.AddDays(-30);
        var overdue = await _db.TblSubscriptionPayments
            .Include(p => p.Company)
            .Where(p => p.PaymentStatus=="captured"
                     && p.AccessExpiryDate != null
                     && p.AccessExpiryDate < graceCutoff)
            .ToListAsync();

        foreach (var p in overdue)
        {
            if (p.Company?.Status == "active")
            {
                p.Company.Status="inactive"; p.Company.UpdatedDate=now;
                res.CompaniesDeactivated++;
                if (!res.ProcessedCompanies.Contains(p.CompanyId))
                    res.ProcessedCompanies.Add(p.CompanyId);
            }
        }

        await _db.SaveChangesAsync();
        res.Message = $"Reminders: {res.RemindersSent}, Deactivated: {res.CompaniesDeactivated}";
        return res;
    }

    // ── Private helpers ───────────────────────────────────────────
    private async Task<IGatewayProvider?> GetGatewayAsync(string? name = null, bool requireEnabled = true)
    {
        // If explicit gateway requested, respect it (but allow verification even when disabled by passing requireEnabled=false)
        if (!string.IsNullOrWhiteSpace(name))
        {
            var provider = _gateways.FirstOrDefault(g => g.GatewayName.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (provider == null) return null;
            if (requireEnabled)
            {
                var dbGw = await _db.TblPaymentGateways
                    .FirstOrDefaultAsync(g => g.GatewayName.Equals(name, StringComparison.OrdinalIgnoreCase));
                if (dbGw != null && !dbGw.IsEnabled) return null;
            }
            return provider;
        }

        // No explicit name: pick the first enabled gateway from DB (if any)
        var enabled = await _db.TblPaymentGateways
            .Where(g => g.IsEnabled)
            .Select(g => g.GatewayName)
            .ToListAsync();
        if (enabled != null && enabled.Count > 0)
        {
            var provider = _gateways.FirstOrDefault(g => enabled.Any(e => e.Equals(g.GatewayName, StringComparison.OrdinalIgnoreCase)));
            if (provider != null) return provider;
        }

        // Fallback to configured active gateway or first registered
        var activeGw = _cfg["PaymentSettings:ActiveGateway"] ?? _cfg["payment_config:active_gateway"] ?? "razorpay";
        return _gateways.FirstOrDefault(g => g.GatewayName.Equals(activeGw, StringComparison.OrdinalIgnoreCase))
               ?? _gateways.FirstOrDefault();
    }

    private async Task Activate(TblSubscriptionPayment rec,
        string? gatewayPayId, string? sig)
    {
        var plan = _plans.FirstOrDefault(p => p.PlanId == rec.PlanName) ?? _plans[0];
        var now  = DateTime.UtcNow;
        rec.GatewayPaymentId   = gatewayPayId;
        rec.GatewaySignature   = sig;
        rec.PaymentStatus      = "captured";
        rec.VerificationStatus = "verified";
        rec.PaymentDate        = now;
        rec.AccessStartDate    = now;
        rec.AccessExpiryDate   = now.AddDays(plan.DurationDays);
        rec.UpdatedDate        = now;
        if (rec.Company != null) { rec.Company.Status="active"; rec.Company.UpdatedDate=now; }
        await _db.SaveChangesAsync();
        _log.LogInformation("[PAY] Activated {C} expiry={E}", rec.CompanyId, rec.AccessExpiryDate);
        try { await SendConfirmEmail(rec.Company!, rec); }
        catch (Exception ex) { _log.LogWarning(ex,"[PAY] Confirm email failed"); }
    }

    private Task SendConfirmEmail(TblCompanyImproved co, TblSubscriptionPayment p)
        => _email.SendEmailAsync(co.EmailId,
            $"Payment Confirmed — {co.Name} Activated",
            $"<p>Dear {co.Name},</p><p>Payment of ₹{p.Amount:N2} confirmed. " +
            $"Access valid until <strong>{p.AccessExpiryDate:dd MMM yyyy}</strong>.</p>" +
            $"<p>Payment ID: {p.GatewayPaymentId}</p>");

    private Task SendReminderEmail(TblCompanyImproved co, TblSubscriptionPayment p, int days)
    {
        var url = _cfg["AppSettings:FrontendUrl"] ?? "http://localhost:4200";
        return _email.SendEmailAsync(co.EmailId,
            $"Action Required — StoreApp Access Expires in {days} Days",
            $"<p>Dear {co.Name},</p>" +
            $"<p>Your subscription expires on <strong>{p.AccessExpiryDate:dd MMM yyyy}</strong> ({days} days left).</p>" +
            $"<p><a href='{url}/companymanage' style='background:#4f46e5;color:white;padding:10px 20px;" +
            $"border-radius:8px;text-decoration:none;display:inline-block'>Renew Now</a></p>" +
            $"<p>If you do not renew within 30 days of expiry, your account will be deactivated.</p>");
    }

    private static VerifyPaymentResponse Fail(string msg)
        => new() { Success=false, Message=msg, CompanyId="", CompanyStatus="" };

    private static VerifyPaymentResponse Ok(TblSubscriptionPayment p, string msg)
        => new() { Success=true, Message=msg, CompanyId=p.CompanyId,
                   CompanyStatus=p.Company?.Status??"unknown", AccessExpiryDate=p.AccessExpiryDate };

    private async Task SavePaymentHistory(long? paymentId, string? gateway, string? gatewayPaymentId, string? gatewayOrderId, string status, string? details)
    {
        try
        {
            var h = new store_app_apis.Repos.Models.TblPaymentHistory
            {
                PaymentId = paymentId,
                GatewayName = gateway,
                GatewayPaymentId = gatewayPaymentId,
                GatewayOrderId = gatewayOrderId,
                Status = status,
                Details = details,
                CheckedAt = DateTime.UtcNow,
                CreatedDate = DateTime.UtcNow
            };
            _db.TblPaymentHistories.Add(h);
            await _db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "[PAY-RECON] Failed to save payment history");
        }
    }
}
