using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal;

public class UpdateManagedUserRequest
{
    [Required]
    public string Username { get; set; } = string.Empty;

    [Required, StringLength(250, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [StringLength(50, MinimumLength = 3)]
    public string? NewUsername { get; set; }

    [StringLength(20)]
    public string? Phone { get; set; }

    [StringLength(50)]
    public string? CompanyId { get; set; }

    [Required, StringLength(50)]
    public string Role { get; set; } = string.Empty;

    public bool IsActive { get; set; }
}