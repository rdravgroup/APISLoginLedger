using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal
{
    /// <summary>
    /// Simple user registration model - only email required
    /// All users get 'user' role by default after registration
    /// Super admin can assign roles after login
    /// </summary>
    public class UserInitialRegister
    {
        [Required(ErrorMessage = "Email is required")]
        [EmailAddress(ErrorMessage = "Invalid email address")]
        public required string Email { get; set; }
    }
}
