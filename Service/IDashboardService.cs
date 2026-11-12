using store_app_apis.Modal;

namespace store_app_apis.Service;

public interface IDashboardService
{
    Task<DashboardSummaryDto> GetSummaryAsync(
        string companyId,
        DateTime fromDate,
        DateTime toDate,
        string? customerId,
        CancellationToken cancellationToken);

    Task<DashboardAnalyticsDto> GetAnalyticsAsync(
        string companyId,
        DateTime fromDate,
        DateTime toDate,
        string? customerId,
        CancellationToken cancellationToken);

    Task<DashboardStockSummaryDto> GetStockSummaryAsync(
        string companyId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<DashboardSearchResultDto>> SearchAsync(
        string companyId,
        string search,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<DashboardAlertDto>> GetAlertsAsync(
        string companyId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<DashboardTransactionDto>> GetRecentTransactionsAsync(
        string companyId,
        DateTime fromDate,
        DateTime toDate,
        string? customerId,
        CancellationToken cancellationToken);
}
