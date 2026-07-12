using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal
{
    public class AiChatRequest
    {
        [Required]
        [StringLength(2000, MinimumLength = 1)]
        public string Message { get; set; } = string.Empty;
        public string? CompanyId { get; set; }
    }
}

