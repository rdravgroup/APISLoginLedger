using System.ComponentModel.DataAnnotations;
namespace store_app_apis.Modal;

// BUG FIX: AccountAddress / bank fields removed from [Required]
public abstract class CompanyBaseDTO
{
    [Required(ErrorMessage = "Company name is required")][StringLength(200)]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email is required")][EmailAddress][StringLength(200)]
    public string EmailId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Mobile is required")][RegularExpression(@"^\d{10}$", ErrorMessage="Mobile must be 10 digits")][StringLength(20)]
    public string MobileNo { get; set; } = string.Empty;

    [StringLength(20)] public string? AlternateMobile { get; set; }

    [Required(ErrorMessage = "Address is required")][StringLength(500)]
    public string AddressDetails { get; set; } = string.Empty;

    [Required(ErrorMessage = "Country code is required")][StringLength(3)]
    public string CountryCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Country name is required")][StringLength(100)]
    public string CountryName { get; set; } = string.Empty;

    [Required(ErrorMessage = "State code is required")][StringLength(3)]
    public string StateCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "State name is required")][StringLength(100)]
    public string StateName { get; set; } = string.Empty;

    [Required(ErrorMessage = "GST number is required")][StringLength(200)]
    public string GstNumber { get; set; } = string.Empty;

    // Bank / account — all optional
    [StringLength(100)] public string? BankName { get; set; }
    [StringLength(100)] public string? AccountNumber { get; set; }
    [StringLength(100)] public string? Ifsc { get; set; }
    [StringLength(200)] public string? AccountAddress { get; set; }  // WAS [Required] — now optional (BUG FIX)

    [RegularExpression("^(with_tax|without_tax)$", ErrorMessage = "Sales invoice rate mode must be with_tax or without_tax")]
    [StringLength(20)] public string SalesInvoiceRateMode { get; set; } = "without_tax";
    [StringLength(50)] public string? DefaultProductCategoryCode { get; set; }
    [RegularExpression("^(auto|manual)$")] [StringLength(10)] public string InvoiceDisplayNumberMode { get; set; } = "manual";
    [StringLength(10)] public string? InvoiceDisplayNumberPrefix { get; set; }
    [RegularExpression("^(none|itemwise|invoicewise|both)$", ErrorMessage = "Discount mode must be none, itemwise, invoicewise, or both")]
    [StringLength(20)] public string DiscountMode { get; set; } = "none";
    [RegularExpression("^(percentage|manual)$", ErrorMessage = "Discount type must be percentage or manual")]
    [StringLength(20)] public string DiscountType { get; set; } = "percentage";
    [Range(0, 1000000000)] public decimal DiscountValue { get; set; } = 0;
    [RegularExpression("^(en-IN|en-US)$")] [StringLength(10)] public string CurrencyNumberFormat { get; set; } = "en-IN";
    [RegularExpression("^(company_year_display|company_invoice_unique)$")] [StringLength(30)]
    public string InvoicePdfFileNameFormat { get; set; } = "company_year_display";
    public bool ShowActionPreview { get; set; } = true;
    public bool ShowActionPdf { get; set; } = true;
    public bool ShowActionPosPrint { get; set; } = true;
    public bool ShowActionPosPreview { get; set; } = true;
    public bool ShowActionEmail { get; set; } = true;
    public bool ShowActionWhatsApp { get; set; } = true;
    public bool ShowActionStatement { get; set; } = true;
}

public class CreateCompanyRequest : CompanyBaseDTO { }

