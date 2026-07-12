using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using store_app_apis.Modal;
using store_app_apis.Models;
using store_app_apis.Repos;
using store_app_apis.Repos.Models;
using store_app_apis.Service;

namespace store_app_apis.Container
{
    public class AiChatService : IAiChatService
    {
        private readonly StoreAppContext _context;
        private readonly IInvoiceContainer _invoiceContainer;
        private readonly ILogger<AiChatService> _logger;

        public AiChatService(StoreAppContext context, IInvoiceContainer invoiceContainer, ILogger<AiChatService> logger)
        {
            _context = context;
            _invoiceContainer = invoiceContainer;
            _logger = logger;
        }

        public async Task<AiChatResponse> GetResponseAsync(AiChatRequest request, AiChatUserContext userContext, CancellationToken cancellationToken = default)
        {
            var message = (request.Message ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(message))
            {
                return Reply("Please ask me about sales, invoices, customers, products, outstanding, or invoice creation.");
            }

            try
            {
                var lower = message.ToLowerInvariant();

                if (LooksLikeInvoiceCreation(lower))
                    return Reply(await TryCreateInvoiceAsync(message, userContext, cancellationToken));

                if (LooksLikeMonthWiseSales(lower))
                    return Reply(await GetMonthWiseSalesAsync(userContext, cancellationToken));

                if (LooksLikeInvoiceCount(lower))
                    return Reply(await GetInvoiceCountAsync(lower, userContext, cancellationToken));

                if (LooksLikeTotalSales(lower))
                    return Reply(await GetTotalSalesAsync(lower, userContext, cancellationToken));

                if (LooksLikePurchaseSummary(lower))
                    return Reply(await GetPurchaseSummaryAsync(lower, userContext, cancellationToken));

                if (LooksLikePaymentSummary(lower))
                    return Reply(await GetPaymentSummaryAsync(lower, userContext, cancellationToken));

                if (LooksLikeProductSummary(lower))
                    return Reply(await GetProductSummaryAsync(lower, userContext, cancellationToken));

                if (LooksLikeCustomerSummary(lower))
                    return Reply(await GetCustomerSummaryAsync(userContext, cancellationToken));

                if (lower.Contains("outstanding") || lower.Contains("receivable") || lower.Contains("a/r") || lower.Contains("ar ") || lower.Contains("ageing") || lower.Contains("aging"))
                    return Reply(await GetOutstandingSummaryAsync(userContext, cancellationToken));

                return Reply("I can answer live ERP questions using your current company data. Try one of these:\nTotal sales as of now\nHow many invoices were created in the past month?\nShow month-wise sales\nShow outstanding ageing\nShow low stock products\nShow purchase summary this month\nShow payments received this month\nCreate a sales invoice for 5 laptops for customer ABC");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AI chat live ERP action failed");
                return Reply("I could not complete that ERP action due to a server-side error. Please try again or add a little more detail.");
            }
        }

        private async Task<string> GetInvoiceCountAsync(string lower, AiChatUserContext userContext, CancellationToken ct)
        {
            var (from, to, label) = ResolveDateRange(lower);
            var query = ScopedInvoices(userContext).Where(i => !i.IsInactive && i.InvoiceDate >= from && i.InvoiceDate < to);
            var count = await query.CountAsync(ct);
            var total = await query.SumAsync(i => i.TotalAmount ?? 0, ct);
            return $"{label}, {count} invoice(s) were created. Total sales for those invoices is {Money(total)}.";
        }

        private async Task<string> GetTotalSalesAsync(string lower, AiChatUserContext userContext, CancellationToken ct)
        {
            var (from, to, label) = ResolveDateRange(lower, defaultToAllTime: true);
            var query = ScopedInvoices(userContext).Where(i => !i.IsInactive && i.InvoiceDate >= from && i.InvoiceDate < to);
            var count = await query.CountAsync(ct);
            var total = await query.SumAsync(i => i.TotalAmount ?? 0, ct);
            return $"{label}, total sales is {Money(total)} across {count} invoice(s).";
        }

