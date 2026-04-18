using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal
{
    public class Updatepassword
    {
        [Required]
        public string username { get; set; } = string.Empty;

        [Required]
        [StringLength(100, MinimumLength = 8)]
        [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[@$!%*?&])[A-Za-z\d@$!%*?&]{8,}$")]
        public string password { get; set; } = string.Empty;

        [Required]
        [RegularExpression(@"^\d{6}$", ErrorMessage = "OTP must be 6 digits")]
        public string otptext { get; set; } = string.Empty;
    }
}