public class UpdateCompanyRequest
{
    [Required(ErrorMessage = "Company ID is required")][StringLength(20)]
    public string CompanyId { get; set; } = null!;
    // All nullable — null = don't update
    [StringLength(200)] public string? Name { get; set; }
    [EmailAddress][StringLength(200)] public string? EmailId { get; set; }
    [RegularExpression(@"^\d{10}$")][StringLength(20)] public string? MobileNo { get; set; }
    [StringLength(20)]  public string? AlternateMobile { get; set; }
    [StringLength(500)] public string? AddressDetails { get; set; }
    [StringLength(3)]   public string? CountryCode { get; set; }
    [StringLength(100)] public string? CountryName { get; set; }
    [StringLength(3)]   public string? StateCode { get; set; }
    [StringLength(100)] public string? StateName { get; set; }
    [StringLength(200)] public string? GstNumber { get; set; }
    [StringLength(100)] public string? BankName { get; set; }
    [StringLength(100)] public string? AccountNumber { get; set; }
    [StringLength(100)] public string? Ifsc { get; set; }
    [StringLength(200)] public string? AccountAddress { get; set; }
    [RegularExpression("^(with_tax|without_tax)$")] [StringLength(20)] public string? SalesInvoiceRateMode { get; set; }
    [StringLength(50)] public string? DefaultProductCategoryCode { get; set; }
    [RegularExpression("^(auto|manual)$")] [StringLength(10)] public string? InvoiceDisplayNumberMode { get; set; }
    [StringLength(10)] public string? InvoiceDisplayNumberPrefix { get; set; }
    [RegularExpression("^(none|itemwise|invoicewise|both)$")] [StringLength(20)] public string? DiscountMode { get; set; }
    [RegularExpression("^(percentage|manual)$")] [StringLength(20)] public string? DiscountType { get; set; }
    [Range(0, 1000000000)] public decimal? DiscountValue { get; set; }
    [RegularExpression("^(en-IN|en-US)$")] [StringLength(10)] public string? CurrencyNumberFormat { get; set; }
    [RegularExpression("^(company_year_display|company_invoice_unique)$")] [StringLength(30)]
    public string? InvoicePdfFileNameFormat { get; set; }
    public bool? ShowActionPreview { get; set; }
    public bool? ShowActionPdf { get; set; }
    public bool? ShowActionPosPrint { get; set; }
    public bool? ShowActionPosPreview { get; set; }
    public bool? ShowActionEmail { get; set; }
    public bool? ShowActionWhatsApp { get; set; }
    public bool? ShowActionStatement { get; set; }
}

public class ChangeCompanyStatusRequest
{
    [Required(ErrorMessage = "Company ID is required")][StringLength(20)]
    public string CompanyId { get; set; } = null!;
    [Required][RegularExpression("^(active|inactive)$", ErrorMessage = "Must be 'active' or 'inactive'")]
    public string Status { get; set; } = null!;
    public string? Reason { get; set; }
}

public class CompanyResponse
{
    public string? CompanyId { get; set; }
    public string? Name { get; set; }
    public string? Status { get; set; }
    public string? EmailId { get; set; }
    public string? MobileNo { get; set; }
    public string? AlternateMobile { get; set; }
    public string? AddressDetails { get; set; }
    public string? CountryCode { get; set; }
    public string? CountryName { get; set; }
    public string? StateCode { get; set; }
    public string? StateName { get; set; }
    public string? GstNumber { get; set; }
    public string? BankName { get; set; }
    public string? AccountNumber { get; set; }
    public string? Ifsc { get; set; }
    public string? AccountAddress { get; set; }
    public string? SalesInvoiceRateMode { get; set; }
    public string? DefaultProductCategoryCode { get; set; }
    public string? InvoiceDisplayNumberMode { get; set; }
    public string? InvoiceDisplayNumberPrefix { get; set; }
    public string? DiscountMode { get; set; }
    public string? DiscountType { get; set; }
    public decimal DiscountValue { get; set; }
    public string CurrencyNumberFormat { get; set; } = "en-IN";
    public string InvoicePdfFileNameFormat { get; set; } = "company_year_display";
    public bool ShowActionPreview { get; set; }
    public bool ShowActionPdf { get; set; }
    public bool ShowActionPosPrint { get; set; }
    public bool ShowActionPosPreview { get; set; }
    public bool ShowActionEmail { get; set; }
    public bool ShowActionWhatsApp { get; set; }
    public bool ShowActionStatement { get; set; }
    public DateTime  CreatedDate { get; set; }
    public DateTime? UpdatedDate { get; set; }
    public string?   UniqueKeyID { get; set; }
    public bool      IsPaymentDone { get; set; }
    public DateTime? LastPaymentDate { get; set; }
    public DateTime? AccessExpiryDate { get; set; }
    public bool      IsAccessExpired => AccessExpiryDate.HasValue && AccessExpiryDate.Value < DateTime.UtcNow;
    public bool      CanEdit { get; set; } = true;
}

public class CompanyListResponse
{
    public string? CompanyId { get; set; }
    public string? Name { get; set; }
    public string? Status { get; set; }
    public string? EmailId { get; set; }
    public string? MobileNo { get; set; }
    public string? GstNumber { get; set; }
    public DateTime  CreatedDate { get; set; }
    public bool      IsPaymentDone { get; set; }
    public DateTime? LastPaymentDate { get; set; }
    public DateTime? AccessExpiryDate { get; set; }
}


