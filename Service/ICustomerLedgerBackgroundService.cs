namespace store_app_apis.Service
{
    /// <summary>
    /// Background service for automated ledger maintenance tasks
    /// These tasks run on a schedule, not triggered by API calls
    /// </summary>
    public interface ICustomerLedgerBackgroundService
    {
        /// <summary>
        /// Run daily: Update ageing buckets for all companies (0-30, 31-60, 61-90, 90+)
        /// Should be scheduled to run every night at 2 AM
        /// </summary>
        Task UpdateAllAgeingBucketsAsync();

        /// <summary>
        /// Run every 4 hours: Refresh outstanding summary for all companies
        /// Recalculates total outstanding, average days to pay, etc.
        /// </summary>
        Task RefreshAllOutstandingSummariesAsync();

        /// <summary>
        /// Run monthly on 1st day: Create ageing snapshot for all companies
        /// Used for historical trend analysis and reporting
        /// </summary>
        Task CreateMonthlyAgeingSnapshotsAsync();

        /// <summary>
        /// Get status and last run time of background tasks
        /// </summary>
        Task<BackgroundJobStatusDTO> GetBackgroundJobStatusAsync();
    }

    public class BackgroundJobStatusDTO
    {
        public DateTime LastAgeingUpdateTime { get; set; }
        public DateTime LastOutstandingRefreshTime { get; set; }
        public DateTime LastSnapshotCreationTime { get; set; }
        public string AgeingUpdateStatus { get; set; } // Success, Failed, Pending
        public string OutstandingRefreshStatus { get; set; }
        public string SnapshotCreationStatus { get; set; }
        public string LastError { get; set; }
    }
}
