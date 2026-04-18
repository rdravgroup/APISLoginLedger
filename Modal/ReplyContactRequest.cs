using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal
{
    public class ReplyContactRequest
    {
        [Required]
        public int RecId { get; set; }

        [Required]
        [StringLength(2000)]
        public string Message { get; set; } = string.Empty;
    }
}
