using store_app_apis.Repos;
using store_app_apis.Service;

namespace store_app_apis.Container
{
    /// <summary>
    /// Implementation of background ledger maintenance tasks
    /// These are scheduled/automated and do NOT require API calls
    /// </summary>
    public class CustomerLedgerBackgroundService : ICustomerLedgerBackgroundService
    {
        private readonly ICustomerLedgerService _ledgerService;
        private readonly StoreAppContext _context;
        private readonly ILogger<CustomerLedgerBackgroundService> _logger;
        private BackgroundJobStatusDTO _jobStatus;

        public CustomerLedgerBackgroundService(
            ICustomerLedgerService ledgerService,
            StoreAppContext context,
            ILogger<CustomerLedgerBackgroundService> logger)
        {
            _ledgerService = ledgerService ?? throw new ArgumentNullException(nameof(ledgerService));
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _logger = logger;
            _jobStatus = new BackgroundJobStatusDTO
            {
                AgeingUpdateStatus = "Pending",
                OutstandingRefreshStatus = "Pending",
                SnapshotCreationStatus = "Pending"
            };
        }

        /// <summary>
        /// Daily task: Update ageing buckets and days overdue for all companies
        /// Run at 2 AM every night via Windows Task Scheduler or hangfire
        /// </summary>
        public async Task UpdateAllAgeingBucketsAsync()
        {
            try
            {
                _logger?.LogInformation("[BACKGROUND-TASK] Starting: Update Ageing Buckets for all companies");
                _jobStatus.LastAgeingUpdateTime = DateTime.UtcNow;
                _jobStatus.AgeingUpdateStatus = "Running";

                // Get all active companies
                var companies = _context.TblCompaniesImproved
                    .Where(c => c.Status == "active")
                    .Select(c => c.CompanyId)
                    .ToList();

                int successCount = 0;
                int failureCount = 0;

                foreach (var companyId in companies)
                {
                    try
                    {
                        _logger?.LogInformation($"[BACKGROUND-TASK] Updating ageing for company: {companyId}");
                        
                        var response = await _ledgerService.UpdateAgeingBuckets(companyId);
                        
                        if (response?.Result == "pass")
                        {
                            successCount++;
                            _logger?.LogInformation($"[BACKGROUND-TASK] ✓ Ageing updated for {companyId}");
                        }
                        else
                        {
                            failureCount++;
                            _logger?.LogWarning($"[BACKGROUND-TASK] ✗ Failed to update ageing for {companyId}: {response?.ErrorMessage}");
                        }
                    }
                    catch (Exception ex)
                    {
                        failureCount++;
                        _logger?.LogError($"[BACKGROUND-TASK] Error updating ageing for {companyId}: {ex.Message}");
                    }
                }

                _jobStatus.AgeingUpdateStatus = "Success";
                _logger?.LogInformation($"[BACKGROUND-TASK] Completed: Ageing Buckets updated for {successCount} companies, {failureCount} failed");
            }
            catch (Exception ex)
            {
                _jobStatus.AgeingUpdateStatus = "Failed";
                _jobStatus.LastError = ex.Message;
                _logger?.LogError($"[BACKGROUND-TASK] Fatal error in UpdateAllAgeingBucketsAsync: {ex.Message}");
            }
        }

