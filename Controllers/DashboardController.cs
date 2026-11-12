using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using store_app_apis.Modal;
using store_app_apis.Service;
using System.Globalization;
using System.Security.Claims;

namespace store_app_apis.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public sealed class DashboardController(IDashboardService dashboardService) : ControllerBase
{
    /// <summary>Returns dashboard KPIs using the authenticated company scope.</summary>
    [ProducesResponseType(typeof(DashboardSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [HttpGet("summary")]
    public async Task<ActionResult<DashboardSummaryDto>> GetSummary(
        [FromQuery] string? companyId,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] string? assessmentYear,
        [FromQuery] string groupBy = "month",
        [FromQuery] string? customerId = null,
        CancellationToken cancellationToken = default)
    {
        var effectiveCompanyId = ResolveCompanyId(companyId);
        if (effectiveCompanyId == null)
            return Forbid();

        DateTime? assessmentStart = ParseAssessmentYear(assessmentYear);
        var start = fromDate?.Date ?? assessmentStart
            ?? GetAssessmentYearStart(DateTime.Today);
        var end = toDate?.Date ?? (assessmentStart.HasValue
            ? assessmentStart.Value.AddYears(1).AddDays(-1)
            : GetAssessmentYearStart(DateTime.Today).AddYears(1).AddDays(-1));

        if (start > end)
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid date range",
                Detail = "fromDate must be on or before toDate.",
                Status = StatusCodes.Status400BadRequest
            });
        if (!string.IsNullOrWhiteSpace(assessmentYear) && assessmentStart == null)
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid assessment year",
                Detail = "assessmentYear must start with a valid four-digit year, such as 2026 or 2026-2027.",
                Status = StatusCodes.Status400BadRequest
            });
        if (groupBy is not ("month" or "assessmentYear"))
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid grouping",
                Detail = "groupBy must be 'month' or 'assessmentYear'.",
                Status = StatusCodes.Status400BadRequest
            });

        var result = await dashboardService.GetSummaryAsync(
            effectiveCompanyId, start, end, customerId, cancellationToken);
        return Ok(result);
    }

    /// <summary>Returns current inventory valuation and operational counts.</summary>
    [ProducesResponseType(typeof(DashboardStockSummaryDto), StatusCodes.Status200OK)]
    [HttpGet("stock")]
    public async Task<ActionResult<DashboardStockSummaryDto>> GetStockSummary(
        [FromQuery] string? companyId,
        CancellationToken cancellationToken = default)
    {
        var effectiveCompanyId = ResolveCompanyId(companyId);
        if (effectiveCompanyId == null)
            return Forbid();
        var stock = await dashboardService.GetStockSummaryAsync(effectiveCompanyId, cancellationToken);
        return Ok(stock);
    }

    /// <summary>Returns assessment-year, monthly, and category analytics.</summary>
    [ProducesResponseType(typeof(DashboardAnalyticsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [HttpGet("analytics")]
    public async Task<ActionResult<DashboardAnalyticsDto>> GetAnalytics(
        [FromQuery] string? companyId,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] string? customerId = null,
        CancellationToken cancellationToken = default)
    {
        var effectiveCompanyId = ResolveCompanyId(companyId);
        if (effectiveCompanyId == null)
            return Forbid();
        var start = fromDate?.Date ?? GetAssessmentYearStart(DateTime.Today);
        var end = toDate?.Date ?? GetAssessmentYearStart(DateTime.Today).AddYears(1).AddDays(-1);
        if (start > end)
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid date range",
                Detail = "fromDate must be on or before toDate.",
                Status = StatusCodes.Status400BadRequest
            });
        var analytics = await dashboardService.GetAnalyticsAsync(
            effectiveCompanyId, start, end, customerId, cancellationToken);
        return Ok(analytics);
    }

    /// <summary>Returns recent company transactions in the requested date range.</summary>
    [ProducesResponseType(typeof(IReadOnlyList<DashboardTransactionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [HttpGet("transactions")]
    public async Task<ActionResult<IReadOnlyList<DashboardTransactionDto>>> GetTransactions(
        [FromQuery] string? companyId,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] string? customerId = null,
        CancellationToken cancellationToken = default)
    {
        var effectiveCompanyId = ResolveCompanyId(companyId);
        if (effectiveCompanyId == null)
            return Forbid();
        var start = fromDate?.Date ?? GetAssessmentYearStart(DateTime.Today);
        var end = toDate?.Date ?? GetAssessmentYearStart(DateTime.Today).AddYears(1).AddDays(-1);
        if (start > end)
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid date range",
                Detail = "fromDate must be on or before toDate.",
                Status = StatusCodes.Status400BadRequest
            });
        var transactions = await dashboardService.GetRecentTransactionsAsync(
            effectiveCompanyId, start, end, customerId, cancellationToken);
        return Ok(transactions);
    }

    /// <summary>Returns overdue, low-stock, and pending-approval alerts.</summary>
    [ProducesResponseType(typeof(IReadOnlyList<DashboardAlertDto>), StatusCodes.Status200OK)]
    [HttpGet("alerts")]
    public async Task<ActionResult<IReadOnlyList<DashboardAlertDto>>> GetAlerts(
        [FromQuery] string? companyId,
        CancellationToken cancellationToken = default)
    {
        var effectiveCompanyId = ResolveCompanyId(companyId);
        if (effectiveCompanyId == null)
            return Forbid();
        var alerts = await dashboardService.GetAlertsAsync(effectiveCompanyId, cancellationToken);
        return Ok(alerts);
    }

    /// <summary>Searches invoices, customers, and products within the company scope.</summary>
    [ProducesResponseType(typeof(IReadOnlyList<DashboardSearchResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [HttpGet("search")]
    public async Task<ActionResult<IReadOnlyList<DashboardSearchResultDto>>> Search(
        [FromQuery] string? companyId,
        [FromQuery] string query,
        CancellationToken cancellationToken = default)
    {
        var effectiveCompanyId = ResolveCompanyId(companyId);
        if (effectiveCompanyId == null)
            return Forbid();
        if (string.IsNullOrWhiteSpace(query) || query.Trim().Length < 2)
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid search query",
                Detail = "Search text must contain at least two characters.",
                Status = StatusCodes.Status400BadRequest
            });

        var results = await dashboardService.SearchAsync(
            effectiveCompanyId, query, cancellationToken);
        return Ok(results);
    }

    private string? ResolveCompanyId(string? requestedCompanyId)
    {
        var tokenCompanyId = User.FindFirst("CompanyId")?.Value;
        var role = (User.FindFirst(ClaimTypes.Role)?.Value
            ?? User.FindFirst("Role")?.Value ?? string.Empty)
            .Replace('-', '_')
            .Replace(' ', '_')
            .ToLowerInvariant();
        var isSuperAdmin = role is "super_admin" or "superadmin"
            or "super_duper_admin" or "superduper";

        if (isSuperAdmin)
            return string.IsNullOrWhiteSpace(requestedCompanyId)
                ? tokenCompanyId
                : requestedCompanyId.Trim();

        return tokenCompanyId;
    }

    private static DateTime GetAssessmentYearStart(DateTime date)
        => new(date.Month >= 4 ? date.Year : date.Year - 1, 4, 1);

    private static DateTime? ParseAssessmentYear(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var firstYearText = value.Trim().Split('-', StringSplitOptions.TrimEntries)[0];
        if (!int.TryParse(firstYearText, NumberStyles.None, CultureInfo.InvariantCulture, out var year)
            || year < 1900 || year > 9998)
            return null;
        return new DateTime(year, 4, 1);
    }
}
