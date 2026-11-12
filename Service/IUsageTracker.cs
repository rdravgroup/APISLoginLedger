namespace store_app_apis.Service
{
    public interface IUsageTracker
    {
        /// Try to acquire one request slot for the given company within the current minute window.
        /// Returns true when allowed, false when rate limit exceeded. 'remaining' is remaining quota.
        bool TryAcquire(string companyId, int maxPerMinute, out int remaining);

        /// Get current usage count and remaining for diagnostics
        (int count, int remaining) GetUsage(string companyId, int maxPerMinute);
    }
}
