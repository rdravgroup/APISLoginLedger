using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal
{
    public class UpdateRole
    {
        [Required(ErrorMessage = "Username is required")]
        [StringLength(50, MinimumLength = 3, ErrorMessage = "Username must be between 3 and 50 characters")]
        public string? username { get; set; }
        
        [Required(ErrorMessage = "Role is required")]
        [StringLength(20, MinimumLength = 3, ErrorMessage = "Role must be between 3 and 20 characters")]
        public string? role { get; set; }
    }
}
