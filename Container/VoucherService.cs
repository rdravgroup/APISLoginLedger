using Microsoft.EntityFrameworkCore;
using store_app_apis.Modal;
using store_app_apis.Repos;
using store_app_apis.Repos.Models;
using store_app_apis.Service;

namespace store_app_apis.Container;

// ── Interface ─────────────────────────────────────────────────────────────────
public interface IVoucherService
{
    // Config
    Task<PaymentConfigResponse>    GetPaymentConfig();
    Task<PaymentConfigResponse>    UpdateConfig(UpdateConfigRequest req, string updatedBy);

    // Voucher CRUD
    Task<VoucherResponse>          CreateVoucher(CreateVoucherRequest req, string createdBy);
    Task<VoucherResponse>          UpdateVoucher(UpdateVoucherRequest req, string updatedBy);
    Task<VoucherResponse?>         GetVoucher(long id);
    Task<List<VoucherResponse>>    ListVouchers(bool includeDisabled = false);
    Task<bool>                     DeleteVoucher(long id, string deletedBy);

    // Activation flow
    Task<ActivationCheckResponse>  GetActivationMode(string companyId);
    Task<ValidateVoucherResponse>  ValidateVoucher(ValidateVoucherRequest req);
    Task<ApplyVoucherResponse>     ApplyVoucher(ApplyVoucherRequest req, string username, string ip);
    // Expiry job re-used from PaymentService via composition
    Task<bool>                         IsCompanyAccessValid(string companyId);
}

// ── Service implementation ────────────────────────────────────────────────────
public class VoucherService : IVoucherService
{
    private readonly StoreAppContext _db;
    private readonly IEmailService  _email;
    private readonly IConfiguration _cfg;
    private readonly ILogger<VoucherService> _log;

    public VoucherService(StoreAppContext db, IEmailService email,
        IConfiguration cfg, ILogger<VoucherService> log)
    { _db=db; _email=email; _cfg=cfg; _log=log; }

    // ────────────────────────────────────────────────────────────────
    // CONFIG
    // ────────────────────────────────────────────────────────────────
    public async Task<PaymentConfigResponse> GetPaymentConfig()
    {
        var configs = await _db.TblPaymentConfigs.Where(c => c.IsActive).ToListAsync();
        string Get(string key, string def="") => configs.FirstOrDefault(c=>c.ConfigKey==key)?.ConfigValue ?? def;
        bool GetBool(string key, bool def=false) =>
            bool.TryParse(Get(key), out var v) ? v : def;
        decimal GetDec(string key, decimal def=0) =>
            decimal.TryParse(Get(key), out var v) ? v : def;
        int GetInt(string key, int def=0) =>
            int.TryParse(Get(key), out var v) ? v : def;

        return new PaymentConfigResponse
        {
            OnlinePaymentEnabled = GetBool("online_payment_enabled", false),
            VoucherRequired      = GetBool("voucher_required", true),
            PlanAnnualPrice      = GetDec("plan_annual_price",  1999),
            PlanMonthlyPrice     = GetDec("plan_monthly_price", 299),
            PlanTrialPrice       = GetDec("plan_trial_price",   1),
            PlanAnnualDays       = GetInt("plan_annual_days",   365),
            PlanMonthlyDays      = GetInt("plan_monthly_days",  30),
            PlanTrialDays        = GetInt("plan_trial_days",    14),
            MaxVoucherUses       = GetInt("max_voucher_uses",   1),
            AllConfigs           = configs.Select(c => new ConfigKeyValue
            {
                Id=c.Id, ConfigKey=c.ConfigKey, ConfigValue=c.ConfigValue,
                DisplayLabel=c.DisplayLabel, DataType=c.DataType,
                IsActive=c.IsActive, Description=c.Description
            }).ToList()
        };
    }

    public async Task<PaymentConfigResponse> UpdateConfig(UpdateConfigRequest req, string updatedBy)
    {
        var cfg = await _db.TblPaymentConfigs
            .FirstOrDefaultAsync(c => c.ConfigKey == req.ConfigKey)
            ?? throw new Exception($"Config key '{req.ConfigKey}' not found");
        cfg.ConfigValue = req.ConfigValue;
        cfg.UpdatedDate = DateTime.UtcNow;
        cfg.UpdatedBy   = updatedBy;
        await _db.SaveChangesAsync();
        _log.LogInformation("[CFG] {Key}={Value} by {By}", req.ConfigKey, req.ConfigValue, updatedBy);
        return await GetPaymentConfig();
    }

