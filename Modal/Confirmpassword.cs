using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal
{
    public class Confirmpassword
    {
        [Required]
        public int userid { get; set; }

        [Required]
        [RegularExpression(@"^\d{6}$", ErrorMessage = "OTP must be 6 digits")]
        public string otptext { get; set; } = string.Empty;
    }
}