using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using store_app_apis.Container;
using store_app_apis.Modal;
using System.Security.Claims;
using System.Net;

namespace store_app_apis.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PaymentController : ControllerBase
{
    private readonly IPaymentService _svc;
    private readonly ILogger<PaymentController> _log;

    public PaymentController(IPaymentService svc, ILogger<PaymentController> log)
    { _svc=svc; _log=log; }

    /// POST /api/Payment/renew
    [HttpPost("renew")]
    [Authorize(Roles = "admin,super_admin")]
    public async Task<IActionResult> Renew([FromBody] RenewSubscriptionRequest req)
    {
        _log.LogInformation("[PAY-CTRL] Renew {C}", req?.CompanyId);
        try
        {
            if (req == null || string.IsNullOrWhiteSpace(req.CompanyId))
                return BadRequest(new { result = "fail", errorMessage = "CompanyId required" });
            var user = User.FindFirst(ClaimTypes.Email)?.Value ?? User.Identity?.Name ?? "unknown";
            var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var resp = await _svc.RenewSubscription(req, user, ip);
            return Ok(new { result = "pass", data = resp });
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "[PAY-CTRL] Renew error");
            return BadRequest(new { result = "fail", errorMessage = ex.Message });
        }
    }

    /// GET /api/Payment/plans — public
    [HttpGet("plans")]
    [AllowAnonymous]
    public IActionResult GetPlans()
        => Ok(new { result="pass", data=_svc.GetAvailablePlans() });

    /// GET /api/Payment/status/{companyId}
    [HttpGet("status/{companyId}")]
    [Authorize]
    public async Task<IActionResult> GetStatus([FromRoute] string companyId)
    {
        try   { return Ok(new { result="pass", data=await _svc.GetPaymentStatus(companyId) }); }
        catch (Exception ex) { return BadRequest(new { result="fail", errorMessage=ex.Message }); }
    }

    /// POST /api/Payment/initiate
    [HttpPost("initiate")]
    [Authorize(Roles = "admin,super_admin")]
    public async Task<IActionResult> Initiate([FromBody] InitiatePaymentRequest req)
    {
        _log.LogInformation("[PAY-CTRL] Initiate {C}", req?.CompanyId);
        try
        {
            if (req == null || string.IsNullOrWhiteSpace(req.CompanyId))
                return BadRequest(new { result="fail", errorMessage="CompanyId required" });
            var user = User.FindFirst(ClaimTypes.Email)?.Value ?? User.Identity?.Name ?? "unknown";
            var ip   = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var resp = await _svc.InitiatePayment(req, user, ip);
            return Ok(new { result="pass", data=resp });
        }
        catch (Exception ex)
        {
            _log.LogError(ex,"[PAY-CTRL] Initiate error");
            return BadRequest(new { result="fail", errorMessage=ex.Message });
        }
    }

    /// POST /api/Payment/verify
    [HttpPost("verify")]
    [Authorize]
    public async Task<IActionResult> Verify([FromBody] VerifyPaymentRequest req)
    {
        _log.LogInformation("[PAY-CTRL] Verify {Id}", req?.InternalPaymentId);
        try
        {
            if (req == null || (string.IsNullOrWhiteSpace(req.InternalPaymentId)
                                 && string.IsNullOrWhiteSpace(req.GatewayOrderId)
                                 && string.IsNullOrWhiteSpace(req.GatewayPaymentId)))
                return BadRequest(new { result="fail", errorMessage="InternalPaymentId or gateway identifiers required" });
            var resp = await _svc.VerifyPayment(req);
            return resp.Success
                ? Ok(new { result="pass", data=resp })
                : BadRequest(new { result="fail", errorMessage=resp.Message, data=resp });
        }
        catch (Exception ex)
        {
            _log.LogError(ex,"[PAY-CTRL] Verify error");
            return BadRequest(new { result="fail", errorMessage=ex.Message });
        }
    }

    /// POST /api/Payment/webhook/{gateway}  — called by Razorpay, no JWT
    [HttpPost("webhook/{gateway}")]
    [AllowAnonymous]
    public async Task<IActionResult> Webhook([FromRoute] string gateway)
    {
        _log.LogInformation("[PAY-CTRL] Webhook {G}", gateway);
        try
        {
            using var sr  = new StreamReader(Request.Body);
            var rawBody   = await sr.ReadToEndAsync();
            var signature = Request.Headers["X-Razorpay-Signature"].FirstOrDefault()
                         ?? Request.Headers["Stripe-Signature"].FirstOrDefault()
                         ?? "";
            var resp = await _svc.HandleWebhook(gateway, rawBody, signature);
            return Ok(new { received=true, message=resp.Message });
        }
        catch (Exception ex) { return Ok(new { received=true, error=ex.Message }); }
    }

    /// POST /api/Payment/run-expiry-job
    [HttpPost("run-expiry-job")]
    [Authorize(Roles = "admin,super_admin")]
    public async Task<IActionResult> RunExpiryJob([FromBody] RunExpiryJobRequest? req)
    {
        _log.LogInformation("[PAY-CTRL] RunExpiryJob");
        try
        {
            var result = await _svc.RunExpiryAndRenewalJob(req ?? new RunExpiryJobRequest());
            return Ok(new { result="pass", data=result });
        }
        catch (Exception ex) { return BadRequest(new { result="fail", errorMessage=ex.Message }); }
    }

    /// Generic landing endpoint for gateway redirects (browser -> API -> frontend)
    /// Example: Razorpay redirects with razorpay_payment_id, razorpay_order_id, razorpay_signature
    [HttpGet("landing")]
    [AllowAnonymous]
    public async Task<IActionResult> Landing()
    {
        try
        {
            var q = Request.Query;
            var gateway = (q["gateway"].FirstOrDefault() ?? q["gw"].FirstOrDefault() ?? "").ToString().ToLower();
            var verifyReq = new VerifyPaymentRequest();

            // Map common gateway parameters
            if (q.ContainsKey("razorpay_payment_id") || q.ContainsKey("razorpay_order_id"))
            {
                verifyReq.GatewayPaymentId = q["razorpay_payment_id"].FirstOrDefault();
                verifyReq.GatewayOrderId = q["razorpay_order_id"].FirstOrDefault();
                verifyReq.GatewaySignature = q["razorpay_signature"].FirstOrDefault();
                gateway = string.IsNullOrEmpty(gateway) ? "razorpay" : gateway;
            }
            else if (q.ContainsKey("session_id") || q.ContainsKey("checkout_session_id"))
            {
                // Stripe Checkout redirect contains session_id
                verifyReq.GatewayOrderId = q["session_id"].FirstOrDefault() ?? q["checkout_session_id"].FirstOrDefault();
                gateway = string.IsNullOrEmpty(gateway) ? "stripe" : gateway;
            }
            else if (q.ContainsKey("txnid") || q.ContainsKey("mihpayid"))
            {
                // PayU commonly returns txnid and status params
                verifyReq.GatewayOrderId = q["txnid"].FirstOrDefault();
                verifyReq.GatewayPaymentId = q["mihpayid"].FirstOrDefault();
                gateway = string.IsNullOrEmpty(gateway) ? "payu" : gateway;
            }
            else
            {
                // Generic mapping: try known keys
                verifyReq.GatewayOrderId = q["order_id"].FirstOrDefault();
                verifyReq.GatewayPaymentId = q["payment_id"].FirstOrDefault() ?? q["paymentId"].FirstOrDefault();
                verifyReq.GatewaySignature = q["signature"].FirstOrDefault();
            }

            // Call internal verify to confirm payment and activate if validated
            var resp = await _svc.VerifyPayment(verifyReq);

            // Redirect user back to frontend callback with result
            var feUrl = Request.Headers["Referer"].FirstOrDefault() ?? Environment.GetEnvironmentVariable("FRONTEND_URL") ?? "http://localhost:4200";
            var sep = feUrl.Contains('?') ? '&' : '?';
            var qstatus = System.Net.WebUtility.UrlEncode(resp.Message ?? (resp.Success ? "ok" : "failed"));
            var redirect = $"{feUrl}/payment-callback{sep}gateway={System.Net.WebUtility.UrlEncode(gateway)}&success={(resp.Success?1:0)}&message={qstatus}";
            return Redirect(redirect);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "[PAY-CTRL] Landing error");
            // On error redirect to frontend with error
            var feUrl = Environment.GetEnvironmentVariable("FRONTEND_URL") ?? "http://localhost:4200";
            var sep = feUrl.Contains('?') ? '&' : '?';
            return Redirect($"{feUrl}/payment-callback{sep}error=landing_failed");
        }
    }

    /// POST /api/Payment/reconcile  — admin-triggered reconciliation for pending payments
    [HttpPost("reconcile")]
    [Authorize(Roles = "admin,super_admin")]
    public async Task<IActionResult> Reconcile([FromBody] ReconcileRequest? req)
    {
        try
        {
            var minutes = req?.OlderThanMinutes ?? 10;
            var result = await _svc.ReconcilePendingPayments(minutes);
            return Ok(new { result = "pass", data = result });
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "[PAY-CTRL] Reconcile error");
            return BadRequest(new { result = "fail", errorMessage = ex.Message });
        }
    }
}
