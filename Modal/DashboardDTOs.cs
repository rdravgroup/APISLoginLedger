namespace store_app_apis.Modal;

/// <summary>Company-scoped dashboard KPI values for a date range.</summary>
public sealed class DashboardSummaryDto
{
    public DateTime FromDate { get; init; }
    public DateTime ToDate { get; init; }
    public decimal TotalAR { get; init; }
    public decimal TotalPaid { get; init; }
    public decimal OverdueAmount { get; init; }
    public int ActiveCustomers { get; init; }
    public int InvoiceCount { get; init; }
    public int PurchaseCount { get; init; }
    public int OrderCount { get; init; }
    public decimal TotalSales { get; init; }
    public decimal TotalSalesReturns { get; init; }
    public decimal SalesRefunds { get; init; }
    public decimal NetSales { get; init; }
    public decimal TotalPurchases { get; init; }
    public decimal TotalPurchaseReturns { get; init; }
    public decimal PurchaseRefunds { get; init; }
    public IReadOnlyList<DashboardAssessmentTrendDto> AssessmentTrends { get; init; } = [];
    public IReadOnlyList<DashboardMonthlyTrendDto> MonthlyTrends { get; init; } = [];
    public IReadOnlyList<DashboardCategoryDto> Categories { get; init; } = [];
    public IReadOnlyList<DashboardAlertDto> Alerts { get; init; } = [];
    public IReadOnlyList<DashboardTransactionDto> RecentTransactions { get; init; } = [];
}

/// <summary>Sales, purchase, and product-category trend series.</summary>
public sealed class DashboardAnalyticsDto
{
    public IReadOnlyList<DashboardAssessmentTrendDto> AssessmentTrends { get; init; } = [];
    public IReadOnlyList<DashboardMonthlyTrendDto> MonthlyTrends { get; init; } = [];
    public IReadOnlyList<DashboardCategoryDto> Categories { get; init; } = [];
    public IReadOnlyList<DashboardTopProductDto> TopProducts { get; init; } = [];
}

/// <summary>Current company inventory value and stock/approval counts.</summary>
public sealed class DashboardStockSummaryDto
{
    public decimal CurrentStockValue { get; init; }
    public decimal CurrentStockQuantity { get; init; }
    public int LowStockCount { get; init; }
    public int PendingApprovalCount { get; init; }
}

/// <summary>Sales and purchase totals for an assessment year.</summary>
public sealed class DashboardAssessmentTrendDto
{
    public int AssessmentYear { get; init; }
    public decimal Sales { get; init; }
    public decimal Purchases { get; init; }
}

/// <summary>Sales and purchase totals for a calendar month.</summary>
public sealed class DashboardMonthlyTrendDto
{
    public int Year { get; init; }
    public int Month { get; init; }
    public decimal Sales { get; init; }
    public decimal Purchases { get; init; }
}

/// <summary>Product inventory distribution for a category.</summary>
public sealed class DashboardCategoryDto
{
    public string CategoryCode { get; init; } = string.Empty;
    public string CategoryName { get; init; } = string.Empty;
    public int ProductCount { get; init; }
    public decimal StockQuantity { get; init; }
}

/// <summary>Best-selling product totals for the dashboard date range.</summary>
public sealed class DashboardTopProductDto
{
    public string ProductId { get; init; } = string.Empty;
    public string ProductName { get; init; } = string.Empty;
    public decimal QuantitySold { get; init; }
    public decimal SalesAmount { get; init; }
}

/// <summary>A company dashboard notification or operational alert.</summary>
public sealed class DashboardAlertDto
{
    public string Type { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Detail { get; init; } = string.Empty;
    public decimal? Amount { get; init; }
    public DateTime? Date { get; init; }
    public string Route { get; init; } = string.Empty;
}

/// <summary>A recent sales, purchase, refund, or ledger transaction.</summary>
public sealed class DashboardTransactionDto
{
    public DateTime Date { get; init; }
    public string Type { get; init; } = string.Empty;
    public string Reference { get; init; } = string.Empty;
    public string Party { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public string Status { get; init; } = string.Empty;
    public string Route { get; init; } = string.Empty;
}

/// <summary>A quick-search result that links to its relevant page.</summary>
public sealed class DashboardSearchResultDto
{
    public string Type { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
    public string Detail { get; init; } = string.Empty;
    public string Route { get; init; } = string.Empty;
}