    // ────────────────────────────────────────────────────────────────
    // VOUCHER CRUD
    // ────────────────────────────────────────────────────────────────
    public async Task<VoucherResponse> CreateVoucher(CreateVoucherRequest req, string createdBy)
    {
        // Normalize code
        req.VoucherCode = req.VoucherCode.Trim().ToUpper();

        if (await _db.TblVouchers.AnyAsync(v => v.VoucherCode == req.VoucherCode))
            throw new Exception($"Voucher code '{req.VoucherCode}' already exists");

        // Validate discount logic
        if (req.DiscountType == "percent" && req.DiscountValue > 100)
            throw new Exception("Percent discount cannot exceed 100");

        if (req.VoucherType == "free_trial" && req.FreeDays == 0)
            throw new Exception("free_trial type requires FreeDays > 0");

        var entity = new TblVoucher
        {
            VoucherCode    = req.VoucherCode,
            VoucherType    = req.VoucherType,
            DiscountType   = req.DiscountType,
            DiscountValue  = req.DiscountValue,
            FreeDays       = req.FreeDays,
            PlanRestriction= req.PlanRestriction,
            MaxUses        = req.MaxUses,
            IsActive       = req.IsActive,
            IsEnabled      = req.IsEnabled,
            ExpiryDate     = req.ExpiryDate,
            Description    = req.Description,
            Notes          = req.Notes,
            CreatedDate    = DateTime.UtcNow,
            CreatedBy      = createdBy
        };
        _db.TblVouchers.Add(entity);
        await _db.SaveChangesAsync();
        _log.LogInformation("[VOUCHER] Created {Code} by {By}", req.VoucherCode, createdBy);
        return MapVoucher(entity);
    }

    public async Task<VoucherResponse> UpdateVoucher(UpdateVoucherRequest req, string updatedBy)
    {
        var entity = await _db.TblVouchers.FindAsync(req.VoucherId)
            ?? throw new Exception("Voucher not found");

        if (req.VoucherCode   != null) entity.VoucherCode    = req.VoucherCode.Trim().ToUpper();
        if (req.VoucherType   != null) entity.VoucherType    = req.VoucherType;
        if (req.DiscountType  != null) entity.DiscountType   = req.DiscountType;
        if (req.DiscountValue != null) entity.DiscountValue  = req.DiscountValue.Value;
        if (req.FreeDays      != null) entity.FreeDays       = req.FreeDays.Value;
        if (req.PlanRestriction!=null) entity.PlanRestriction= req.PlanRestriction;
        if (req.MaxUses       != null) entity.MaxUses        = req.MaxUses.Value;
        if (req.IsActive      != null) entity.IsActive       = req.IsActive.Value;
        if (req.IsEnabled     != null) entity.IsEnabled      = req.IsEnabled.Value;
        if (req.ExpiryDate    != null) entity.ExpiryDate     = req.ExpiryDate;
        if (req.Description   != null) entity.Description    = req.Description;
        if (req.Notes         != null) entity.Notes          = req.Notes;
        entity.UpdatedDate = DateTime.UtcNow;
        entity.UpdatedBy   = updatedBy;
        await _db.SaveChangesAsync();
        return MapVoucher(entity);
    }

    public async Task<VoucherResponse?> GetVoucher(long id)
    {
        var v = await _db.TblVouchers
            .Include(x => x.Usages).ThenInclude(u => u.Company)
            .FirstOrDefaultAsync(x => x.VoucherId == id);
        return v == null ? null : MapVoucher(v, includeUsages: true);
    }

    public async Task<List<VoucherResponse>> ListVouchers(bool includeDisabled = false)
    {
        var q = _db.TblVouchers.AsQueryable();
        if (!includeDisabled) q = q.Where(v => v.IsActive);
        var list = await q.OrderByDescending(v => v.CreatedDate).ToListAsync();
        return list.Select(v => MapVoucher(v)).ToList();
    }

    public async Task<bool> DeleteVoucher(long id, string deletedBy)
    {
        var v = await _db.TblVouchers.FindAsync(id);
        if (v == null) return false;
        v.IsActive  = false;
        v.IsEnabled = false;
        v.UpdatedDate = DateTime.UtcNow;
        v.UpdatedBy   = deletedBy;
        await _db.SaveChangesAsync();
        return true;
    }