        private async Task<string> GetMonthWiseSalesAsync(AiChatUserContext userContext, CancellationToken ct)
        {
            var from = new DateTime(DateTime.Today.Year, 1, 1);
            var to = DateTime.Today.AddDays(1);
            var rows = await ScopedInvoices(userContext)
                .Where(i => !i.IsInactive && i.InvoiceDate >= from && i.InvoiceDate < to)
                .GroupBy(i => new { i.InvoiceDate.Year, i.InvoiceDate.Month })
                .Select(g => new { g.Key.Year, g.Key.Month, Count = g.Count(), Total = g.Sum(i => i.TotalAmount ?? 0) })
                .OrderBy(x => x.Year).ThenBy(x => x.Month)
                .ToListAsync(ct);

            if (rows.Count == 0) return "No sales invoices were found for the current year.";

            var lines = rows.Select(r => $"{CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedMonthName(r.Month)} {r.Year}: {Money(r.Total)} ({r.Count} invoice(s))");
            return "Month-wise sales for the current year:\n" + string.Join("\n", lines);
        }

        private async Task<string> GetOutstandingSummaryAsync(AiChatUserContext userContext, CancellationToken ct)
        {
            var query = _context.TblCustomerOutstandings.AsNoTracking().AsQueryable();
            var companyId = userContext.EffectiveCompanyIdForRead;
            if (!string.IsNullOrWhiteSpace(companyId)) query = query.Where(o => o.CompanyId == companyId);

            var customers = await query.CountAsync(ct);
            var outstanding = await query.SumAsync(o => o.OutstandingAmount, ct);
            var invoiced = await query.SumAsync(o => o.TotalInvoiced, ct);
            var paid = await query.SumAsync(o => o.TotalPaid, ct);

            var current = await query.SumAsync(o => o.Current_0_30, ct);
            var days31To60 = await query.SumAsync(o => o.Overdue_31_60, ct);
            var days61To90 = await query.SumAsync(o => o.Overdue_61_90, ct);
            var days90Plus = await query.SumAsync(o => o.Overdue_90Plus, ct);

            return $"Current A/R summary\nTotal invoiced: {Money(invoiced)}\nTotal paid: {Money(paid)}\nOutstanding: {Money(outstanding)} across {customers} customer(s)\nAgeing: 0-30 {Money(current)}, 31-60 {Money(days31To60)}, 61-90 {Money(days61To90)}, 90+ {Money(days90Plus)}";
        }

        private async Task<string> GetPurchaseSummaryAsync(string lower, AiChatUserContext userContext, CancellationToken ct)
        {
            var (from, to, label) = ResolveDateRange(lower, defaultToAllTime: true);
            var query = _context.TblPurchaseInvoices.AsNoTracking().Where(p => p.InvoiceDate >= from && p.InvoiceDate < to);
            var companyId = userContext.EffectiveCompanyIdForRead;
            if (!string.IsNullOrWhiteSpace(companyId)) query = query.Where(p => p.CompanyId == companyId);

            var count = await query.CountAsync(ct);
            var total = await query.SumAsync(p => p.GrandTotal, ct);
            var paid = await query.SumAsync(p => p.PaidAmount, ct);
            var outstanding = await query.SumAsync(p => p.OutstandingAmount, ct);

            return $"{label} purchase summary\nPurchase invoices: {count}\nPurchase total: {Money(total)}\nPaid: {Money(paid)}\nOutstanding payable: {Money(outstanding)}";
        }

        private async Task<string> GetPaymentSummaryAsync(string lower, AiChatUserContext userContext, CancellationToken ct)
        {
            var (from, to, label) = ResolveDateRange(lower);
            var query = _context.TblCustomerPayments.AsNoTracking().Where(p => (p.IsActive ?? true) && p.ReceiptDate >= from && p.ReceiptDate < to);
            var companyId = userContext.EffectiveCompanyIdForRead;
            if (!string.IsNullOrWhiteSpace(companyId)) query = query.Where(p => p.CompanyId == companyId);

            var count = await query.CountAsync(ct);
            var received = await query.SumAsync(p => p.PaymentAmount, ct);
            var allocated = await query.SumAsync(p => p.AllocatedAmount, ct);
            var unallocated = await query.SumAsync(p => p.UnallocatedAmount, ct);

            return $"{label} payment receipt summary\nReceipts: {count}\nReceived: {Money(received)}\nAllocated: {Money(allocated)}\nUnallocated: {Money(unallocated)}";
        }

