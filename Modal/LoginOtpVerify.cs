using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal
{
    public class LoginOtpVerify
    {
        [Required(ErrorMessage = "Email is required")]
        [EmailAddress(ErrorMessage = "Invalid email address")]
        public string Email { get; set; } = string.Empty;

        [Required]
        [RegularExpression(@"^\d{6}$", ErrorMessage = "OTP must be 6 digits")]
        public string otptext { get; set; } = string.Empty;
    }
}