    // ────────────────────────────────────────────────────────────────
    // ACTIVATION FLOW
    // ────────────────────────────────────────────────────────────────
    public async Task<ActivationCheckResponse> GetActivationMode(string companyId)
    {
        var company = await _db.TblCompaniesImproved.FirstOrDefaultAsync(c => c.CompanyId == companyId)
            ?? throw new Exception("Company not found");
        var cfg     = await GetPaymentConfig();
        var online  = cfg.OnlinePaymentEnabled;
        var vouReq  = cfg.VoucherRequired;

        string mode, instructions;
        if (!online && !vouReq) { mode="free"; instructions="No payment or voucher required. Company will be activated immediately."; }
        else if (!online && vouReq) { mode="voucher_only"; instructions="Enter a valid voucher code to activate your company."; }
        else if (online && !vouReq) { mode="payment_only"; instructions="Select a plan and complete payment to activate."; }
        else { mode="voucher_then_payment"; instructions="Enter a voucher code first. If the voucher covers the full cost, activation is immediate; otherwise complete the remaining payment."; }

        var plans = new List<SubscriptionPlan>
        {
            new() { PlanId="annual",  Name="Annual",  Amount=cfg.PlanAnnualPrice,  Currency="INR", DurationDays=cfg.PlanAnnualDays,  Description="Full access for 12 months", IsRecommended=true  },
            new() { PlanId="monthly", Name="Monthly", Amount=cfg.PlanMonthlyPrice, Currency="INR", DurationDays=cfg.PlanMonthlyDays, Description="Full access for 1 month",   IsRecommended=false },
            new() { PlanId="trial",   Name="Trial",   Amount=cfg.PlanTrialPrice,   Currency="INR", DurationDays=cfg.PlanTrialDays,   Description="Trial period",              IsRecommended=false },
        };
        return new ActivationCheckResponse { CompanyId=companyId, CompanyName=company.Name,
            OnlinePaymentEnabled=online, VoucherRequired=vouReq, Mode=mode,
            Instructions=instructions, Plans=plans };
    }

    public async Task<ValidateVoucherResponse> ValidateVoucher(ValidateVoucherRequest req)
    {
        req.VoucherCode = req.VoucherCode.Trim().ToUpper();
        var cfg = await GetPaymentConfig();

        // Get plan amount
        decimal planAmount = req.PlanName switch
        {
            "monthly" => cfg.PlanMonthlyPrice,
            "trial"   => cfg.PlanTrialPrice,
            _         => cfg.PlanAnnualPrice
        };
        int planDays = req.PlanName switch
        {
            "monthly" => cfg.PlanMonthlyDays,
            "trial"   => cfg.PlanTrialDays,
            _         => cfg.PlanAnnualDays
        };

        var voucher = await _db.TblVouchers
            .FirstOrDefaultAsync(v => v.VoucherCode == req.VoucherCode);

        if (voucher == null)
            return Invalid("Voucher code not found");

        if (!voucher.IsActive || !voucher.IsEnabled)
            return Invalid("This voucher has been disabled");

        if (voucher.ExpiryDate.HasValue && voucher.ExpiryDate.Value < DateTime.UtcNow)
            return Invalid("This voucher has expired");

        if (voucher.MaxUses > 0 && voucher.UsedCount >= voucher.MaxUses)
            return Invalid("This voucher has reached its maximum usage limit");

        if (voucher.PlanRestriction != null && voucher.PlanRestriction != req.PlanName)
            return Invalid($"This voucher is only valid for the {voucher.PlanRestriction} plan");

        // Check if this company already used this voucher
        var alreadyUsed = await _db.TblVoucherUsages.AnyAsync(
            u => u.CompanyId == req.CompanyId && u.VoucherCode == req.VoucherCode);
        if (alreadyUsed)
            return Invalid("Your company has already used this voucher code");

        // Calculate discount
        decimal discountAmt = 0;
        int bonusDays = 0;

        if (voucher.DiscountType == "percent")
            discountAmt = Math.Round(planAmount * voucher.DiscountValue / 100, 2);
        else if (voucher.DiscountType == "flat")
            discountAmt = Math.Min(voucher.DiscountValue, planAmount);
        else if (voucher.DiscountType == "free_days")
            bonusDays = voucher.FreeDays;

        var finalAmount = Math.Max(0, planAmount - discountAmt);
        bool requiresPayment = cfg.OnlinePaymentEnabled && finalAmount > 0;

        return new ValidateVoucherResponse
        {
            IsValid         = true,
            Message         = finalAmount == 0
                ? "Voucher covers full cost — activation is free!"
                : $"Voucher valid! You save ₹{discountAmt:N2}",
            VoucherCode     = voucher.VoucherCode,
            VoucherType     = voucher.VoucherType,
            DiscountType    = voucher.DiscountType,
            DiscountValue   = voucher.DiscountValue,
            FreeDays        = voucher.FreeDays,
            OriginalAmount  = planAmount,
            DiscountAmount  = discountAmt,
            FinalAmount     = finalAmount,
            BonusDays       = bonusDays,
            TotalDays       = planDays + bonusDays,
            RequiresPayment = requiresPayment,
            Description     = voucher.Description
        };
    }