        private async Task<string> GetProductSummaryAsync(string lower, AiChatUserContext userContext, CancellationToken ct)
        {
            var query = _context.TblProducts.AsNoTracking().Where(p => p.IsActive ?? true);
            var companyId = userContext.EffectiveCompanyIdForRead;
            if (!string.IsNullOrWhiteSpace(companyId)) query = query.Where(p => p.CompanyId == companyId || p.CompanyId == null);

            var active = await query.CountAsync(ct);
            var lowStock = await query.CountAsync(p => p.StockQty.HasValue && p.ReorderLevel.HasValue && p.StockQty <= p.ReorderLevel, ct);
            var outOfStock = await query.CountAsync(p => (p.StockQty ?? 0) <= 0, ct);

            if (lower.Contains("low stock") || lower.Contains("reorder") || lower.Contains("out of stock"))
            {
                var rows = await query
                    .Where(p => p.StockQty.HasValue && p.ReorderLevel.HasValue && p.StockQty <= p.ReorderLevel)
                    .OrderBy(p => p.StockQty)
                    .Take(8)
                    .Select(p => new { p.ProductName, p.UniqueKeyID, p.StockQty, p.ReorderLevel })
                    .ToListAsync(ct);

                if (rows.Count == 0) return $"Product stock summary\nActive products: {active}\nNo low-stock products found.";

                var lines = rows.Select(p => $"{p.ProductName} ({p.UniqueKeyID}): stock {p.StockQty:N2}, reorder {p.ReorderLevel:N2}");
                return $"Low stock products\nActive products: {active}\nLow stock count: {lowStock}\n" + string.Join("\n", lines);
            }

            return $"Product summary\nActive products: {active}\nLow stock products: {lowStock}\nOut of stock products: {outOfStock}";
        }

