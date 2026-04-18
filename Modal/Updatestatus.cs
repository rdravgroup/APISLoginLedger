using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal
{
    public class Updatestatus
    {
        [Required(ErrorMessage = "Username is required")]
        [StringLength(50, MinimumLength = 3, ErrorMessage = "Username must be between 3 and 50 characters")]
        public string username { get; set; } = string.Empty;
        public bool status { get; set; }
        
    }
}