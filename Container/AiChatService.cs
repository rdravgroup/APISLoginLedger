using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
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
        private readonly IHttpClientFactory _httpFactory;
        private readonly IConfiguration _config;

        public AiChatService(StoreAppContext context, IInvoiceContainer invoiceContainer, ILogger<AiChatService> logger, IHttpClientFactory httpFactory, IConfiguration config)
        {
            _context = context;
            _invoiceContainer = invoiceContainer;
            _logger = logger;
            _httpFactory = httpFactory;
            _config = config;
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
                if (IsOpenAiToolCallingEnabled())
                {
                    var openAiAttempt = await TryGetOpenAiToolResponseAsync(message, userContext, cancellationToken);
                    if (!string.IsNullOrWhiteSpace(openAiAttempt.Response))
                    {
                        return Reply($"Mode: OpenAI + ERP tools\n{openAiAttempt.Response}");
                    }

                    if (!string.IsNullOrWhiteSpace(openAiAttempt.FailureReason))
                    {
                        var localResponseWithReason = await GetLocalErpResponseAsync(message, userContext, cancellationToken);
                        return Reply($"Mode: Local ERP tools\nOpenAI fallback reason: {openAiAttempt.FailureReason}\n{localResponseWithReason}");
                    }
                }

                var localResponse = await GetLocalErpResponseAsync(message, userContext, cancellationToken);
                return Reply($"Mode: Local ERP tools\n{localResponse}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AI chat live ERP action failed");
                return Reply("I could not complete that ERP action due to a server-side error. Please try again or add a little more detail.");
            }
        }

        private async Task<string> GetLocalErpResponseAsync(string message, AiChatUserContext userContext, CancellationToken cancellationToken)
        {
            var lower = message.ToLowerInvariant();

            if (LooksLikeInvoiceCreation(lower))
                return await TryCreateInvoiceAsync(message, userContext, cancellationToken);

            if (LooksLikeBusinessSummary(lower))
                return await GetBusinessSummaryAsync(lower, userContext, cancellationToken);

            if (LooksLikeMonthWiseSales(lower))
                return await GetMonthWiseSalesAsync(userContext, cancellationToken);

            if (LooksLikeInvoiceCount(lower))
                return await GetInvoiceCountAsync(lower, userContext, cancellationToken);

            if (LooksLikeTotalSales(lower))
                return await GetTotalSalesAsync(lower, userContext, cancellationToken);

            if (LooksLikePurchaseSummary(lower))
                return await GetPurchaseSummaryAsync(lower, userContext, cancellationToken);

            if (LooksLikePaymentSummary(lower))
                return await GetPaymentSummaryAsync(lower, userContext, cancellationToken);

            if (LooksLikeProductSummary(lower))
                return await GetProductSummaryAsync(lower, userContext, cancellationToken);

            if (LooksLikeCustomerSummary(lower))
                return await GetCustomerSummaryAsync(userContext, cancellationToken);

            if (lower.Contains("outstanding") || lower.Contains("receivable") || lower.Contains("a/r") || lower.Contains("ar ") || lower.Contains("ageing") || lower.Contains("aging"))
                return await GetOutstandingSummaryAsync(userContext, cancellationToken);

            return "I can answer live ERP questions using your current company data. Try one of these:\nTotal sales as of now\nHow many invoices were created in the past month?\nShow month-wise sales\nShow outstanding ageing\nShow low stock products\nShow purchase summary this month\nShow payments received this month\nCreate a sales invoice for 5 laptops for customer ABC";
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
        private async Task<string> GetBusinessSummaryAsync(string lower, AiChatUserContext userContext, CancellationToken ct)
        {
            var sales = await GetTotalSalesAsync(lower, userContext, ct);
            var invoiceCount = await GetInvoiceCountAsync(lower, userContext, ct);
            var receivables = await GetOutstandingSummaryAsync(userContext, ct);
            var payments = await GetPaymentSummaryAsync(lower, userContext, ct);

            return $"Business summary\nSales: {sales}\nInvoices: {invoiceCount}\nReceivables:\n{receivables}\nPayments:\n{payments}";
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

        private static bool LooksLikeBusinessSummary(string lower) =>
            lower.Contains("business") || lower.Contains("performance") || lower.Contains("sales and receivables") ||
            (lower.Contains("sales") && (lower.Contains("receivable") || lower.Contains("outstanding") || lower.Contains("a/r") || lower.Contains("ar ")));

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
        private string? ResolveOpenAiApiKey()
        {
            var configured = _config["Ai:OpenAI:ApiKey"];
            if (!string.IsNullOrWhiteSpace(configured) && !configured.TrimStart().StartsWith("<"))
            {
                return configured;
            }

            var environmentKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
            return string.IsNullOrWhiteSpace(environmentKey) ? null : environmentKey;
        }
        private bool IsOpenAiToolCallingEnabled()
        {
            var apiKey = ResolveOpenAiApiKey();
            return !string.IsNullOrWhiteSpace(apiKey) && _config.GetValue<bool>("Ai:OpenAI:EnableToolCalling", true);
        }

        private async Task<(string? Response, string? FailureReason)> TryGetOpenAiToolResponseAsync(string message, AiChatUserContext userContext, CancellationToken ct)
        {
            var apiKey = ResolveOpenAiApiKey();
            if (string.IsNullOrWhiteSpace(apiKey)) return (null, "OPENAI_API_KEY was not available to the API process");

            try
            {
                var endpoint = _config["Ai:OpenAI:Endpoint"] ?? "https://api.openai.com/v1/chat/completions";
                var model = _config["Ai:OpenAI:Model"] ?? "gpt-4o-mini";
                var client = _httpFactory.CreateClient();
                using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

                var systemPrompt = _config["Ai:OpenAI:SystemPrompt"] ??
                    "You are CodeXClear ERP assistant. Use the provided ERP tools for live business data and actions. Do not invent ERP figures. For questions involving both sales and receivables or overall business health, call get_business_summary. You may call multiple tools when needed. If creating an invoice, ask for missing customer/product/quantity details instead of guessing.";

                var firstPayload = new
                {
                    model,
                    messages = new object[]
                    {
                        new { role = "system", content = systemPrompt },
                        new { role = "user", content = message }
                    },
                    tools = BuildOpenAiTools(),
                    tool_choice = "auto",
                    temperature = 0.1,
                    max_tokens = 700
                };

                request.Content = new StringContent(JsonSerializer.Serialize(firstPayload), Encoding.UTF8, "application/json");
                using var firstResponse = await client.SendAsync(request, ct);
                var firstBody = await firstResponse.Content.ReadAsStringAsync(ct);
                if (!firstResponse.IsSuccessStatusCode)
                {
                    _logger.LogWarning("OpenAI tool selection failed: {Status} {Body}", firstResponse.StatusCode, firstBody);
                    return (null, $"OpenAI tool selection returned HTTP {(int)firstResponse.StatusCode} {firstResponse.StatusCode}: {ExtractOpenAiErrorSummary(firstBody)}");
                }

                using var firstDoc = JsonDocument.Parse(firstBody);
                var firstMessage = firstDoc.RootElement.GetProperty("choices")[0].GetProperty("message");
                if (!firstMessage.TryGetProperty("tool_calls", out var toolCalls) || toolCalls.ValueKind != JsonValueKind.Array || toolCalls.GetArrayLength() == 0)
                {
                    return (ExtractAssistantContent(firstMessage), null);
                }

                var followUpMessages = new List<object>
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = message }
                };

                var assistantToolCalls = new List<object>();
                var toolResults = new List<object>();

                foreach (var toolCall in toolCalls.EnumerateArray())
                {
                    var id = toolCall.GetProperty("id").GetString() ?? Guid.NewGuid().ToString("N");
                    var function = toolCall.GetProperty("function");
                    var name = function.GetProperty("name").GetString() ?? string.Empty;
                    var arguments = function.TryGetProperty("arguments", out var argsEl) ? argsEl.GetString() ?? "{}" : "{}";

                    assistantToolCalls.Add(new
                    {
                        id,
                        type = "function",
                        function = new { name, arguments }
                    });

                    var result = await ExecuteErpToolAsync(name, arguments, message, userContext, ct);
                    toolResults.Add(new { role = "tool", tool_call_id = id, content = result });
                }

                followUpMessages.Add(new { role = "assistant", content = (string?)null, tool_calls = assistantToolCalls });
                followUpMessages.AddRange(toolResults);

                using var secondRequest = new HttpRequestMessage(HttpMethod.Post, endpoint);
                secondRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
                var secondPayload = new
                {
                    model,
                    messages = followUpMessages,
                    temperature = 0.1,
                    max_tokens = 900
                };
                secondRequest.Content = new StringContent(JsonSerializer.Serialize(secondPayload), Encoding.UTF8, "application/json");

                using var secondResponse = await client.SendAsync(secondRequest, ct);
                var secondBody = await secondResponse.Content.ReadAsStringAsync(ct);
                if (!secondResponse.IsSuccessStatusCode)
                {
                    _logger.LogWarning("OpenAI final response failed: {Status} {Body}", secondResponse.StatusCode, secondBody);
                    return (string.Join("\n", toolResults.Select(r => r.GetType().GetProperty("content")?.GetValue(r)?.ToString()).Where(x => !string.IsNullOrWhiteSpace(x))), $"OpenAI final response returned HTTP {(int)secondResponse.StatusCode} {secondResponse.StatusCode}: {ExtractOpenAiErrorSummary(secondBody)}");
                }

                using var secondDoc = JsonDocument.Parse(secondBody);
                var finalMessage = secondDoc.RootElement.GetProperty("choices")[0].GetProperty("message");
                return (ExtractAssistantContent(finalMessage), null);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "OpenAI tool-calling failed. Falling back to local ERP assistant.");
                return (null, $"{ex.GetType().Name}: {ex.Message}");
            }
        }

        private async Task<string> ExecuteErpToolAsync(string name, string argumentsJson, string originalMessage, AiChatUserContext userContext, CancellationToken ct)
        {
            var dateRange = GetJsonString(argumentsJson, "date_range");
            var queryText = GetJsonString(argumentsJson, "query") ?? originalMessage;
            var toolPrompt = string.Join(" ", new[] { dateRange, queryText, originalMessage }.Where(x => !string.IsNullOrWhiteSpace(x))).Trim();
            var lower = toolPrompt.ToLowerInvariant();

            return name switch
            {
                "get_business_summary" => await GetBusinessSummaryAsync(lower, userContext, ct),
                "get_sales_total" => await GetTotalSalesAsync(lower, userContext, ct),
                "get_invoice_count" => await GetInvoiceCountAsync(lower, userContext, ct),
                "get_month_wise_sales" => await GetMonthWiseSalesAsync(userContext, ct),
                "get_outstanding_ageing" => await GetOutstandingSummaryAsync(userContext, ct),
                "get_purchase_summary" => await GetPurchaseSummaryAsync(lower, userContext, ct),
                "get_payment_summary" => await GetPaymentSummaryAsync(lower, userContext, ct),
                "get_product_stock_summary" => await GetProductSummaryAsync(lower, userContext, ct),
                "get_customer_summary" => await GetCustomerSummaryAsync(userContext, ct),
                "create_sales_invoice" => await TryCreateInvoiceAsync(GetJsonString(argumentsJson, "request") ?? originalMessage, userContext, ct),
                _ => await GetLocalErpResponseAsync(originalMessage, userContext, ct)
            };
        }

        private static object[] BuildOpenAiTools()
        {
            static object Tool(string name, string description, Dictionary<string, object> properties, string[] required) => new
            {
                type = "function",
                function = new
                {
                    name,
                    description,
                    parameters = new
                    {
                        type = "object",
                        properties,
                        required,
                        additionalProperties = false
                    }
                }
            };

            var dateRangeProperty = new Dictionary<string, object>
            {
                ["date_range"] = new { type = "string", description = "Natural date range from the user, for example today, this month, last month, last 30 days, this year, or as of now." }
            };

            return new object[]
            {
                Tool("get_business_summary", "Summarize business performance by combining sales, invoice count, receivables/outstanding, and payment receipts for a date range.", dateRangeProperty, new[] { "date_range" }),
                Tool("get_sales_total", "Get total sales amount for a date range.", dateRangeProperty, new[] { "date_range" }),
                Tool("get_invoice_count", "Count sales invoices for a date range.", dateRangeProperty, new[] { "date_range" }),
                Tool("get_month_wise_sales", "Get month-wise sales for the current year.", new Dictionary<string, object>(), Array.Empty<string>()),
                Tool("get_outstanding_ageing", "Get accounts receivable outstanding and ageing buckets.", new Dictionary<string, object>(), Array.Empty<string>()),
                Tool("get_purchase_summary", "Get purchase invoice total, paid amount, and payable outstanding for a date range.", dateRangeProperty, new[] { "date_range" }),
                Tool("get_payment_summary", "Get customer payment/receipt summary for a date range.", dateRangeProperty, new[] { "date_range" }),
                Tool("get_product_stock_summary", "Get product stock, low stock, or out-of-stock summary.", new Dictionary<string, object> { ["query"] = new { type = "string", description = "The user's product or stock question." } }, new[] { "query" }),
                Tool("get_customer_summary", "Get total, active, and inactive customer counts.", new Dictionary<string, object>(), Array.Empty<string>()),
                Tool("create_sales_invoice", "Create a sales invoice only when the request includes enough customer, product, and quantity detail. The .NET API will validate and ask for clarification if needed.", new Dictionary<string, object> { ["request"] = new { type = "string", description = "The full invoice creation request from the user." } }, new[] { "request" })
            };
        }

        private static string? ExtractAssistantContent(JsonElement message)
        {
            if (message.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.String)
            {
                return content.GetString();
            }
            return null;
        }

        private static string ExtractOpenAiErrorSummary(string responseBody)
        {
            if (string.IsNullOrWhiteSpace(responseBody)) return "No response body returned by OpenAI.";

            try
            {
                using var doc = JsonDocument.Parse(responseBody);
                if (doc.RootElement.TryGetProperty("error", out var error))
                {
                    var message = error.TryGetProperty("message", out var messageEl) && messageEl.ValueKind == JsonValueKind.String
                        ? messageEl.GetString()
                        : null;
                    var type = error.TryGetProperty("type", out var typeEl) && typeEl.ValueKind == JsonValueKind.String
                        ? typeEl.GetString()
                        : null;
                    var code = error.TryGetProperty("code", out var codeEl) && codeEl.ValueKind == JsonValueKind.String
                        ? codeEl.GetString()
                        : null;

                    var parts = new[] { type, code, message }.Where(x => !string.IsNullOrWhiteSpace(x));
                    return TruncateForDiagnostic(string.Join(" | ", parts));
                }
            }
            catch
            {
                // Fall through to a short raw snippet when OpenAI sends non-JSON text.
            }

            return TruncateForDiagnostic(responseBody);
        }

        private static string TruncateForDiagnostic(string value)
        {
            var compact = Regex.Replace(value, @"\s+", " ").Trim();
            return compact.Length <= 260 ? compact : compact[..260] + "...";
        }
        private static string? GetJsonString(string json, string propertyName)
        {
            try
            {
                using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
                return doc.RootElement.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
                    ? value.GetString()
                    : null;
            }
            catch
            {
                return null;
            }
        }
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