        private async Task<string> GetCustomerSummaryAsync(AiChatUserContext userContext, CancellationToken ct)
        {
            var query = _context.TblCustomers.AsNoTracking().AsQueryable();
            var companyId = userContext.EffectiveCompanyIdForRead;
            if (!string.IsNullOrWhiteSpace(companyId)) query = query.Where(c => c.CompanyId == companyId);

            var total = await query.CountAsync(ct);
            var active = await query.CountAsync(c => c.IsActive, ct);
            var inactive = total - active;

            return $"Customer summary\nTotal customers: {total}\nActive customers: {active}\nInactive customers: {inactive}";
        }
        private async Task<string> TryCreateInvoiceAsync(string message, AiChatUserContext userContext, CancellationToken ct)
        {
            if (!userContext.CanWrite)
                return "Your role is read-only, so I cannot create invoices. I can still help with reports and analysis.";

            var companyId = userContext.EffectiveCompanyIdForWrite;
            if (string.IsNullOrWhiteSpace(companyId))
                return "Please select a company first. I need a company context before creating an invoice.";

            var quantity = ExtractQuantity(message) ?? 1;
            var productSearch = ExtractProductSearch(message);
            if (string.IsNullOrWhiteSpace(productSearch))
                return "Which product should I add to the invoice? Example: 'Create invoice for 5 laptops for customer ABC'.";

            var productSearchLower = productSearch.ToLowerInvariant();
            var productSearchSingular = productSearchLower.EndsWith("s") ? productSearchLower[..^1] : productSearchLower;
            var products = await _context.TblProducts.AsNoTracking()
                .Where(p => (p.IsActive ?? true)
                    && (p.CompanyId == companyId || p.CompanyId == null)
                    && p.ProductName != null
                    && (p.ProductName.ToLower().Contains(productSearchLower) || p.ProductName.ToLower().Contains(productSearchSingular)))
                .OrderBy(p => p.ProductName)
                .Take(5)
                .ToListAsync(ct);

            if (products.Count == 0)
                return $"I could not find an active product matching '{productSearch}'. Please create/select the product first or use the exact product name.";
            if (products.Count > 1)
                return "I found multiple matching products. Please specify one: " + string.Join(", ", products.Select(p => $"{p.ProductName} ({p.UniqueKeyID})"));

            var customerSearch = ExtractCustomerSearch(message);
            if (string.IsNullOrWhiteSpace(customerSearch))
                return $"I found product {products[0].ProductName}. Which customer should I create this invoice for?";

            var customers = await _context.TblCustomers.AsNoTracking()
                .Where(c => c.IsActive && c.CompanyId == companyId && ((c.Name != null && c.Name.ToLower().Contains(customerSearch.ToLower())) || (c.customer_company != null && c.customer_company.ToLower().Contains(customerSearch.ToLower())) || c.UniqueKeyID == customerSearch))
                .OrderBy(c => c.Name)
                .Take(5)
                .ToListAsync(ct);

            if (customers.Count == 0)
                return $"I could not find an active customer matching '{customerSearch}'. Please create/select the customer first.";
            if (customers.Count > 1)
                return "I found multiple matching customers. Please specify one: " + string.Join(", ", customers.Select(c => $"{c.Name} ({c.UniqueKeyID})"));

            var product = products[0];
            var customer = customers[0];
            var rate = product.RateWithTax ?? product.RateWithoutTax ?? 0;
            if (rate <= 0)
                return $"Product {product.ProductName} does not have a selling rate. Please update the product rate before I create an invoice.";

            var amount = quantity * rate;
            var now = DateTime.UtcNow;
            var invoice = new InvoiceCreateDTO
            {
                InvoiceYear = now.Year.ToString(),
                InvoiceDate = now,
                CompanyId = companyId,
                CustomerId = customer.UniqueKeyID!,
                DeliveryNote = "AI generated",
                Remark = $"Created by AI chat from: {message}",
                TotalAmount = amount,
                GrandTotalAmount = amount,
                CreateBy = userContext.UserId,
                CreateIp = userContext.IpAddress,
                Products = new List<InvoiceItemCreateDTO>
                {
                    new InvoiceItemCreateDTO
                    {
                        InvoiceYear = now.Year.ToString(),
                        ProductId = product.UniqueKeyID,
                        ProductName = product.ProductName,
                        Quantity = quantity,
                        RateWithoutTax = product.RateWithoutTax,
                        RateWithTax = rate,
                        Amount = amount,
                        CreateBy = userContext.UserId,
                        CreateIp = userContext.IpAddress
                    }
                }
            };

            var result = await _invoiceContainer.Save(invoice, companyId, userContext.IsSuperAdmin);
            if (result?.Result?.Equals("pass", StringComparison.OrdinalIgnoreCase) == true)
                return $"Invoice created successfully for {customer.Name}: {quantity} x {product.ProductName} at {Money(rate)} each. Invoice number: {result.KyValue}. Total: {Money(amount)}.";

            return $"I tried to create the invoice, but the save failed: {result?.Message ?? "unknown error"}";
        }

        private IQueryable<TblInvoiceHeader> ScopedInvoices(AiChatUserContext userContext)
        {
            var query = _context.TblInvoicesHeaders.AsNoTracking().AsQueryable();
            var companyId = userContext.EffectiveCompanyIdForRead;
            if (!string.IsNullOrWhiteSpace(companyId)) query = query.Where(i => i.CompanyId == companyId);
            return query;
        }

