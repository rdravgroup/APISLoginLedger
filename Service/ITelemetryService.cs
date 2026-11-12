namespace store_app_apis.Service
{
    public interface ITelemetryService
    {
        Task RecordConversationAsync(string companyId, string? userId, string prompt, string responseSnippet, int tokensEstimated, CancellationToken cancellationToken = default);
    }
}
