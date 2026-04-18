using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal
{
    public class BroadcastRequest
    {
        [Required]
        public string Subject { get; set; } = string.Empty;

        [Required]
        public string Body { get; set; } = string.Empty;
    }
}