        private static (DateTime From, DateTime To, string Label) ResolveDateRange(string lower, bool defaultToAllTime = false)
        {
            var today = DateTime.Today;
            if (lower.Contains("past month") || lower.Contains("last 30")) return (today.AddDays(-30), today.AddDays(1), "In the last 30 days");
            if (lower.Contains("last month"))
            {
                var firstThisMonth = new DateTime(today.Year, today.Month, 1);
                var firstLastMonth = firstThisMonth.AddMonths(-1);
                return (firstLastMonth, firstThisMonth, $"In {firstLastMonth:MMMM yyyy}");
            }
            if (lower.Contains("this month")) return (new DateTime(today.Year, today.Month, 1), today.AddDays(1), "This month");
            if (lower.Contains("today")) return (today, today.AddDays(1), "Today");
            if (lower.Contains("this year")) return (new DateTime(today.Year, 1, 1), today.AddDays(1), "This year");
            return defaultToAllTime ? (new DateTime(2000, 1, 1), today.AddDays(1), "As of now") : (today.AddDays(-30), today.AddDays(1), "In the last 30 days");
        }

        private static bool LooksLikeInvoiceCreation(string lower) =>
            (lower.Contains("create") || lower.Contains("generate") || lower.Contains("make")) && lower.Contains("invoice");

        private static bool LooksLikeInvoiceCount(string lower) =>
            lower.Contains("how many") && lower.Contains("invoice");

        private static bool LooksLikeTotalSales(string lower) =>
            lower.Contains("total sale") || lower.Contains("total sales") || lower.Contains("sales as of now");

        private static bool LooksLikeMonthWiseSales(string lower) =>
            lower.Contains("month wise") || lower.Contains("month-wise") || lower.Contains("monthly sale") || lower.Contains("monthly sales");

        private static bool LooksLikePurchaseSummary(string lower) =>
            lower.Contains("purchase") && (lower.Contains("summary") || lower.Contains("total") || lower.Contains("invoice") || lower.Contains("payable"));

        private static bool LooksLikePaymentSummary(string lower) =>
            lower.Contains("payment") || lower.Contains("receipt") || lower.Contains("collection") || lower.Contains("received this");

        private static bool LooksLikeProductSummary(string lower) =>
            lower.Contains("product") || lower.Contains("stock") || lower.Contains("reorder");

        private static bool LooksLikeCustomerSummary(string lower) =>
            lower.Contains("customer") && (lower.Contains("summary") || lower.Contains("how many") || lower.Contains("count") || lower.Contains("active"));
        private static decimal? ExtractQuantity(string message)
        {
            var match = Regex.Match(message, @"\b(\d+(?:\.\d+)?)\b");
            return match.Success && decimal.TryParse(match.Value, out var qty) ? qty : null;
        }

        private static string? ExtractProductSearch(string message)
        {
            var match = Regex.Match(message, @"(?:for|of)\s+\d+(?:\.\d+)?\s+([a-zA-Z0-9\s\-_]+?)(?:\s+(?:for|to)\s+customer|\s+for\s+|$)", RegexOptions.IgnoreCase);
            if (match.Success) return NormalizeSearch(match.Groups[1].Value);

            match = Regex.Match(message, @"\d+(?:\.\d+)?\s+([a-zA-Z0-9\s\-_]+)", RegexOptions.IgnoreCase);
            return match.Success ? NormalizeSearch(match.Groups[1].Value) : null;
        }

        private static string? ExtractCustomerSearch(string message)
        {
            var match = Regex.Match(message, @"(?:for|to)\s+customer\s+([a-zA-Z0-9\s\-_]+)$", RegexOptions.IgnoreCase);
            if (match.Success) return NormalizeSearch(match.Groups[1].Value);

            match = Regex.Match(message, @"\b(?:for|to)\s+([a-zA-Z0-9\s\-_]+)$", RegexOptions.IgnoreCase);
            return match.Success ? NormalizeSearch(match.Groups[1].Value) : null;
        }

        private static string NormalizeSearch(string value)
        {
            return value.Replace("invoice", "", StringComparison.OrdinalIgnoreCase)
                .Replace("sales", "", StringComparison.OrdinalIgnoreCase)
                .Trim(' ', '.', ',', ';', ':');
        }

        private static string Money(decimal value) => $"₹{value:N2}";

        private static AiChatResponse Reply(string message) => new()
        {
            Message = message,
            TimestampUtc = DateTime.UtcNow
        };
    }
}



