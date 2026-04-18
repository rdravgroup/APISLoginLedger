using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal
{
    public class StayUpdatedRequest
    {
        [Required]
        [EmailAddress]
        [StringLength(33, ErrorMessage = "Email must not exceed 33 characters")]
        public string Email { get; set; } = string.Empty;

        [StringLength(50, ErrorMessage = "Name must not exceed 50 characters")]
        public string? FirstName { get; set; }
    }
}
