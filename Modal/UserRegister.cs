using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal
{
    public class UserRegister
    {
        [Required(ErrorMessage = "Email is required")]
        [EmailAddress(ErrorMessage = "Invalid email address")]
        public string Email { get; set; } = string.Empty;

        [StringLength(50)]
        public string Role { get; set; } = "guest";
    }
}