        /// <summary>
        /// Periodic task (every 4 hours): Refresh outstanding summary for all companies
        /// Recalculates total outstanding, average days to payment, collection risk, etc.
        /// </summary>
        public async Task RefreshAllOutstandingSummariesAsync()
        {
            try
            {
                _logger?.LogInformation("[BACKGROUND-TASK] Starting: Refresh Outstanding Summaries for all companies");
                _jobStatus.LastOutstandingRefreshTime = DateTime.UtcNow;
                _jobStatus.OutstandingRefreshStatus = "Running";

                // Get all active companies
                var companies = _context.TblCompaniesImproved
                    .Where(c => c.Status == "active")
                    .Select(c => c.CompanyId)
                    .ToList();

                int successCount = 0;
                int failureCount = 0;

                foreach (var companyId in companies)
                {
                    try
                    {
                        _logger?.LogInformation($"[BACKGROUND-TASK] Refreshing outstanding for company: {companyId}");
                        
                        var response = await _ledgerService.RefreshOutstandingSummary(companyId);
                        
                        if (response?.Result == "pass")
                        {
                            successCount++;
                            _logger?.LogInformation($"[BACKGROUND-TASK] ✓ Outstanding refreshed for {companyId}");
                        }
                        else
                        {
                            failureCount++;
                            _logger?.LogWarning($"[BACKGROUND-TASK] ✗ Failed to refresh outstanding for {companyId}: {response?.ErrorMessage}");
                        }
                    }
                    catch (Exception ex)
                    {
                        failureCount++;
                        _logger?.LogError($"[BACKGROUND-TASK] Error refreshing outstanding for {companyId}: {ex.Message}");
                    }
                }

                _jobStatus.OutstandingRefreshStatus = "Success";
                _logger?.LogInformation($"[BACKGROUND-TASK] Completed: Outstanding refreshed for {successCount} companies, {failureCount} failed");
            }
            catch (Exception ex)
            {
                _jobStatus.OutstandingRefreshStatus = "Failed";
                _jobStatus.LastError = ex.Message;
                _logger?.LogError($"[BACKGROUND-TASK] Fatal error in RefreshAllOutstandingSummariesAsync: {ex.Message}");
            }
        }

        /// <summary>
        /// Monthly task (1st day of month): Create ageing snapshot for all companies
        /// Snapshots are used for historical trend analysis and year-over-year comparisons
        /// </summary>
        public async Task CreateMonthlyAgeingSnapshotsAsync()
        {
            try
            {
                _logger?.LogInformation("[BACKGROUND-TASK] Starting: Create Monthly Ageing Snapshots for all companies");
                _jobStatus.LastSnapshotCreationTime = DateTime.UtcNow;
                _jobStatus.SnapshotCreationStatus = "Running";

                // Get all active companies
                var companies = _context.TblCompaniesImproved
                    .Where(c => c.Status == "active")
                    .Select(c => c.CompanyId)
                    .ToList();

                int successCount = 0;
                int failureCount = 0;

                foreach (var companyId in companies)
                {
                    try
                    {
                        _logger?.LogInformation($"[BACKGROUND-TASK] Creating ageing snapshot for company: {companyId}");
                        
                        var response = await _ledgerService.CreateAgeingSnapshot(companyId, "SYSTEM_BACKGROUND_JOB");
                        
                        if (response?.Result == "pass")
                        {
                            successCount++;
                            _logger?.LogInformation($"[BACKGROUND-TASK] ✓ Snapshot created for {companyId}");
                        }
                        else
                        {
                            failureCount++;
                            _logger?.LogWarning($"[BACKGROUND-TASK] ✗ Failed to create snapshot for {companyId}: {response?.ErrorMessage}");
                        }
                    }
                    catch (Exception ex)
                    {
                        failureCount++;
                        _logger?.LogError($"[BACKGROUND-TASK] Error creating snapshot for {companyId}: {ex.Message}");
                    }
                }

                _jobStatus.SnapshotCreationStatus = "Success";
                _logger?.LogInformation($"[BACKGROUND-TASK] Completed: Snapshots created for {successCount} companies, {failureCount} failed");
            }
            catch (Exception ex)
            {
                _jobStatus.SnapshotCreationStatus = "Failed";
                _jobStatus.LastError = ex.Message;
                _logger?.LogError($"[BACKGROUND-TASK] Fatal error in CreateMonthlyAgeingSnapshotsAsync: {ex.Message}");
            }
        }

        /// <summary>
        /// Get the current status of all background jobs
        /// </summary>
        public async Task<BackgroundJobStatusDTO> GetBackgroundJobStatusAsync()
        {
            return await Task.FromResult(_jobStatus);
        }
    }
}
