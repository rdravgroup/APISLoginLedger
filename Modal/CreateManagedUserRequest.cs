using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal;

public class CreateManagedUserRequest
{
    [Required, StringLength(250, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(100)]
    public string Email { get; set; } = string.Empty;

    [StringLength(20)]
    public string? Phone { get; set; }

    [StringLength(50)]
    public string? CompanyId { get; set; }

    [Required, StringLength(50, MinimumLength = 3)]
    public string Role { get; set; } = "user";
}