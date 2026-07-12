using System.ComponentModel.DataAnnotations;
namespace store_app_apis.Modal;

// ── Voucher CRUD DTOs ────────────────────────────────────────────────────────
public class CreateVoucherRequest
{
    [Required][StringLength(50, MinimumLength=4)]
    public string VoucherCode { get; set; } = null!;        // e.g. WELCOME2024

    [Required][RegularExpression("^(activation|discount|free_trial)$")]
    public string VoucherType { get; set; } = "activation";

    [Required][RegularExpression("^(percent|flat|free_days)$")]
    public string DiscountType { get; set; } = "percent";

    [Range(0, 100000)]
    public decimal DiscountValue { get; set; } = 0;

    [Range(0, 3650)]
    public int FreeDays { get; set; } = 0;

    [RegularExpression("^(annual|monthly|trial)?$")]
    public string? PlanRestriction { get; set; }

    [Range(0, 100000)]
    public int MaxUses { get; set; } = 1;   // 0=unlimited

    public bool IsActive  { get; set; } = true;
    public bool IsEnabled { get; set; } = true;
    public DateTime? ExpiryDate { get; set; }

    [StringLength(500)] public string? Description { get; set; }
    [StringLength(1000)] public string? Notes { get; set; }
}

public class UpdateVoucherRequest
{
    [Required] public long VoucherId { get; set; }
    public string? VoucherCode   { get; set; }
    public string? VoucherType   { get; set; }
    public string? DiscountType  { get; set; }
    public decimal? DiscountValue{ get; set; }
    public int?     FreeDays     { get; set; }
    public string?  PlanRestriction { get; set; }
    public int?     MaxUses      { get; set; }
    public bool?    IsActive     { get; set; }
    public bool?    IsEnabled    { get; set; }
    public DateTime? ExpiryDate  { get; set; }
    public string?  Description  { get; set; }
    public string?  Notes        { get; set; }
}

public class VoucherResponse
{
    public long     VoucherId      { get; set; }
    public string   VoucherCode    { get; set; } = null!;
    public string   VoucherType    { get; set; } = null!;
    public string   DiscountType   { get; set; } = null!;
    public decimal  DiscountValue  { get; set; }
    public int      FreeDays       { get; set; }
    public string?  PlanRestriction{ get; set; }
    public int      MaxUses        { get; set; }
    public int      UsedCount      { get; set; }
    public int      RemainingUses  => MaxUses == 0 ? int.MaxValue : MaxUses - UsedCount;
    public bool     IsActive       { get; set; }
    public bool     IsEnabled      { get; set; }
    public bool     IsExpired      => ExpiryDate.HasValue && ExpiryDate.Value < DateTime.UtcNow;
    public bool     IsUsable       => IsActive && IsEnabled && !IsExpired && (MaxUses == 0 || UsedCount < MaxUses);
    public DateTime? ExpiryDate    { get; set; }
    public string?  Description    { get; set; }
    public string?  Notes          { get; set; }
    public DateTime CreatedDate    { get; set; }
    public string?  CreatedBy      { get; set; }
    public DateTime? UpdatedDate   { get; set; }
    public List<VoucherUsageSummary> RecentUsages { get; set; } = new();
}

public class VoucherUsageSummary
{
    public long     UsageId         { get; set; }
    public string   CompanyId       { get; set; } = null!;
    public string?  CompanyName     { get; set; }
    public string?  UsedByUsername  { get; set; }
    public DateTime UsedDate        { get; set; }
    public decimal  DiscountApplied { get; set; }
    public decimal  FinalAmount     { get; set; }
    public string   ActivationMode  { get; set; } = null!;
    public DateTime? AccessExpiryDate { get; set; }
    public bool     IsCancelled     { get; set; }
    public bool     IsActive        { get; set; }
}

// ── Voucher validation/apply DTOs ────────────────────────────────────────────
public class ValidateVoucherRequest
{
    [Required] public string VoucherCode { get; set; } = null!;
    [Required] public string CompanyId   { get; set; } = null!;
    public string PlanName { get; set; } = "annual";
}

public class ValidateVoucherResponse
{
    public bool     IsValid          { get; set; }
    public string   Message          { get; set; } = null!;
    public string   VoucherCode      { get; set; } = null!;
    public string   VoucherType      { get; set; } = null!;
    public string   DiscountType     { get; set; } = null!;
    public decimal  DiscountValue    { get; set; }
    public int      FreeDays         { get; set; }
    public decimal  OriginalAmount   { get; set; }
    public decimal  DiscountAmount   { get; set; }
    public decimal  FinalAmount      { get; set; }
    public int      BonusDays        { get; set; }    // extra days from voucher
    public int      TotalDays        { get; set; }    // plan days + bonus
    public bool     RequiresPayment  { get; set; }    // true if FinalAmount > 0 AND online_payment_enabled
    public string?  Description      { get; set; }
}

public class ApplyVoucherRequest
{
    [Required] public string VoucherCode { get; set; } = null!;
    [Required] public string CompanyId   { get; set; } = null!;
    public string  PlanName   { get; set; } = "annual";
    public long?   PaymentId  { get; set; }  // set if payment was done first
    public string? Notes      { get; set; }
}

public class ApplyVoucherResponse
{
    public bool     Success          { get; set; }
    public string   Message          { get; set; } = null!;
    public string   CompanyId        { get; set; } = null!;
    public string   CompanyStatus    { get; set; } = null!;
    public DateTime? AccessExpiryDate { get; set; }
    public string   ActivationMode   { get; set; } = null!;
    public decimal  FinalAmount      { get; set; }
}

// ── Payment Config DTOs ───────────────────────────────────────────────────────
public class PaymentConfigResponse
{
    public bool    OnlinePaymentEnabled { get; set; }
    public bool    VoucherRequired      { get; set; }
    public decimal PlanAnnualPrice      { get; set; }
    public decimal PlanMonthlyPrice     { get; set; }
    public decimal PlanTrialPrice       { get; set; }
    public int     PlanAnnualDays       { get; set; }
    public int     PlanMonthlyDays      { get; set; }
    public int     PlanTrialDays        { get; set; }
    public int     MaxVoucherUses       { get; set; }
    public List<ConfigKeyValue> AllConfigs { get; set; } = new();
}

public class ConfigKeyValue
{
    public int    Id           { get; set; }
    public string ConfigKey    { get; set; } = null!;
    public string ConfigValue  { get; set; } = null!;
    public string? DisplayLabel{ get; set; }
    public string DataType     { get; set; } = null!;
    public bool   IsActive     { get; set; }
    public string? Description { get; set; }
}

public class UpdateConfigRequest
{
    [Required] public string ConfigKey   { get; set; } = null!;
    [Required] public string ConfigValue { get; set; } = null!;
}

// ── Activation flow DTO (combines voucher + optional payment) ─────────────────
public class ActivationCheckResponse
{
    public string  CompanyId           { get; set; } = null!;
    public string  CompanyName         { get; set; } = null!;
    public bool    OnlinePaymentEnabled { get; set; }
    public bool    VoucherRequired      { get; set; }
    public string  Mode                { get; set; } = null!;  // "voucher_only"|"payment_only"|"voucher_then_payment"|"free"
    public string  Instructions        { get; set; } = null!;
    public List<SubscriptionPlan> Plans { get; set; } = new();
}
