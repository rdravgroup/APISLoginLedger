using Microsoft.EntityFrameworkCore;
using store_app_apis.Modal;
using store_app_apis.Repos;
using store_app_apis.Service;

namespace store_app_apis.Container;

public sealed class DashboardService(StoreAppContext db) : IDashboardService
{
    private static readonly string[] ExcludedPurchaseStatuses = ["cancelled", "draft"];

    public async Task<DashboardSummaryDto> GetSummaryAsync(
        string companyId,
        DateTime fromDate,
        DateTime toDate,
        string? customerId,
        CancellationToken cancellationToken)
    {
        customerId = string.IsNullOrWhiteSpace(customerId) ? null : customerId.Trim();
        var from = fromDate.Date;
        var endExclusive = toDate.Date.AddDays(1);

        var invoiceQuery = db.TblInvoicesHeaders.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsInactive
                && (customerId == null || row.CustomerId == customerId)
                && row.InvoiceDate >= from && row.InvoiceDate < endExclusive);
        var purchaseQuery = db.TblPurchaseInvoices.AsNoTracking()
            .Where(row => row.CompanyId == companyId
                && !ExcludedPurchaseStatuses.Contains(row.Status.ToLower())
                && row.InvoiceDate >= from && row.InvoiceDate < endExclusive);
        var salesReturnQuery = db.TblSalesReturns.AsNoTracking()
            .Where(row => row.CompanyId == companyId
                && (customerId == null || row.CustomerId == customerId)
                && row.Status.ToLower() != "cancelled"
                && row.ReturnDate >= from && row.ReturnDate < endExclusive);
        var salesRefundQuery = db.TblSalesReturns.AsNoTracking()
            .Where(row => row.CompanyId == companyId
                && (customerId == null || row.CustomerId == customerId)
                && row.Status.ToLower() != "cancelled"
                && row.ReturnType.ToLower() == "refund"
                && (row.RefundDate ?? row.ReturnDate) >= from
                && (row.RefundDate ?? row.ReturnDate) < endExclusive);
        var purchaseReturnQuery = db.TblPurchaseReturns.AsNoTracking()
            .Where(row => row.CompanyId == companyId
                && row.Status.ToLower() == "approved"
                && row.ReturnDate >= from && row.ReturnDate < endExclusive);
        var purchaseRefundQuery = db.TblPurchaseRefunds.AsNoTracking()
            .Where(row => row.CompanyId == companyId
                && row.RefundDate >= from && row.RefundDate < endExclusive);

        var ledgerSummary = await db.TblCustomerOutstandings.AsNoTracking()
            .Where(row => row.CompanyId == companyId
                && (customerId == null || row.CustomerId == customerId))
            .GroupBy(_ => 1)
            .Select(group => new
            {
                TotalAR = group.Sum(row => row.OutstandingAmount),
                Overdue = group.Sum(row =>
                    row.Overdue_31_60 + row.Overdue_61_90 + row.Overdue_90Plus)
            })
            .SingleOrDefaultAsync(cancellationToken);
        var totalPaid = await db.TblCustomerLedgers.AsNoTracking()
            .Where(row => row.CompanyId == companyId
                && (customerId == null || row.CustomerId == customerId)
                && row.IsActive != false
                && row.ReferenceType != null
                && row.ReferenceType.ToLower() == "payment"
                && row.ReferenceDate >= from && row.ReferenceDate < endExclusive)
            .GroupBy(_ => 1)
            .Select(group => group.Sum(row => row.CreditAmount))
            .SingleOrDefaultAsync(cancellationToken);

        var sales = await invoiceQuery
            .GroupBy(_ => 1)
            .Select(group => new { Count = group.Count(), Amount = group.Sum(row => row.TotalAmount ?? 0m) })
            .SingleOrDefaultAsync(cancellationToken);

