using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal
{
    /// <summary>
    /// DTO for login with email and password
    /// Used when user has already set up a password
    /// </summary>
    /// DTO for login with username or email and password
    /// Used when user has already set up a password
    public class LoginWithPasswordRequest
    {
        [Required(ErrorMessage = "Identifier (username or email) is required")]
        public string Identifier { get; set; } = string.Empty;

        [Required(ErrorMessage = "Password is required")]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be between 8 and 100 characters")]
        public string Password { get; set; } = string.Empty;
    }
}

