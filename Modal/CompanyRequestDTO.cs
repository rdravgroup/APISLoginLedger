using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal;

/// <summary>
/// Base Company DTO with shared company properties
/// Single source of truth for all company-related DTOs
/// Manages validation rules in one place
/// </summary>
public abstract class CompanyBaseDTO
{
    [Required(ErrorMessage = "Company name is required")]
    [StringLength(200)]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email is required")]
    [EmailAddress(ErrorMessage = "Invalid email format")]
    [StringLength(200)]
    public string EmailId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Mobile number is required")]
    [RegularExpression(@"^\d{10}$", ErrorMessage = "Mobile number must be 10 digits")]
    [StringLength(20)]
    public string MobileNo { get; set; } = string.Empty;

    [StringLength(20)]
    public string? AlternateMobile { get; set; }

    [Required(ErrorMessage = "Address is required")]
    [StringLength(500)]
    public string AddressDetails { get; set; } = string.Empty;

    [Required(ErrorMessage = "Country code is required")]
    [StringLength(3)]
    public string CountryCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Country name is required")]
    [StringLength(100)]
    public string CountryName { get; set; } = string.Empty;

    [Required(ErrorMessage = "State code is required")]
    [StringLength(3)]
    public string StateCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "State name is required")]
    [StringLength(100)]
    public string StateName { get; set; } = string.Empty;

    [Required(ErrorMessage = "GST number is required")]
    [StringLength(200)]
    public string GstNumber { get; set; } = string.Empty;

    [Required(ErrorMessage = "Bank name is required")]
    [StringLength(100)]
    public string BankName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Account number is required")]
    [StringLength(100)]
    public string AccountNumber { get; set; } = string.Empty;

    [Required(ErrorMessage = "IFSC code is required")]
    [StringLength(100)]
    public string Ifsc { get; set; } = string.Empty;

    [Required(ErrorMessage = "Account address is required")]
    [StringLength(200)]
    public string AccountAddress { get; set; } = string.Empty;
}

/// <summary>
/// Create Company Request DTO
/// Only SuperAdmin can create companies
/// Inherits validation from CompanyBaseDTO
/// </summary>
public class CreateCompanyRequest : CompanyBaseDTO
{
}

/// <summary>
/// Update Company Request DTO
/// Only SuperAdmin can update companies
/// All fields are optional for partial updates
/// </summary>
public class UpdateCompanyRequest
{
    [Required(ErrorMessage = "Company ID is required")]
    [StringLength(20)]
    public string CompanyId { get; set; } = null!;

    [StringLength(200)]
    public string? Name { get; set; }

    [EmailAddress(ErrorMessage = "Invalid email format")]
    [StringLength(200)]
    public string? EmailId { get; set; }

    [RegularExpression(@"^\d{10}$", ErrorMessage = "Mobile number must be 10 digits")]
    [StringLength(20)]
    public string? MobileNo { get; set; }

    [StringLength(20)]
    public string? AlternateMobile { get; set; }

    [StringLength(500)]
    public string? AddressDetails { get; set; }

    [StringLength(3)]
    public string? CountryCode { get; set; }

    [StringLength(100)]
    public string? CountryName { get; set; }

    [StringLength(3)]
    public string? StateCode { get; set; }

    [StringLength(100)]
    public string? StateName { get; set; }

    [StringLength(200)]
    public string? GstNumber { get; set; }

    [StringLength(100)]
    public string? BankName { get; set; }

    [StringLength(100)]
    public string? AccountNumber { get; set; }

    [StringLength(100)]
    public string? Ifsc { get; set; }

    [StringLength(200)]
    public string? AccountAddress { get; set; }
}

/// <summary>
/// Change Company Status Request DTO
/// Only SuperAdmin can activate/inactivate companies (no deletion)
/// </summary>
public class ChangeCompanyStatusRequest
{
    [Required(ErrorMessage = "Company ID is required")]
    [StringLength(20)]
    public string CompanyId { get; set; } = null!;

    [Required(ErrorMessage = "Status is required")]
    [RegularExpression("^(active|inactive)$", ErrorMessage = "Status must be 'active' or 'inactive'")]
    public string Status { get; set; } = null!;

    public string? Reason { get; set; }  // Optional reason for status change
}

/// <summary>
/// Company Response DTO
/// Returned to client after operations
/// </summary>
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
    public DateTime CreatedDate { get; set; }
    public DateTime? UpdatedDate { get; set; }
    public string? UniqueKeyID { get; set; }
}

/// <summary>
/// Company List Response DTO
/// Simplified version for list operations
/// </summary>
public class CompanyListResponse
{
    public string? CompanyId { get; set; }
    public string? Name { get; set; }
    public string? Status { get; set; }
    public string? EmailId { get; set; }
    public string? MobileNo { get; set; }
    public string? GstNumber { get; set; }
    public DateTime CreatedDate { get; set; }
}