        var purchases = await purchaseQuery
            .GroupBy(_ => 1)
            .Select(group => new { Count = group.Count(), Amount = group.Sum(row => row.GrandTotal) })
            .SingleOrDefaultAsync(cancellationToken);

        var salesReturns = await salesReturnQuery
            .GroupBy(_ => 1)
            .Select(group => group.Sum(row => row.GrandTotal))
            .SingleOrDefaultAsync(cancellationToken);
        var salesRefunds = await salesRefundQuery
            .GroupBy(_ => 1)
            .Select(group => group.Sum(row => row.GrandTotal))
            .SingleOrDefaultAsync(cancellationToken);

        var purchaseReturns = await purchaseReturnQuery
            .GroupBy(_ => 1)
            .Select(group => group.Sum(row => row.GrandTotal))
            .SingleOrDefaultAsync(cancellationToken);

        var purchaseRefunds = await purchaseRefundQuery
            .GroupBy(_ => 1)
            .Select(group => group.Sum(row => row.RefundAmount))
            .SingleOrDefaultAsync(cancellationToken);

        var activeCustomers = customerId == null
            ? await db.TblCustomers.AsNoTracking()
                .CountAsync(row => row.CompanyId == companyId && row.IsActive, cancellationToken)
            : await db.TblCustomers.AsNoTracking()
                .CountAsync(row => row.CompanyId == companyId && row.UniqueKeyID == customerId && row.IsActive, cancellationToken);
        var invoiceCount = await invoiceQuery.CountAsync(cancellationToken);

