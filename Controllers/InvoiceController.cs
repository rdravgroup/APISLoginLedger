using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using store_app_apis.Models;
using System;
using System.Threading.Tasks;
using store_app_apis.Repos.Models;
using store_app_apis.Service;
using store_app_apis.Container;
using store_app_apis.Repos.Models.InvoiceListWithItems;
using store_app_apis.Helper;
using System.Diagnostics;
using System.Security.Claims;
using store_app_apis.Modal;          // NEW: SalesReturnCreateRequest, ApproveInvoiceRequest, etc.

namespace store_app_apis.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class InvoiceController : ControllerBase
    {
        private readonly InvoiceService _invoiceService;
        private readonly ICustomerLedgerService _ledgerService;
        private readonly ILogger<InvoiceController> _logger;
        private readonly IInvoiceContainer _container;
        private readonly IWebHostEnvironment environment;
        private readonly Repos.StoreAppContext context;
        private readonly SubscriptionService _subscriptionService;
        // NEW: Sales Return / Approval / Reports service
        private readonly ISalesReturnService _salesService;

        public InvoiceController(
            SubscriptionService subscriptionService,
            InvoiceService invoiceService,
            IInvoiceContainer container,
            Repos.StoreAppContext context,
            IWebHostEnvironment webHostEnvironment,
            ICustomerLedgerService ledgerService,
            ILogger<InvoiceController> logger,
            ISalesReturnService salesService)          // NEW
        {
            this._container = container;
            this.environment = webHostEnvironment;
            this.context = context;
            this._invoiceService = invoiceService;
            this._ledgerService = ledgerService;
            this._logger = logger;
            _subscriptionService = subscriptionService;
            _salesService = salesService;              // NEW
        }

        // ── Shared role helpers ───────────────────────────────────────────────

        /// <summary>
        /// Resolves the caller's role flags from the JWT.
        /// super_duper_admin = reporting/read-all role (no company selection required).
        /// super_admin       = acts on behalf of a selected company.
        /// </summary>
        private (bool isSuper, bool isSuperDuper, string? tokenCompanyId) GetRoleInfo()
        {
            var tokenCompanyId = User.FindFirst("CompanyId")?.Value;
            var role = (User.FindFirst(ClaimTypes.Role)?.Value ?? "").ToLowerInvariant().Replace("-", "_");
            bool isSuperDuper = role == "super_duper_admin" || role == "superduper";
            bool isSuper      = isSuperDuper || role == "super_admin" || role == "superadmin";
            return (isSuper, isSuperDuper, tokenCompanyId);
        }

        /// <summary>
        /// Returns the effective company ID for READ operations.
        /// - super_duper_admin with no companyId → null (returns all data).
        /// - super_admin with companyId           → uses the provided companyId.
        /// - super_admin with no companyId        → null (returns all data, same as super_duper).
        /// - Regular user                         → always uses their token companyId.
        /// </summary>
        private string? EffectiveCompanyIdForRead(string? requestedCompanyId, bool isSuper, string? tokenCompanyId)
        {
            if (isSuper)
                return !string.IsNullOrWhiteSpace(requestedCompanyId) ? requestedCompanyId : null;
            return tokenCompanyId;
        }

        private static string CreatePdfFileName(string prefix, string companyId, string invoiceNumber)
        {
            static string Sanitize(string value)
            {
                foreach (var invalidCharacter in System.IO.Path.GetInvalidFileNameChars())
                    value = value.Replace(invalidCharacter, '_');
                return value;
            }

            var randomNumber = Random.Shared.Next(100000, 1000000);
            var prefixPart = string.IsNullOrWhiteSpace(prefix) ? string.Empty : $"{Sanitize(prefix)}_";
            return $"{prefixPart}{Sanitize(companyId)}_{Sanitize(invoiceNumber)}_{randomNumber}.pdf";
        }

        [HttpGet("GenerateDisplayInvoiceNumber")]
        public async Task<IActionResult> GenerateDisplayInvoiceNumber(string companyId, DateTime? invoiceDate = null)
        {
            var (isSuper, isSuperDuper, tokenCompanyId) = GetRoleInfo();
            if (isSuperDuper)
                return Ok(new { Result = "fail", Message = "Read-only role." });

            var effectiveCompanyId = isSuper ? companyId : tokenCompanyId;
            if (string.IsNullOrWhiteSpace(effectiveCompanyId))
                return BadRequest(new { Result = "fail", Message = "Company is required." });

            var company = await context.TblCompaniesImproved.AsNoTracking()
                .Where(item => item.CompanyId == effectiveCompanyId)
                .Select(item => item.CompanyId)
                .FirstOrDefaultAsync();
            var prefix = (company ?? effectiveCompanyId).Trim().ToUpperInvariant();
            prefix = new string(prefix.Where(char.IsLetterOrDigit).ToArray());
            prefix = prefix.Length > 7 ? prefix[..7] : prefix;
            if (string.IsNullOrWhiteSpace(prefix)) prefix = "COMP";

            var datePart = (invoiceDate ?? DateTime.UtcNow).ToString("yyMMdd", System.Globalization.CultureInfo.InvariantCulture);
            var random = new Random();
            string candidate;
            do
            {
                candidate = $"{prefix}{datePart}{random.Next(1_000_000, 10_000_000):D7}";
            }
            while (await context.TblInvoicesHeaders.AsNoTracking()
                .AnyAsync(item => item.CompanyId == effectiveCompanyId && item.DisplayInvNumber == candidate && !item.IsInactive));

            return Ok(new { Result = "pass", displayInvNumber = candidate });
        }

        // ─────────────────────────────────────────────────────────────────────

        [HttpGet("InvoiceHeaderController")]
        public async Task<Invoice_Header_DTO> InvoiceHeaderController(string invoiceno, string companyId = null)
        {
            var stopwatch = Stopwatch.StartNew();
            LogHelper.LogApiRequest(_logger, "InvoiceHeaderController", "GET", new { invoiceno });
            try
            {
                var (isSuper, _, tokenCompanyId) = GetRoleInfo();
                var effectiveCompanyId = EffectiveCompanyIdForRead(companyId, isSuper, tokenCompanyId);
                var isSuperForAll = isSuper && string.IsNullOrWhiteSpace(companyId);

                var result = await this._container.GetInvoiceHeaderDetailsByNumber(invoiceno, effectiveCompanyId, isSuperForAll);
                stopwatch.Stop();
                LogHelper.LogApiResponse(_logger, "InvoiceHeaderController", "GET", 200, new { hasData = result != null }, stopwatch.ElapsedMilliseconds);
                return result;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogHelper.LogError(_logger, ex, "Failed to retrieve invoice header", "GET_INVOICE_HEADER", new { invoiceno, durationMs = stopwatch.ElapsedMilliseconds });
                throw;
            }
        }

        [HttpGet("InvoiceCompanyCustomerController")]
        public async Task<ActionResult<List<InvoiceFlatDto>>> InvoiceCompanyCustomerController(
            string companyId = null, DateTime? fromDate = null, DateTime? toDate = null)
        {
            var stopwatch = Stopwatch.StartNew();
            LogHelper.LogApiRequest(_logger, "InvoiceCompanyCustomerController", "GET", null);
            try
            {
                if (fromDate.HasValue && toDate.HasValue && fromDate.Value.Date > toDate.Value.Date)
                    return BadRequest(new { message = "From date cannot be later than To date." });

                var (isSuper, isSuperDuper, tokenCompanyId) = GetRoleInfo();
                var effectiveCompanyId = EffectiveCompanyIdForRead(companyId, isSuper, tokenCompanyId);
                // isSuperForAll = true means "return ALL companies" — true when no filter applied
                var isSuperForAll = isSuper && string.IsNullOrWhiteSpace(companyId);

                var result = await _container.GetAllInvoicesWithCompanyCustomer(
                    effectiveCompanyId, isSuperForAll, fromDate, toDate);
                stopwatch.Stop();
                LogHelper.LogApiResponse(_logger, "InvoiceCompanyCustomerController", "GET", 200, new { count = result?.Count ?? 0 }, stopwatch.ElapsedMilliseconds);
                return Ok(result);
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogHelper.LogError(_logger, ex, "Failed to retrieve invoices with company/customer", "GET_ALL_INVOICES", new { durationMs = stopwatch.ElapsedMilliseconds });
                throw;
            }
        }

        [HttpGet("InvoiceSalesItemController")]
        public async Task<IActionResult> InvoiceSalesItemController(string invoiceno, string companyId = null)
        {
            var stopwatch = Stopwatch.StartNew();
            LogHelper.LogApiRequest(_logger, "InvoiceSalesItemController", "GET", new { invoiceno });
            try
            {
                var (isSuper, isSuperDuper, tokenCompanyId) = GetRoleInfo();
                var effectiveCompanyId = EffectiveCompanyIdForRead(companyId, isSuper, tokenCompanyId);
                var isSuperForAll = isSuper && string.IsNullOrWhiteSpace(companyId);

                var result = await this._container.GetSalesItemListByInvoiceNumber(invoiceno, effectiveCompanyId, isSuperForAll);
                stopwatch.Stop();
                LogHelper.LogApiResponse(_logger, "InvoiceSalesItemController", "GET", 200, new { itemCount = (result as System.Collections.ICollection)?.Count ?? 0 }, stopwatch.ElapsedMilliseconds);
                return Ok(result);
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogHelper.LogError(_logger, ex, "Failed to retrieve invoice items", "GET_INVOICE_ITEMS", new { invoiceno, durationMs = stopwatch.ElapsedMilliseconds });
                throw;
            }
        }

        [HttpPost("Save")]
        public async Task<ResponseType> Save([FromBody] InvoiceCreateDTO invoiceEntity, string companyId = null)
        {
            var stopwatch = Stopwatch.StartNew();
            LogHelper.LogApiRequest(_logger, "Save", "POST", new
            {
                invoiceYear      = invoiceEntity?.InvoiceYear,
                displayInvNumber = invoiceEntity?.DisplayInvNumber,
                productCount     = invoiceEntity?.Products?.Count ?? 0
            });

            ResponseType? result = null;
            try
            {
                if (invoiceEntity == null)
                {
                    LogHelper.LogValidationError(_logger, "invoiceEntity", "Invoice data is null");
                    return new ResponseType { Result = "fail", Message = "Invalid data" };
                }
                if (string.IsNullOrWhiteSpace(invoiceEntity.CustomerId))
                {
                    LogHelper.LogValidationError(_logger, "CustomerId", "Customer ID is required", invoiceEntity.CustomerId);
                    return new ResponseType { Result = "fail", Message = "Customer ID required" };
                }
                if (invoiceEntity.Products == null || invoiceEntity.Products.Count == 0)
                {
                    LogHelper.LogValidationError(_logger, "Products", "At least one product is required", new { productCount = invoiceEntity.Products?.Count ?? 0 });
                    return new ResponseType { Result = "fail", Message = "At least one product required" };
                }

                var (isSuper, isSuperDuper, tokenCompanyId) = GetRoleInfo();
                var userId    = User.FindFirst(ClaimTypes.Name)?.Value ?? "system";
                var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "0.0.0.0";

                // super_duper_admin is read-only — they cannot write invoices
                if (isSuperDuper)
                {
                    return new ResponseType { Result = "fail", Message = "super_duper_admin role is read-only. Invoice creation is not permitted." };
                }

                // super_admin must explicitly select a company before writing
                if (isSuper && string.IsNullOrWhiteSpace(companyId))
                {
                    LogHelper.LogValidationError(_logger, "Authorization", "super_admin must select a company before creating invoices");
                    return new ResponseType { Result = "fail", Message = "super_admin must select a company before creating invoices" };
                }

                var effectiveCompanyId = (isSuper && !string.IsNullOrWhiteSpace(companyId)) ? companyId : tokenCompanyId;
                var isCreate = string.IsNullOrWhiteSpace(invoiceEntity.InvoiceNumber);

                result = await this._container.Save(invoiceEntity, effectiveCompanyId, isSuper);

                if (result != null && result.Result == "pass" && !string.IsNullOrWhiteSpace(result.KyValue))
                {
                    var invoiceNumber = result.KyValue;
                    try
                    {
                        decimal invoiceAmount = invoiceEntity.GrandTotalAmount ?? invoiceEntity.TotalAmount ?? 0;
                        var invoiceDate = invoiceEntity.InvoiceDate != default ? invoiceEntity.InvoiceDate : DateTime.UtcNow;
                        var dueDate     = invoiceDate.AddDays(30);

                        // Ensure minimal customer exists
                        var existingCustomer = await this.context.TblCustomers
                            .FirstOrDefaultAsync(c => c.UniqueKeyID == invoiceEntity.CustomerId && c.CompanyId == effectiveCompanyId);
                        if (existingCustomer == null)
                        {
                            var newCustomer = new Repos.Models.TblCustomer
                            {
                                UniqueKeyID = invoiceEntity.CustomerId,
                                CompanyId   = effectiveCompanyId,
                                Name        = invoiceEntity.CustomerId,
                                IsActive    = true,
                                CreateDate  = DateTime.UtcNow
                            };
                            try
                            {
                                await this.context.TblCustomers.AddAsync(newCustomer);
                                await this.context.SaveChangesAsync();
                            }
                            catch (Exception exCust)
                            {
                                _logger?.LogError($"[INVOICE_CREATION] Failed to create placeholder customer {invoiceEntity.CustomerId}: {exCust.Message}");
                            }
                        }

                        if (isCreate)
                        {
                            _logger?.LogInformation($"[INVOICE_CREATION] Invoice {invoiceNumber} created. Auto-creating ledger entry...");
                            var ledgerResponse = await _ledgerService.CreateInvoiceLedgerEntry(
                                effectiveCompanyId, invoiceEntity.CustomerId, invoiceNumber,
                                invoiceDate, dueDate, invoiceAmount, userId, ipAddress);

                            if (ledgerResponse?.Result == "pass")
                            {
                                _logger?.LogInformation($"[INVOICE_CREATION] Ledger entry created for invoice {invoiceNumber}: ₹{invoiceAmount}");
                                if (ledgerResponse.Data != null && long.TryParse(ledgerResponse.Data.ToString(), out long newLedgerId))
                                {
                                    var inv = await this.context.TblInvoicesHeaders.FirstOrDefaultAsync(i => i.InvoiceNumber == invoiceNumber);
                                    if (inv != null)
                                    {
                                        inv.LedgerId = newLedgerId;
                                        this.context.Entry(inv).Property(e => e.LedgerId).IsModified = true;
                                        await this.context.SaveChangesAsync();
                                    }
                                }
                                await _ledgerService.RefreshOutstandingSummary(effectiveCompanyId);
                            }
                            else
                            {
                                _logger?.LogWarning($"[INVOICE_CREATION] Failed to create ledger entry for invoice {invoiceNumber}: {ledgerResponse?.ErrorMessage}");
                            }
                        }
                        else
                        {
                            _logger?.LogInformation($"[INVOICE_UPDATE] Invoice {invoiceNumber} updated. Updating linked ledger entry if present...");
                            var inv = await this.context.TblInvoicesHeaders.FirstOrDefaultAsync(i => i.InvoiceNumber == invoiceNumber);
                            bool updatedLedger = false;

                            if (inv?.LedgerId.HasValue == true && inv.LedgerId.Value > 0)
                            {
                                var ledger = await this.context.TblCustomerLedgers.FirstOrDefaultAsync(
                                    l => l.LedgerId == inv.LedgerId.Value && l.ReferenceType == "INVOICE" && (l.IsActive ?? true));
                                if (ledger != null)
                                {
                                    try
                                    {
                                        ledger.DebitAmount       = invoiceAmount;
                                        ledger.OutstandingAmount = invoiceAmount;
                                        ledger.ReferenceDate     = invoiceDate;
                                        ledger.OriginalDueDate   = dueDate;
                                        ledger.UpdateDate        = DateTime.UtcNow;
                                        ledger.UpdateBy          = userId;
                                        ledger.UpdateIp          = ipAddress;
                                        await this.context.SaveChangesAsync();
                                        updatedLedger = true;
                                        await _ledgerService.RefreshOutstandingSummary(effectiveCompanyId);
                                    }
                                    catch (Exception exUp) { _logger?.LogError($"[INVOICE_UPDATE] Error updating ledger {inv.LedgerId}: {exUp.Message}"); }
                                }
                            }

                            if (!updatedLedger)
                            {
                                var ledgerByRef = await this.context.TblCustomerLedgers.FirstOrDefaultAsync(
                                    l => l.ReferenceNumber == invoiceNumber && l.ReferenceType == "INVOICE" && (l.IsActive ?? true));
                                if (ledgerByRef != null)
                                {
                                    if (inv != null && (!inv.LedgerId.HasValue || inv.LedgerId == 0))
                                    {
                                        inv.LedgerId = ledgerByRef.LedgerId;
                                        this.context.Entry(inv).Property(e => e.LedgerId).IsModified = true;
                                        await this.context.SaveChangesAsync();
                                    }
                                    try
                                    {
                                        ledgerByRef.DebitAmount       = invoiceAmount;
                                        ledgerByRef.OutstandingAmount = invoiceAmount;
                                        ledgerByRef.ReferenceDate     = invoiceDate;
                                        ledgerByRef.OriginalDueDate   = dueDate;
                                        ledgerByRef.UpdateDate        = DateTime.UtcNow;
                                        ledgerByRef.UpdateBy          = userId;
                                        ledgerByRef.UpdateIp          = ipAddress;
                                        await this.context.SaveChangesAsync();
                                        updatedLedger = true;
                                        await _ledgerService.RefreshOutstandingSummary(effectiveCompanyId);
                                    }
                                    catch (Exception exUp2) { _logger?.LogError($"[INVOICE_UPDATE] Error updating ledger by ref {invoiceNumber}: {exUp2.Message}"); }
                                }
                            }

                            if (!updatedLedger)
                            {
                                var ledgerResponse = await _ledgerService.CreateInvoiceLedgerEntry(
                                    effectiveCompanyId, invoiceEntity.CustomerId, invoiceNumber,
                                    invoiceDate, dueDate, invoiceAmount, userId, ipAddress);
                                if (ledgerResponse?.Result == "pass" && ledgerResponse.Data != null
                                    && long.TryParse(ledgerResponse.Data.ToString(), out long newLedgerId2))
                                {
                                    if (inv != null)
                                    {
                                        inv.LedgerId = newLedgerId2;
                                        this.context.Entry(inv).Property(e => e.LedgerId).IsModified = true;
                                        await this.context.SaveChangesAsync();
                                    }
                                    await _ledgerService.RefreshOutstandingSummary(effectiveCompanyId);
                                }
                                else
                                {
                                    _logger?.LogWarning($"[INVOICE_UPDATE] Failed to recreate ledger for invoice {invoiceNumber}: {ledgerResponse?.ErrorMessage}");
                                }
                            }
                        }
                    }
                    catch (Exception ledgerEx)
                    {
                        _logger?.LogError($"[INVOICE_CREATION/UPDATE] Error handling ledger for invoice {invoiceNumber}: {ledgerEx.Message}");
                    }
                }

                stopwatch.Stop();
                if (result != null && _logger != null)
                    LogHelper.LogApiResponse(_logger, "Save", "POST", 200, new { result = result.Result, invoiceNumber = result.KyValue }, stopwatch.ElapsedMilliseconds);

                return result ?? new ResponseType { Result = "fail", Message = "Unknown error" };
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogHelper.LogError(_logger, ex, "Failed to save invoice", "SAVE_INVOICE", new { displayInvNumber = invoiceEntity?.DisplayInvNumber, durationMs = stopwatch.ElapsedMilliseconds });
                throw;
            }
        }

        [Authorize(Roles = "admin,super_admin")]
        [HttpDelete("Remove")]
        public async Task<ResponseType> Remove(string InvoiceNo)
        {
            var stopwatch = Stopwatch.StartNew();
            LogHelper.LogApiRequest(_logger, "Remove", "DELETE", new { InvoiceNo });
            try
            {
                if (string.IsNullOrWhiteSpace(InvoiceNo))
                {
                    LogHelper.LogValidationError(_logger, "InvoiceNo", "Invoice number is required", InvoiceNo);
                    return new ResponseType { Result = "fail", Message = "Invoice number required" };
                }

                var (isSuper, isSuperDuper, tokenCompanyId) = GetRoleInfo();
                var result = await this._container.Remove(InvoiceNo, tokenCompanyId, isSuper);
                stopwatch.Stop();
                LogHelper.LogApiResponse(_logger, "Remove", "DELETE", 200, new { result = result.Result, invoiceNumber = InvoiceNo }, stopwatch.ElapsedMilliseconds);
                return result;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogHelper.LogError(_logger, ex, "Failed to remove invoice", "REMOVE_INVOICE", new { InvoiceNo, durationMs = stopwatch.ElapsedMilliseconds });
                throw;
            }
        }

        [HttpGet("{InvoiceNo}/pdf")]
        public async Task<IActionResult> GeneratePdf(string InvoiceNo)
        {
            var stopwatch = Stopwatch.StartNew();
            LogHelper.LogApiRequest(_logger, $"{InvoiceNo}/pdf", "GET", new { InvoiceNo });
            try
            {
                if (string.IsNullOrWhiteSpace(InvoiceNo))
                {
                    LogHelper.LogValidationError(_logger, "InvoiceNo", "Invoice number is required for PDF generation", InvoiceNo);
                    return BadRequest("Invoice number required");
                }
                var (isSuper, isSuperDuper, tokenCompanyId) = GetRoleInfo();
                var pdfBytes = await _invoiceService.GenerateInvoicePdf(InvoiceNo, tokenCompanyId, isSuper);
                if (pdfBytes == null)
                {
                    stopwatch.Stop();
                    LogHelper.LogWarn(_logger, "Invoice not found for PDF generation", "PDF_GENERATION", new { InvoiceNo, durationMs = stopwatch.ElapsedMilliseconds });
                    return NotFound();
                }
                var invoice = await context.TblInvoicesHeaders
                    .AsNoTracking()
                    .Include(i => i.Company)
                    .FirstOrDefaultAsync(i => i.InvoiceNumber == InvoiceNo);
                var companyId = invoice?.CompanyId ?? tokenCompanyId ?? "unknown-company";
                var fileName = invoice == null
                    ? CreatePdfFileName(string.Empty, companyId, InvoiceNo)
                    : await InvoicePdfFileNameHelper.CreateAsync(context, invoice);

                stopwatch.Stop();
                LogHelper.LogApiResponse(_logger, $"{InvoiceNo}/pdf", "GET", 200, new { pdfSize = pdfBytes.Length, fileName }, stopwatch.ElapsedMilliseconds);
                return File(pdfBytes, "application/pdf", fileName);
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogHelper.LogError(_logger, ex, "Error generating PDF", "PDF_GENERATION", new { InvoiceNo, durationMs = stopwatch.ElapsedMilliseconds });
                return StatusCode(500, "Internal error while generating PDF");
            }
        }

        [HttpGet("{InvoiceNo}/statement-account-pdf")]
        public async Task<IActionResult> GenerateStatementAccountPdf(string InvoiceNo)
        {
            var stopwatch = Stopwatch.StartNew();
            LogHelper.LogApiRequest(_logger, $"{InvoiceNo}/statement-account-pdf", "GET", new { InvoiceNo });
            try
            {
                if (string.IsNullOrWhiteSpace(InvoiceNo))
                {
                    LogHelper.LogValidationError(_logger, "InvoiceNo", "Invoice number is required for Statement Account PDF generation", InvoiceNo);
                    return BadRequest("Invoice number required");
                }
                var (isSuper, isSuperDuper, tokenCompanyId) = GetRoleInfo();
                var pdfBytes = await _invoiceService.GenerateStatementAccountPdf(InvoiceNo, tokenCompanyId, isSuper);
                if (pdfBytes == null)
                {
                    stopwatch.Stop();
                    LogHelper.LogWarn(_logger, "Invoice not found for Statement Account PDF generation", "STATEMENT_ACCOUNT_PDF_GENERATION", new { InvoiceNo, durationMs = stopwatch.ElapsedMilliseconds });
                    return NotFound();
                }
                var invoice = await context.TblInvoicesHeaders
                    .AsNoTracking()
                    .Include(i => i.Company)
                    .FirstOrDefaultAsync(i => i.InvoiceNumber == InvoiceNo);
                var companyId = invoice?.CompanyId ?? tokenCompanyId ?? "unknown-company";
                var fileName = invoice == null
                    ? CreatePdfFileName("stsmnt", companyId, InvoiceNo)
                    : await InvoicePdfFileNameHelper.CreateAsync(context, invoice, "stsmnt");

                stopwatch.Stop();
                LogHelper.LogApiResponse(_logger, $"{InvoiceNo}/statement-account-pdf", "GET", 200, new { pdfSize = pdfBytes.Length, fileName }, stopwatch.ElapsedMilliseconds);
                return File(pdfBytes, "application/pdf", fileName);
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogHelper.LogError(_logger, ex, "Error generating Statement Account PDF", "STATEMENT_ACCOUNT_PDF_GENERATION", new { InvoiceNo, durationMs = stopwatch.ElapsedMilliseconds });
                return StatusCode(500, "Internal error while generating Statement Account PDF");
            }
        }

        // ═══════════════════════════════════════════════════════════════════════
        // NEW: Sales Approval, Locking, Returns, Reports
        // Injected via constructor — add ISalesReturnService _salesService below.
        // ═══════════════════════════════════════════════════════════════════════

        // ── POST /api/Invoice/Approve ─────────────────────────────────────────
        /// <summary>
        /// Approves an invoice. Idempotent — safe to call multiple times.
        /// Allowed roles: super_admin, admin. super_duper_admin is read-only.
        /// </summary>
        [Authorize]
        [HttpPost("Approve")]
        public async Task<IActionResult> Approve([FromBody] ApproveInvoiceRequest req, [FromQuery] string? companyId = null)
        {
            try
            {
                var (isSuper, isSuperDuper, tokenCompanyId) = GetRoleInfo();
                var userId    = User.FindFirst(ClaimTypes.Name)?.Value ?? "system";
                var ip        = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "0.0.0.0";

                if (isSuperDuper)
                    return Ok(new { result = "fail", errorMessage = "super_duper_admin is read-only." });

                var effectiveCompanyId = isSuper
                    ? (req.CompanyId ?? companyId ?? tokenCompanyId)
                    : tokenCompanyId;

                var resp = await _salesService.ApproveInvoiceAsync(req.InvoiceNumber, effectiveCompanyId, userId, ip);
                return Ok(new { result = resp.Result, errorMessage = resp.ErrorMessage, data = resp.Data });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Approve] Unhandled error");
                return StatusCode(500, new { result = "fail", errorMessage = "Internal server error" });
            }
        }

        // ── POST /api/Invoice/Lock ────────────────────────────────────────────
        /// <summary>
        /// Locks an invoice. Once locked, edits and returns are blocked.
        /// Idempotent — safe to call multiple times.
        /// Allowed roles: super_admin, admin.
        /// </summary>
        [Authorize]
        [HttpPost("Lock")]
        public async Task<IActionResult> Lock([FromBody] LockInvoiceRequest req, [FromQuery] string? companyId = null)
        {
            try
            {
                var (isSuper, isSuperDuper, tokenCompanyId) = GetRoleInfo();
                var userId    = User.FindFirst(ClaimTypes.Name)?.Value ?? "system";
                var ip        = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "0.0.0.0";

                if (isSuperDuper)
                    return Ok(new { result = "fail", errorMessage = "super_duper_admin is read-only." });

                var effectiveCompanyId = isSuper
                    ? (req.CompanyId ?? companyId ?? tokenCompanyId)
                    : tokenCompanyId;

                var resp = await _salesService.LockInvoiceAsync(req.InvoiceNumber, effectiveCompanyId, req.Reason, userId, ip);
                return Ok(new { result = resp.Result, errorMessage = resp.ErrorMessage, data = resp.Data });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Lock] Unhandled error");
                return StatusCode(500, new { result = "fail", errorMessage = "Internal server error" });
            }
        }

        // ── POST /api/Invoice/Unlock ──────────────────────────────────────────
        /// <summary>
        /// Unlocks a previously-locked invoice, restoring edit/delete/return access.
        /// Idempotent — safe to call multiple times. Allowed roles: super_admin, admin.
        /// </summary>
        [Authorize]
        [HttpPost("Unlock")]
        public async Task<IActionResult> Unlock([FromBody] ApproveInvoiceRequest req, [FromQuery] string? companyId = null)
        {
            try
            {
                var (isSuper, isSuperDuper, tokenCompanyId) = GetRoleInfo();
                var userId    = User.FindFirst(ClaimTypes.Name)?.Value ?? "system";
                var ip        = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "0.0.0.0";

                if (isSuperDuper)
                    return Ok(new { result = "fail", errorMessage = "super_duper_admin is read-only." });

                // Unlock is intentionally more restrictive than Lock/Approve — only
                // a true super_admin may reverse a lock. isSuper is true for both
                // super_admin and super_duper_admin, but super_duper_admin is
                // already excluded above, so this check leaves only super_admin.
                if (!isSuper)
                    return Ok(new { result = "fail", errorMessage = "Only super_admin can unlock invoices." });

                var effectiveCompanyId = isSuper
                    ? (req.CompanyId ?? companyId ?? tokenCompanyId)
                    : tokenCompanyId;

                var resp = await _salesService.UnlockInvoiceAsync(req.InvoiceNumber, effectiveCompanyId, userId, ip);
                return Ok(new { result = resp.Result, errorMessage = resp.ErrorMessage, data = resp.Data });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Unlock] Unhandled error");
                return StatusCode(500, new { result = "fail", errorMessage = "Internal server error" });
            }
        }

        // ── POST /api/Invoice/Return/Create ───────────────────────────────────
        /// <summary>
        /// Creates a sales return (credit note). Validates quantities against
        /// original invoice and previous returns. Updates stock and ledger.
        /// </summary>
        [Authorize]
        [HttpPost("Return/Create")]
        public async Task<IActionResult> CreateReturn([FromBody] SalesReturnCreateRequest req, [FromQuery] string? companyId = null)
        {
            try
            {
                if (req == null || string.IsNullOrWhiteSpace(req.InvoiceNumber))
                    return BadRequest(new { result = "fail", errorMessage = "Invoice number is required" });

                if (req.Items == null || req.Items.Count == 0)
                    return BadRequest(new { result = "fail", errorMessage = "At least one return item is required" });

                var (isSuper, isSuperDuper, tokenCompanyId) = GetRoleInfo();
                var userId    = User.FindFirst(ClaimTypes.Name)?.Value ?? "system";
                var ip        = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "0.0.0.0";

                if (isSuperDuper)
                    return Ok(new { result = "fail", errorMessage = "super_duper_admin is read-only." });

                var effectiveCompanyId = isSuper
                    ? (req.CompanyId ?? companyId ?? tokenCompanyId)
                    : tokenCompanyId;

                var resp = await _salesService.CreateSalesReturnAsync(req, effectiveCompanyId, userId, ip);
                return Ok(new { result = resp.Result, errorMessage = resp.ErrorMessage, data = resp.Data });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Return/Create] Unhandled error");
                return StatusCode(500, new { result = "fail", errorMessage = "Internal server error" });
            }
        }

        [Authorize]
        [HttpGet("Return/Items/{invoiceNumber}")]
        public async Task<IActionResult> GetReturnableItems(string invoiceNumber, [FromQuery] string? companyId = null)
        {
            try
            {
                var (isSuper, _, tokenCompanyId) = GetRoleInfo();
                var effectiveCompanyId = isSuper ? companyId ?? tokenCompanyId : tokenCompanyId;
                var items = await _salesService.GetReturnableItemsAsync(invoiceNumber, effectiveCompanyId);
                if (items.Count == 0)
                    return NotFound(new { result = "fail", errorMessage = "Invoice not found, locked, or has no returnable items." });

                return Ok(new { result = "pass", data = items });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Return/Items] Failed to load returnable invoice items {InvoiceNumber}", invoiceNumber);
                return StatusCode(500, new { result = "fail", errorMessage = "Failed to load returnable invoice items." });
            }
        }

        // ── GET /api/Invoice/Report ───────────────────────────────────────────
        /// <summary>
        /// Returns sales report data. reportType: "summary" | "detail" | "returns".
        /// All roles can access — super_duper_admin can see all companies.
        /// </summary>
        [Authorize]
        [HttpGet("Report")]
        public async Task<IActionResult> GetReport(
            [FromQuery] string? companyId  = null,
            [FromQuery] string? customerId = null,
            [FromQuery] DateTime? fromDate = null,
            [FromQuery] DateTime? toDate   = null,
            [FromQuery] string reportType  = "summary")
        {
            try
            {
                if (fromDate.HasValue && toDate.HasValue && fromDate.Value.Date > toDate.Value.Date)
                    return BadRequest(new { result = "fail", errorMessage = "From date cannot be later than To date." });

                var (isSuper, isSuperDuper, tokenCompanyId) = GetRoleInfo();

                var query = new SalesReportQuery
                {
                    CompanyId  = isSuper ? companyId : tokenCompanyId,
                    CustomerId = customerId,
                    FromDate   = fromDate,
                    ToDate     = toDate,
                    ReportType = reportType,
                    ExportCsv  = false
                };

                var resp = await _salesService.GetSalesReportAsync(query, isSuper);
                return Ok(new { result = resp.Result, errorMessage = resp.ErrorMessage, data = resp.Data });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Report] Unhandled error");
                return StatusCode(500, new { result = "fail", errorMessage = "Internal server error" });
            }
        }

        // ── GET /api/Invoice/Report/Export ────────────────────────────────────
        /// <summary>
        /// Downloads sales report as CSV. reportType: "summary" | "returns".
        /// Returns Content-Disposition: attachment with UTF-8 BOM for Excel compatibility.
        /// </summary>
        [Authorize]
        [HttpGet("Report/Export")]
        public async Task<IActionResult> ExportReport(
            [FromQuery] string? companyId  = null,
            [FromQuery] string? customerId = null,
            [FromQuery] DateTime? fromDate = null,
            [FromQuery] DateTime? toDate   = null,
            [FromQuery] string reportType  = "summary")
        {
            try
            {
                if (fromDate.HasValue && toDate.HasValue && fromDate.Value.Date > toDate.Value.Date)
                    return BadRequest(new { result = "fail", errorMessage = "From date cannot be later than To date." });

                var (isSuper, isSuperDuper, tokenCompanyId) = GetRoleInfo();

                var query = new SalesReportQuery
                {
                    CompanyId  = isSuper ? companyId : tokenCompanyId,
                    CustomerId = customerId,
                    FromDate   = fromDate,
                    ToDate     = toDate,
                    ReportType = reportType,
                    ExportCsv  = true
                };

                var (data, fileName) = await _salesService.ExportSalesCsvAsync(query, isSuper);
                return File(data, "text/csv; charset=utf-8", fileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Report/Export] Unhandled error");
                return StatusCode(500, "Error exporting report");
            }
        }
    }
}
