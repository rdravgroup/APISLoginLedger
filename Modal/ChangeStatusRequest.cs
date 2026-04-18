using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal
{
    public class ChangeStatusRequest
    {
        [Required]
        public int RecId { get; set; }

        [Required]
        [StringLength(5)]
        public string Status { get; set; } = string.Empty; // e.g. "Y" or "N"
    }
}
