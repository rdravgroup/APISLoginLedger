using Microsoft.EntityFrameworkCore;
using store_app_apis.Repos.Models;
using store_app_apis.Repos;

namespace store_app_apis.Service
{
    public class TelemetryService : ITelemetryService
    {
        private readonly StoreAppContext _db;

        public TelemetryService(StoreAppContext db)
        {
            _db = db;
        }

        public async Task RecordConversationAsync(string companyId, string? userId, string prompt, string responseSnippet, int tokensEstimated, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(companyId)) companyId = "global";

            var telemetry = new TblAiTelemetry
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                UserId = userId,
                Prompt = prompt?.Length > 4000 ? prompt.Substring(0, 4000) : prompt,
                ResponseSnippet = responseSnippet?.Length > 2000 ? responseSnippet.Substring(0, 2000) : responseSnippet ?? string.Empty,
                TokensEstimated = tokensEstimated,
                CreatedAt = DateTime.UtcNow
            };

            _db.TblAiTelemetries.Add(telemetry);

            var agg = await _db.TblAiUsageAggregates.FindAsync(new object[] { companyId }, cancellationToken);
            if (agg == null)
            {
                agg = new TblAiUsageAggregate { CompanyId = companyId, TotalRequests = 1, TotalTokens = tokensEstimated, LastUpdated = DateTime.UtcNow };
                _db.TblAiUsageAggregates.Add(agg);
            }
            else
            {
                agg.TotalRequests += 1;
                agg.TotalTokens += tokensEstimated;
                agg.LastUpdated = DateTime.UtcNow;
                _db.TblAiUsageAggregates.Update(agg);
            }

            await _db.SaveChangesAsync(cancellationToken);
        }
    }
}
