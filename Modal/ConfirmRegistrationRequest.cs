using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal
{
    /// <summary>
    /// Simple confirm registration model
    /// After OTP verification, user gets 'user' role by default
    /// Super admin can change role after login
    /// </summary>
    public class ConfirmRegistrationRequest
    {
        [Required(ErrorMessage = "Email is required")]
        [EmailAddress(ErrorMessage = "Invalid email address")]
        public required string Email { get; set; }

        [Required(ErrorMessage = "OTP is required")]
        [StringLength(6, MinimumLength = 6, ErrorMessage = "OTP must be 6 digits")]
        public required string Otptext { get; set; }
    }
}