    public async Task<ApplyVoucherResponse> ApplyVoucher(
        ApplyVoucherRequest req, string username, string ip)
    {
        req.VoucherCode = req.VoucherCode.Trim().ToUpper();
        _log.LogInformation("[VOUCHER] Apply {Code} for {Company} by {User}",
            req.VoucherCode, req.CompanyId, username);

        // Re-validate
        var validation = await ValidateVoucher(new ValidateVoucherRequest
        { VoucherCode=req.VoucherCode, CompanyId=req.CompanyId, PlanName=req.PlanName });

        if (!validation.IsValid)
            return new ApplyVoucherResponse { Success=false, Message=validation.Message,
                CompanyId=req.CompanyId, CompanyStatus="", ActivationMode="" };

        var voucher = await _db.TblVouchers
            .FirstAsync(v => v.VoucherCode == req.VoucherCode);
        var company = await _db.TblCompaniesImproved
            .FirstAsync(c => c.CompanyId == req.CompanyId);

        // If frontend did not supply a planName but provided a PaymentId (gateway-created order),
        // prefer the payment record's amount/plan for computing discount so email/usage reflect actual paid plan.
        if ((string.IsNullOrWhiteSpace(req.PlanName) || req.PlanName == null) && req.PaymentId.HasValue)
        {
            var pay = await _db.TblSubscriptionPayments.FindAsync(req.PaymentId.Value);
            if (pay != null)
            {
                try
                {
                    decimal planAmount = pay.Amount;
                    int planDays = pay.PlanDurationDays > 0 ? pay.PlanDurationDays : validation.TotalDays;

                    decimal discountAmt = 0;
                    int bonusDays = validation.BonusDays;

                    if (voucher.DiscountType == "percent")
                        discountAmt = Math.Round(planAmount * voucher.DiscountValue / 100, 2);
                    else if (voucher.DiscountType == "flat")
                        discountAmt = Math.Min(voucher.DiscountValue, planAmount);
                    else if (voucher.DiscountType == "free_days")
                        bonusDays = voucher.FreeDays;

                    var finalAmount = Math.Max(0, planAmount - discountAmt);

                    // Override validation results so downstream records and emails use real values
                    validation.OriginalAmount = planAmount;
                    validation.DiscountAmount = discountAmt;
                    validation.FinalAmount = finalAmount;
                    validation.BonusDays = bonusDays;
                    validation.TotalDays = planDays + bonusDays;
                }
                catch (Exception ex)
                {
                    _log.LogWarning(ex, "[VOUCHER] Failed to recompute discount from payment record {Pid}", req.PaymentId.Value);
                }
            }
        }

        // If payment required but no PaymentId provided
        var cfg = await GetPaymentConfig();
        if (cfg.OnlinePaymentEnabled && validation.FinalAmount > 0 && req.PaymentId == null)
            return new ApplyVoucherResponse
            {
                Success=false, CompanyId=req.CompanyId, CompanyStatus=company.Status,
                Message=$"Payment of ₹{validation.FinalAmount:N2} required to complete activation",
                ActivationMode="voucher+online", FinalAmount=validation.FinalAmount
            };

        // Determine total days
        int totalDays = validation.TotalDays;
        var now  = DateTime.UtcNow;
        var expiry = now.AddDays(totalDays);
        var mode = req.PaymentId.HasValue ? "voucher+online" : "voucher";

        // Record usage
        var usage = new TblVoucherUsage
        {
            VoucherId      = voucher.VoucherId,
            VoucherCode    = voucher.VoucherCode,
            CompanyId      = req.CompanyId,
            UsedByUsername = username,
            UsedDate       = now,
            DiscountApplied= validation.DiscountAmount,
            OriginalAmount = validation.OriginalAmount,
            FinalAmount    = validation.FinalAmount,
            FreeDaysGranted= validation.BonusDays,
            PaymentId      = req.PaymentId,
            ActivationMode = mode,
            AccessStartDate= now,
            AccessExpiryDate=expiry,
            IpAddress      = ip,
            Notes          = req.Notes
        };
        // Mark usage as active by default
        usage.IsActive = true;
        usage.IsCancelled = false;
        _db.TblVoucherUsages.Add(usage);

        // Update voucher usage count
        voucher.UsedCount++;
        voucher.UpdatedDate = now;

        // Activate company
        company.Status      = "active";
        company.UpdatedDate = now;

        // Create subscription payment record (for consistency with payment table)
        var paymentRecord = new TblSubscriptionPayment
        {
            CompanyId         = req.CompanyId,
            UserId            = username,
            Gateway           = "voucher",
            GatewayOrderId    = $"VOUCHER-{voucher.VoucherCode}-{now:yyyyMMddHHmmss}",
            Amount            = validation.FinalAmount,
            Currency          = "INR",
            PlanName          = req.PlanName,
            PlanDurationDays  = totalDays,
            PaymentStatus     = "captured",
            VerificationStatus= "verified",
            PaymentDate       = now,
            AccessStartDate   = now,
            AccessExpiryDate  = expiry,
            Notes             = $"Voucher: {voucher.VoucherCode} | Discount: ₹{validation.DiscountAmount:N2}",
            CreatedDate       = now,
            CreateIp          = ip
        };
        _db.TblSubscriptionPayments.Add(paymentRecord);
        await _db.SaveChangesAsync();

        // Send confirmation email
        try
        {
            await _email.SendEmailAsync(company.EmailId,
                $"Company Activated — {company.Name}",
                $"<p>Dear {company.Name},</p>" +
                $"<p>Your company has been activated using voucher <strong>{voucher.VoucherCode}</strong>.</p>" +
                $"<p>Access valid until: <strong>{expiry:dd MMM yyyy}</strong></p>" +
                (validation.DiscountAmount > 0
                    ? $"<p>You saved: <strong>₹{validation.DiscountAmount:N2}</strong></p>" : "") +
                $"<p>Thank you for using StoreApp!</p>");
        }
        catch (Exception ex) { _log.LogWarning(ex, "[VOUCHER] Email failed"); }

        _log.LogInformation("[VOUCHER] Activated {Company} via {Code} expiry={Expiry}",
            req.CompanyId, req.VoucherCode, expiry);

        return new ApplyVoucherResponse
        {
            Success          = true,
            Message          = $"Company activated successfully until {expiry:dd MMM yyyy}",
            CompanyId        = req.CompanyId,
            CompanyStatus    = "active",
            AccessExpiryDate = expiry,
            ActivationMode   = mode,
            FinalAmount      = validation.FinalAmount
        };
    }

