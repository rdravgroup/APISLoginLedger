using System;
namespace store_app_apis.Repos.Models
{
    public class TblAiTelemetry
    {
        public Guid Id { get; set; }
        public string CompanyId { get; set; } = string.Empty;
        public string? UserId { get; set; }
        public string Prompt { get; set; } = string.Empty;
        public string ResponseSnippet { get; set; } = string.Empty;
        public int TokensEstimated { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
