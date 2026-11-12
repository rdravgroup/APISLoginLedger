using System;
namespace store_app_apis.Repos.Models
{
    public class TblAiUsageAggregate
    {
        public string CompanyId { get; set; } = string.Empty; // PK
        public long TotalRequests { get; set; }
        public long TotalTokens { get; set; }
        public DateTime LastUpdated { get; set; } = DateTime.UtcNow;
    }
}