        return new DashboardSummaryDto
        {
            FromDate = from,
            ToDate = toDate.Date,
            TotalAR = ledgerSummary?.TotalAR ?? 0m,
            TotalPaid = totalPaid,
            OverdueAmount = ledgerSummary?.Overdue ?? 0m,
            ActiveCustomers = activeCustomers,
            InvoiceCount = invoiceCount,
            PurchaseCount = purchases?.Count ?? 0,
            OrderCount = await db.TblPurchaseOrders.AsNoTracking()
                .CountAsync(row => row.CompanyId == companyId
                    && row.PoDate >= from && row.PoDate < endExclusive
                    && row.Status.ToLower() != "cancelled", cancellationToken),
            TotalSales = sales?.Amount ?? 0m,
            TotalSalesReturns = salesReturns,
            SalesRefunds = salesRefunds,
            NetSales = (sales?.Amount ?? 0m) - salesReturns,
            TotalPurchases = purchases?.Amount ?? 0m,
            TotalPurchaseReturns = purchaseReturns,
            PurchaseRefunds = purchaseRefunds,
            Alerts = [],
            RecentTransactions = []
        };
    }

    public async Task<DashboardStockSummaryDto> GetStockSummaryAsync(
        string companyId,
        CancellationToken cancellationToken)
    {
        var activeProducts = db.TblProducts.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.IsActive != false);
        var stock = await activeProducts
            .GroupBy(_ => 1)
            .Select(group => new
            {
                Quantity = group.Sum(row => row.StockQty ?? 0m),
                Value = group.Sum(row => (row.StockQty ?? 0m)
                    * ((row.PurchaseRate.HasValue && row.PurchaseRate.Value > 0m)
                        ? row.PurchaseRate.Value
                        : row.LastPurchaseRate ?? row.RateWithoutTax ?? 0m)),
                LowStockCount = group.Count(row =>
                    ((row.ReorderLevel ?? 0m) > 0m || (row.MinStockQty ?? 0m) > 0m)
                    && (row.StockQty ?? 0m) <= ((row.ReorderLevel ?? 0m) > 0m
                        ? row.ReorderLevel!.Value
                        : row.MinStockQty ?? 0m))
            })
            .SingleOrDefaultAsync(cancellationToken);
        var pendingPurchaseOrders = await db.TblPurchaseOrders.AsNoTracking()
            .CountAsync(row => row.CompanyId == companyId
                && row.Status != null
                && new[] { "pending", "submitted", "pending_approval", "awaiting_approval" }
                    .Contains(row.Status.ToLower().Replace(" ", "_")), cancellationToken);
        var pendingPurchaseReturns = await db.TblPurchaseReturns.AsNoTracking()
            .CountAsync(row => row.CompanyId == companyId
                && row.Status != null
                && new[] { "pending", "submitted", "pending_approval", "awaiting_approval" }
                    .Contains(row.Status.ToLower().Replace(" ", "_")), cancellationToken);
        return new DashboardStockSummaryDto
        {
            CurrentStockValue = stock?.Value ?? 0m,
            CurrentStockQuantity = stock?.Quantity ?? 0m,
            LowStockCount = stock?.LowStockCount ?? 0,
            PendingApprovalCount = pendingPurchaseOrders + pendingPurchaseReturns
        };
    }

    public async Task<DashboardAnalyticsDto> GetAnalyticsAsync(
        string companyId,
        DateTime fromDate,
        DateTime toDate,
        string? customerId,
        CancellationToken cancellationToken)
    {
        customerId = string.IsNullOrWhiteSpace(customerId) ? null : customerId.Trim();
        var from = fromDate.Date;
        var endExclusive = toDate.Date.AddDays(1);
        var invoiceQuery = db.TblInvoicesHeaders.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsInactive
                && (customerId == null || row.CustomerId == customerId)
                && row.InvoiceDate >= from && row.InvoiceDate < endExclusive);
        var purchaseQuery = db.TblPurchaseInvoices.AsNoTracking()
            .Where(row => row.CompanyId == companyId
                && !ExcludedPurchaseStatuses.Contains(row.Status.ToLower())
                && row.InvoiceDate >= from && row.InvoiceDate < endExclusive);
        var activeProducts = db.TblProducts.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.IsActive != false);

        var salesYears = await invoiceQuery
            .GroupBy(row => row.InvoiceDate.Month >= 4 ? row.InvoiceDate.Year : row.InvoiceDate.Year - 1)
            .Select(group => new { Year = group.Key, Total = group.Sum(row => row.TotalAmount ?? 0m) })
            .ToListAsync(cancellationToken);
        var purchaseYears = await purchaseQuery
            .GroupBy(row => row.InvoiceDate.Month >= 4 ? row.InvoiceDate.Year : row.InvoiceDate.Year - 1)
            .Select(group => new { Year = group.Key, Total = group.Sum(row => row.GrandTotal) })
            .ToListAsync(cancellationToken);
        var salesByYear = salesYears.ToDictionary(row => row.Year, row => row.Total);
        var purchasesByYear = purchaseYears.ToDictionary(row => row.Year, row => row.Total);
        var assessmentTrends = salesByYear.Keys.Union(purchasesByYear.Keys)
            .OrderBy(year => year)
            .Select(year => new DashboardAssessmentTrendDto
            {
                AssessmentYear = year,
                Sales = salesByYear.GetValueOrDefault(year),
                Purchases = purchasesByYear.GetValueOrDefault(year)
            })
            .ToList();

        var salesMonths = await invoiceQuery
            .GroupBy(row => new { row.InvoiceDate.Year, row.InvoiceDate.Month })
            .Select(group => new
            {
                group.Key.Year,
                group.Key.Month,
                Total = group.Sum(row => row.TotalAmount ?? 0m)
            })
            .ToListAsync(cancellationToken);
        var purchaseMonths = await purchaseQuery
            .GroupBy(row => new { row.InvoiceDate.Year, row.InvoiceDate.Month })
            .Select(group => new
            {
                group.Key.Year,
                group.Key.Month,
                Total = group.Sum(row => row.GrandTotal)
            })
            .ToListAsync(cancellationToken);
        var salesByMonth = salesMonths.ToDictionary(row => (row.Year, row.Month), row => row.Total);
        var purchasesByMonth = purchaseMonths.ToDictionary(row => (row.Year, row.Month), row => row.Total);
        var monthlyTrends = salesByMonth.Keys.Union(purchasesByMonth.Keys)
            .OrderBy(period => period.Year).ThenBy(period => period.Month)
            .Select(period => new DashboardMonthlyTrendDto
            {
                Year = period.Year,
                Month = period.Month,
                Sales = salesByMonth.GetValueOrDefault(period),
                Purchases = purchasesByMonth.GetValueOrDefault(period)
            })
            .ToList();

        IReadOnlyList<DashboardCategoryDto> categories;
        if (customerId == null)
        {
            categories = await (
                from product in activeProducts
                join category in db.TblCategories.AsNoTracking()
                    on product.CategoryCode equals category.UniqueKeyID into categoryJoin
                from category in categoryJoin.DefaultIfEmpty()
                group new { product, category } by new
                {
                    Code = product.CategoryCode ?? string.Empty,
                    Name = category == null ? null : category.Name
                } into grouped
                orderby grouped.Sum(row => row.product.StockQty ?? 0m) descending
                select new DashboardCategoryDto
                {
                    CategoryCode = grouped.Key.Code,
                    CategoryName = grouped.Key.Name ?? (grouped.Key.Code == "" ? "Uncategorized" : grouped.Key.Code),
                    ProductCount = grouped.Count(),
                    StockQuantity = grouped.Sum(row => row.product.StockQty ?? 0m)
                })
                .Take(8)
                .ToListAsync(cancellationToken);
        }
        else
        {
            var customerSalesLines =
                from invoice in invoiceQuery
                join line in db.TblSalesProductinfo_S.AsNoTracking()
                    on new { invoice.InvoiceYear, invoice.InvoiceNumber }
                    equals new { line.InvoiceYear, line.InvoiceNumber }
                join product in activeProducts on line.ProductId equals product.UniqueKeyID
                join category in db.TblCategories.AsNoTracking()
                    on product.CategoryCode equals category.UniqueKeyID into categoryJoin
                from category in categoryJoin.DefaultIfEmpty()
                where !line.IsInactive
                select new { line, product, category };

            categories = await customerSalesLines
                .GroupBy(row => new
                {
                    Code = row.product.CategoryCode ?? string.Empty,
                    Name = row.category == null ? null : row.category.Name
                })
                .Select(grouped => new DashboardCategoryDto
                {
                    CategoryCode = grouped.Key.Code,
                    CategoryName = grouped.Key.Name ?? (grouped.Key.Code == "" ? "Uncategorized" : grouped.Key.Code),
                    ProductCount = grouped.Select(row => row.line.ProductId).Distinct().Count(),
                    StockQuantity = grouped.Sum(row => row.line.Quantity ?? 0m)
                })
                .OrderByDescending(row => row.StockQuantity)
                .Take(8)
                .ToListAsync(cancellationToken);
        }

        var topProducts = await (
            from invoice in invoiceQuery
            join line in db.TblSalesProductinfo_S.AsNoTracking()
                on new { invoice.InvoiceYear, invoice.InvoiceNumber }
                equals new { line.InvoiceYear, line.InvoiceNumber }
            join product in db.TblProducts.AsNoTracking()
                on new { invoice.CompanyId, ProductId = line.ProductId }
                equals new { product.CompanyId, ProductId = product.UniqueKeyID }
            where !line.IsInactive
            group new { line, product } by new
            {
                ProductId = line.ProductId,
                ProductName = product.ProductName ?? line.ProductId
            } into grouped
            orderby grouped.Sum(row => row.line.Amount
                ?? (row.line.Quantity ?? 0m) * (row.line.RateWithTax ?? 0m)) descending
            select new DashboardTopProductDto
            {
                ProductId = grouped.Key.ProductId,
                ProductName = grouped.Key.ProductName,
                QuantitySold = grouped.Sum(row => row.line.Quantity ?? 0m),
                SalesAmount = grouped.Sum(row => row.line.Amount
                    ?? (row.line.Quantity ?? 0m) * (row.line.RateWithTax ?? 0m))
            })
            .Take(5)
            .ToListAsync(cancellationToken);

        return new DashboardAnalyticsDto
        {
            AssessmentTrends = assessmentTrends,
            MonthlyTrends = monthlyTrends,
            Categories = categories,
            TopProducts = topProducts
        };
    }

    public async Task<IReadOnlyList<DashboardSearchResultDto>> SearchAsync(
        string companyId,
        string search,
        CancellationToken cancellationToken)
    {
        var term = search.Trim();
        if (term.Length < 2) return [];

        var invoices = await (
            from invoice in db.TblInvoicesHeaders.AsNoTracking()
            join customer in db.TblCustomers.AsNoTracking()
                on new { invoice.CompanyId, CustomerId = invoice.CustomerId }
                equals new { customer.CompanyId, CustomerId = customer.UniqueKeyID }
            where invoice.CompanyId == companyId && !invoice.IsInactive
                && (invoice.InvoiceNumber.Contains(term)
                    || (invoice.DisplayInvNumber != null && invoice.DisplayInvNumber.Contains(term))
                    || customer.Name.Contains(term))
            orderby invoice.InvoiceDate descending
            select new DashboardSearchResultDto
            {
                Type = "Invoice",
                Label = invoice.DisplayInvNumber ?? invoice.InvoiceNumber,
                Detail = customer.Name,
                Route = $"/editinvoice/{invoice.InvoiceNumber}"
            })
            .Take(5)
            .ToListAsync(cancellationToken);

        var customers = await db.TblCustomers.AsNoTracking()
            .Where(row => row.CompanyId == companyId
                && (row.Name.Contains(term)
                    || (row.customer_company != null && row.customer_company.Contains(term))
                    || (row.UniqueKeyID != null && row.UniqueKeyID.Contains(term))))
            .OrderBy(row => row.Name)
            .Select(row => new DashboardSearchResultDto
            {
                Type = "Customer",
                Label = row.Name,
                Detail = row.UniqueKeyID ?? string.Empty,
                Route = $"/customer"
            })
            .Take(5)
            .ToListAsync(cancellationToken);

        var products = await db.TblProducts.AsNoTracking()
            .Where(row => row.CompanyId == companyId
                && ((row.ProductName != null && row.ProductName.Contains(term))
                    || (row.UniqueKeyID != null && row.UniqueKeyID.Contains(term))
                    || (row.HsnSacNumber != null && row.HsnSacNumber.Contains(term))))
            .OrderBy(row => row.ProductName)
            .Select(row => new DashboardSearchResultDto
            {
                Type = "Product",
                Label = row.ProductName ?? row.UniqueKeyID ?? string.Empty,
                Detail = row.UniqueKeyID ?? string.Empty,
                Route = "/product"
            })
            .Take(5)
            .ToListAsync(cancellationToken);

        return invoices.Concat(customers).Concat(products).Take(12).ToList();
    }

    public async Task<IReadOnlyList<DashboardAlertDto>> GetAlertsAsync(
        string companyId,
        CancellationToken cancellationToken)
    {
        var activeProducts = db.TblProducts.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.IsActive != false);
        var overdue = await (
            from outstanding in db.TblCustomerOutstandings.AsNoTracking()
            join customer in db.TblCustomers.AsNoTracking()
                on new { outstanding.CompanyId, outstanding.CustomerId }
                equals new { customer.CompanyId, CustomerId = customer.UniqueKeyID }
            where outstanding.CompanyId == companyId
                && outstanding.Overdue_31_60 + outstanding.Overdue_61_90
                    + outstanding.Overdue_90Plus > 0m
            orderby outstanding.Overdue_31_60 + outstanding.Overdue_61_90
                + outstanding.Overdue_90Plus descending
            select new DashboardAlertDto
            {
                Type = "overdue",
                Title = "Overdue customer balance",
                Detail = customer.Name,
                Amount = outstanding.Overdue_31_60 + outstanding.Overdue_61_90
                    + outstanding.Overdue_90Plus,
                Date = outstanding.LastTransactionDate,
                Route = "/ledger-outstanding-ar"
            })
            .Take(5)
            .ToListAsync(cancellationToken);

        var lowStock = await activeProducts
            .Where(product =>
                ((product.ReorderLevel ?? 0m) > 0m || (product.MinStockQty ?? 0m) > 0m)
                && (product.StockQty ?? 0m) <= ((product.ReorderLevel ?? 0m) > 0m
                    ? product.ReorderLevel!.Value
                    : product.MinStockQty ?? 0m))
            .OrderBy(product => product.StockQty)
            .Select(product => new DashboardAlertDto
            {
                Type = "low-stock",
                Title = "Low stock",
                Detail = product.ProductName ?? product.UniqueKeyID,
                Amount = product.StockQty ?? 0m,
                Route = "/purchase/reports"
            })
            .Take(5)
            .ToListAsync(cancellationToken);

        var pendingReturns = await db.TblPurchaseReturns.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.Status.ToLower() == "pending")
            .OrderByDescending(row => row.ReturnDate)
            .Select(row => new DashboardAlertDto
            {
                Type = "approval",
                Title = "Purchase return awaiting approval",
                Detail = row.ReturnNo,
                Amount = row.GrandTotal,
                Date = row.ReturnDate,
                Route = "/purchase/returns"
            })
            .Take(5)
            .ToListAsync(cancellationToken);

        var pendingOrders = await db.TblPurchaseOrders.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.Status.ToLower() == "pending")
            .OrderByDescending(row => row.PoDate)
            .Select(row => new DashboardAlertDto
            {
                Type = "approval",
                Title = "Purchase order awaiting approval",
                Detail = row.PoNumber,
                Amount = row.GrandTotal,
                Date = row.PoDate,
                Route = "/purchase/orders"
            })
            .Take(5)
            .ToListAsync(cancellationToken);

        return overdue.Concat(lowStock).Concat(pendingReturns).Concat(pendingOrders)
            .Take(15).ToList();
    }

    public async Task<IReadOnlyList<DashboardTransactionDto>> GetRecentTransactionsAsync(
        string companyId,
        DateTime fromDate,
        DateTime toDate,
        string? customerId,
        CancellationToken cancellationToken)
    {
        customerId = string.IsNullOrWhiteSpace(customerId) ? null : customerId.Trim();
        var fromDateStart = fromDate.Date;
        var endExclusive = toDate.Date.AddDays(1);
        var sales = await (
            from invoice in db.TblInvoicesHeaders.AsNoTracking()
            join customer in db.TblCustomers.AsNoTracking()
                on new { invoice.CompanyId, CustomerId = invoice.CustomerId }
                equals new { customer.CompanyId, CustomerId = customer.UniqueKeyID }
            where invoice.CompanyId == companyId && !invoice.IsInactive
                && (customerId == null || invoice.CustomerId == customerId)
                && invoice.InvoiceDate >= fromDateStart && invoice.InvoiceDate < endExclusive
            orderby invoice.InvoiceDate descending
            select new DashboardTransactionDto
            {
                Date = invoice.InvoiceDate,
                Type = "Sales",
                Reference = invoice.DisplayInvNumber ?? invoice.InvoiceNumber,
                Party = customer.Name,
                Amount = invoice.TotalAmount ?? 0m,
                Status = invoice.IsLocked ? "Locked" : invoice.IsApproved ? "Approved" : "Open",
                Route = $"/editinvoice/{invoice.InvoiceNumber}"
            })
            .Take(10)
            .ToListAsync(cancellationToken);

        IReadOnlyList<DashboardTransactionDto> purchases = customerId == null ? await (
            from invoice in db.TblPurchaseInvoices.AsNoTracking()
            join vendor in db.TblVendors.AsNoTracking()
                on new { invoice.CompanyId, invoice.VendorId }
                equals new { vendor.CompanyId, vendor.VendorId }
            where invoice.CompanyId == companyId
                && invoice.Status.ToLower() != "cancelled"
                && invoice.InvoiceDate >= fromDateStart && invoice.InvoiceDate < endExclusive
            orderby invoice.InvoiceDate descending
            select new DashboardTransactionDto
            {
                Date = invoice.InvoiceDate,
                Type = "Purchase",
                Reference = invoice.PiNumber,
                Party = vendor.VendorName,
                Amount = invoice.GrandTotal,
                Status = invoice.Status,
                Route = "/purchase/invoices"
            })
            .Take(10)
            .ToListAsync(cancellationToken) : [];

        var salesRefunds = await (
            from row in db.TblSalesReturns.AsNoTracking()
            join customer in db.TblCustomers.AsNoTracking()
                on new { row.CompanyId, CustomerId = row.CustomerId }
                equals new { customer.CompanyId, CustomerId = customer.UniqueKeyID }
            where row.CompanyId == companyId
                && (customerId == null || row.CustomerId == customerId)
                && row.ReturnType.ToLower() == "refund"
                && row.Status.ToLower() != "cancelled"
                && (row.RefundDate ?? row.ReturnDate) >= fromDateStart
                && (row.RefundDate ?? row.ReturnDate) < endExclusive
            orderby row.RefundDate ?? row.ReturnDate descending
            select new DashboardTransactionDto
            {
                Date = row.RefundDate ?? row.ReturnDate,
                Type = "Sales refund",
                Reference = row.ReturnNo,
                Party = customer.Name,
                Amount = row.GrandTotal,
                Status = row.Status,
                Route = "/sales-returns"
            })
            .Take(10)
            .ToListAsync(cancellationToken);

        IReadOnlyList<DashboardTransactionDto> purchaseRefunds = customerId == null ? await (
            from row in db.TblPurchaseRefunds.AsNoTracking()
            join vendor in db.TblVendors.AsNoTracking()
                on new { row.CompanyId, row.VendorId }
                equals new { vendor.CompanyId, vendor.VendorId }
            where row.CompanyId == companyId
                && row.RefundDate >= fromDateStart && row.RefundDate < endExclusive
            orderby row.RefundDate descending
            select new DashboardTransactionDto
            {
                Date = row.RefundDate,
                Type = "Purchase refund",
                Reference = row.RefundNo,
                Party = vendor.VendorName,
                Amount = row.RefundAmount,
                Status = row.RefundType,
                Route = "/purchase/payments"
            })
            .Take(10)
            .ToListAsync(cancellationToken) : [];

        var ledgerPayments = await db.TblCustomerLedgers.AsNoTracking()
            .Where(row => row.CompanyId == companyId
                && row.IsActive != false
                && (customerId == null || row.CustomerId == customerId)
                && row.ReferenceType != null
                && row.ReferenceType.ToLower() == "payment"
                && row.ReferenceDate >= fromDateStart && row.ReferenceDate < endExclusive)
            .OrderByDescending(row => row.ReferenceDate)
            .Select(row => new DashboardTransactionDto
            {
                Date = row.ReferenceDate,
                Type = "Ledger payment",
                Reference = row.ReferenceNumber ?? string.Empty,
                Party = row.CustomerId ?? string.Empty,
                Amount = row.CreditAmount,
                Status = "Recorded",
                Route = "/ledger-dashboard"
            })
            .Take(10)
            .ToListAsync(cancellationToken);

        return sales.Concat(purchases).Concat(salesRefunds).Concat(purchaseRefunds)
            .Concat(ledgerPayments)
            .OrderByDescending(row => row.Date)
            .ToList();
    }
}
