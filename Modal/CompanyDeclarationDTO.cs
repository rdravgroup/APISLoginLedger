using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal;

/// <summary>
/// DTOs for Company Declaration CRUD operations
/// </summary>
public class CreateCompanyDeclarationRequest
{
    [Required]
    [StringLength(20)]
    public string CompanyId { get; set; } = null!;

    [Required]
    [StringLength(500)]
    public string Declaration { get; set; } = string.Empty;

    [StringLength(5)]
    public string? Active { get; set; } = "Y";
}

public class UpdateCompanyDeclarationRequest
{
    [Required]
    public int RecId { get; set; }

    [StringLength(500)]
    public string? Declaration { get; set; }

    [StringLength(5)]
    public string? Active { get; set; }
}

public class CompanyDeclarationResponse
{
    public int RecId { get; set; }
    public string? CompanyId { get; set; }
    public string? Declaration { get; set; }
    public string? Active { get; set; }
    public DateTime? CreatedDate { get; set; }
    public DateTime? UpdatedDate { get; set; }
}
