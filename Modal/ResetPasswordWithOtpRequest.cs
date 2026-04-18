using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal
{
    /// <summary>
    /// DTO for resetting password using OTP sent to email
    /// User provides new password and OTP received in email
    /// </summary>
    public class ResetPasswordWithOtpRequest
    {
        // Either email or username must be provided - validation handled in controller
        public string Email { get; set; } = string.Empty;
        
        // Alternative: username can be used instead of email
        public string Username { get; set; } = string.Empty;

        [Required(ErrorMessage = "OTP is required")]
        [RegularExpression(@"^\d{6}$", ErrorMessage = "OTP must be 6 digits")]
        public string Otp { get; set; } = string.Empty;

        [Required(ErrorMessage = "New password is required")]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be between 8 and 100 characters")]
        [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[@$!%*?&])[A-Za-z\d@$!%*?&]{8,}$",
            ErrorMessage = "Password must contain at least one uppercase letter, one lowercase letter, one number, and one special character (@$!%*?&)")]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Password confirmation is required")]
        [Compare("NewPassword", ErrorMessage = "Passwords do not match")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}
