using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal
{
    public class Resetpassword
    {
        // Either email or username must be provided - validation handled in controller
        public string? email { get; set; }
        
        // Alternative: username can be used instead of email
        public string? username { get; set; }

        // Old password is optional - only required if user already has a password set
        // Can be null/empty if user is resetting for the first time after OTP verification
        [StringLength(100, MinimumLength = 8)]
        public string? oldpassword { get; set; }

        [StringLength(100, MinimumLength = 8)]
        [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[@$!%*?&])[A-Za-z\d@$!%*?&]{8,}$")]
        public string? newpassword { get; set; }
    }
}