    // ────────────────────────────────────────────────────────────────
    // Helpers
    // ────────────────────────────────────────────────────────────────
    private static VoucherResponse MapVoucher(TblVoucher v, bool includeUsages=false) => new()
    {
        VoucherId     = v.VoucherId,
        VoucherCode   = v.VoucherCode,
        VoucherType   = v.VoucherType,
        DiscountType  = v.DiscountType,
        DiscountValue = v.DiscountValue,
        FreeDays      = v.FreeDays,
        PlanRestriction=v.PlanRestriction,
        MaxUses       = v.MaxUses,
        UsedCount     = v.UsedCount,
        IsActive      = v.IsActive,
        IsEnabled     = v.IsEnabled,
        ExpiryDate    = v.ExpiryDate,
        Description   = v.Description,
        Notes         = v.Notes,
        CreatedDate   = v.CreatedDate,
        CreatedBy     = v.CreatedBy,
        UpdatedDate   = v.UpdatedDate,
        RecentUsages  = includeUsages ? v.Usages.OrderByDescending(u=>u.UsedDate).Take(20).Select(u => new VoucherUsageSummary
        {
            UsageId=u.UsageId, CompanyId=u.CompanyId, CompanyName=u.Company?.Name,
            UsedByUsername=u.UsedByUsername, UsedDate=u.UsedDate,
            DiscountApplied=u.DiscountApplied, FinalAmount=u.FinalAmount,
            ActivationMode=u.ActivationMode, AccessExpiryDate=u.AccessExpiryDate,
            IsCancelled = u.IsCancelled, IsActive = u.IsActive
        }).ToList() : new()
    };

    public async Task<bool> IsCompanyAccessValid(string companyId)
    {
        return await _db.TblSubscriptionPayments.AnyAsync(
            p => p.CompanyId == companyId
              && p.PaymentStatus == "captured"
              && p.AccessExpiryDate > DateTime.UtcNow);
    }

    private static ValidateVoucherResponse Invalid(string msg) => new()
    { IsValid=false, Message=msg, VoucherCode="", VoucherType="", DiscountType="" };
}
