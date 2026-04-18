using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using store_app_apis.Models;
using System;
using System.IO;
using System.Threading.Tasks;
using PdfSharp.Pdf;
using PdfSharp.Drawing;
using store_app_apis.Repos.Models;
using store_app_apis.Service;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using store_app_apis.Container;
using QuestPDF.Helpers;
using store_app_apis.Repos.Models.InvoiceListWithItems;
using store_app_apis.Modal;
using store_app_apis.Helper;
using System.Diagnostics;
using System.Security.Claims;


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

        public InvoiceController(
            InvoiceService invoiceService,
            IInvoiceContainer container, 
            Repos.StoreAppContext context, 
            IWebHostEnvironment webHostEnvironment, 
            ICustomerLedgerService ledgerService,
            ILogger<InvoiceController> logger)
        {
            this._container = container;
            this.environment = webHostEnvironment;
            this.context = context;
            this._invoiceService = invoiceService;
            this._ledgerService = ledgerService;
            this._logger = logger;
        }
        
        [HttpGet("InvoiceHeaderController")]
        public async Task<Invoice_Header_DTO> InvoiceHeaderController(string invoiceno)
        {
            var stopwatch = Stopwatch.StartNew();
            LogHelper.LogApiRequest(_logger, "InvoiceHeaderController", "GET", new { invoiceno });
            
            try
            {
                var companyId = User.FindFirst("CompanyId")?.Value;
                var role = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
                bool isSuper = string.Equals(role, "super_admin", StringComparison.OrdinalIgnoreCase);
                var result = await this._container.GetInvoiceHeaderDetailsByNumber(invoiceno, companyId, isSuper);
                stopwatch.Stop();
                
                LogHelper.LogApiResponse(_logger, "InvoiceHeaderController", "GET", 200, 
                    new { hasData = result != null }, stopwatch.ElapsedMilliseconds);
                
                return result;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogHelper.LogError(_logger, ex, "Failed to retrieve invoice header", "GET_INVOICE_HEADER", 
                    new { invoiceno, durationMs = stopwatch.ElapsedMilliseconds });
                throw;
            }
        }

        [HttpGet("InvoiceCompanyCustomerController")]
        public async Task<ActionResult<List<InvoiceFlatDto>>> InvoiceCompanyCustomerController()
        {
            var stopwatch = Stopwatch.StartNew();
            LogHelper.LogApiRequest(_logger, "InvoiceCompanyCustomerController", "GET", null);
            
            try
            {
                var companyId = User.FindFirst("CompanyId")?.Value;
                var role = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
                bool isSuper = string.Equals(role, "super_admin", StringComparison.OrdinalIgnoreCase);
                var result = await _container.GetAllInvoicesWithCompanyCustomer(companyId, isSuper);
                stopwatch.Stop();
                
                LogHelper.LogApiResponse(_logger, "InvoiceCompanyCustomerController", "GET", 200, 
                    new { count = result?.Count ?? 0 }, stopwatch.ElapsedMilliseconds);
                
                return Ok(result);
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogHelper.LogError(_logger, ex, "Failed to retrieve invoices with company/customer", 
                    "GET_ALL_INVOICES", new { durationMs = stopwatch.ElapsedMilliseconds });
                throw;
            }
        }


        [HttpGet("InvoiceSalesItemController")]
        public async Task<List<SalesProductDTO>> InvoiceSalesItemController(string invoiceno)
        {
            var stopwatch = Stopwatch.StartNew();
            LogHelper.LogApiRequest(_logger, "InvoiceSalesItemController", "GET", new { invoiceno });
            
            try
            {
                var companyId = User.FindFirst("CompanyId")?.Value;
                var role = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
                bool isSuper = string.Equals(role, "super_admin", StringComparison.OrdinalIgnoreCase);
                var result = await this._container.GetSalesItemListByInvoiceNumber(invoiceno, companyId, isSuper);
                stopwatch.Stop();
                
                LogHelper.LogApiResponse(_logger, "InvoiceSalesItemController", "GET", 200, 
                    new { itemCount = result?.Count ?? 0 }, stopwatch.ElapsedMilliseconds);
                
                return result;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogHelper.LogError(_logger, ex, "Failed to retrieve invoice items", "GET_INVOICE_ITEMS", 
                    new { invoiceno, durationMs = stopwatch.ElapsedMilliseconds });
                throw;
            }
        }

        [HttpPost("Save")]
        public async Task<ResponseType> Save([FromBody] InvoiceCreateDTO invoiceEntity)
        {
            var stopwatch = Stopwatch.StartNew();
            LogHelper.LogApiRequest(_logger, "Save", "POST", new 
            { 
                invoiceYear = invoiceEntity?.InvoiceYear, 
                displayInvNumber = invoiceEntity?.DisplayInvNumber,
                productCount = invoiceEntity?.Products?.Count ?? 0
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
                    LogHelper.LogValidationError(_logger, "Products", "At least one product is required", 
                        new { productCount = invoiceEntity.Products?.Count ?? 0 });
                    return new ResponseType { Result = "fail", Message = "At least one product required" };
                }

                var companyId = User.FindFirst("CompanyId")?.Value ?? "UNKNOWN";
                var userId = User.FindFirst(ClaimTypes.Name)?.Value ?? "system";
                var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "0.0.0.0";
                var role = User.FindFirst(ClaimTypes.Role)?.Value;
                bool isSuper = string.Equals(role, "super_admin", StringComparison.OrdinalIgnoreCase);

                // Block super_admin from creating invoices
                if (isSuper)
                {
                    LogHelper.LogValidationError(_logger, "Authorization", "super_admin role is not allowed to create invoices");
                    return new ResponseType { Result = "fail", Message = "super_admin role cannot create invoices" };
                }
                
                // Determine if this is a CREATE or UPDATE request (client provides InvoiceNumber for edits)
                var isCreate = string.IsNullOrWhiteSpace(invoiceEntity.InvoiceNumber);

                // 1. Create or update invoice in system
                result = await this._container.Save(invoiceEntity, companyId, isSuper);

                // 2. If save succeeded, handle ledger differently for create vs update
                if (result != null && result.Result == "pass" && !string.IsNullOrWhiteSpace(result.KyValue))
                {
                    var invoiceNumber = result.KyValue;
                    try
                    {
                        // Common values
                        decimal invoiceAmount = invoiceEntity.GrandTotalAmount ?? invoiceEntity.TotalAmount ?? 0;
                        var invoiceDate = invoiceEntity.InvoiceDate != default ? invoiceEntity.InvoiceDate : DateTime.UtcNow;
                        var dueDate = invoiceDate.AddDays(30);

                        // Ensure minimal customer exists
                        var existingCustomer = await this.context.TblCustomers
                            .FirstOrDefaultAsync(c => c.UniqueKeyID == invoiceEntity.CustomerId && c.CompanyId == companyId);
                        if (existingCustomer == null)
                        {
                            var newCustomer = new Repos.Models.TblCustomer
                            {
                                UniqueKeyID = invoiceEntity.CustomerId,
                                CompanyId = companyId,
                                Name = invoiceEntity.CustomerId,
                                IsActive = true,
                                CreateDate = DateTime.UtcNow
                            };
                            try { await this.context.TblCustomers.AddAsync(newCustomer); await this.context.SaveChangesAsync(); }
                            catch (Exception exCust) { _logger?.LogError($"[INVOICE_CREATION] Failed to create placeholder customer {invoiceEntity.CustomerId}: {exCust.Message}"); }
                        }

                        if (isCreate)
                        {
                            // CREATE: add new ledger entry and persist ledger_id on invoice header
                            _logger?.LogInformation($"[INVOICE_CREATION] Invoice {invoiceNumber} created. Auto-creating ledger entry...");
                            var ledgerResponse = await _ledgerService.CreateInvoiceLedgerEntry(
                                companyId,
                                invoiceEntity.CustomerId,
                                invoiceNumber,
                                invoiceDate,
                                dueDate,
                                invoiceAmount,
                                userId,
                                ipAddress);

                            if (ledgerResponse?.Result == "pass")
                            {
                                _logger?.LogInformation($"[INVOICE_CREATION] Ledger entry created successfully for invoice {invoiceNumber}: ₹{invoiceAmount}");
                                // Save ledger id back to invoice header
                                if (ledgerResponse.Data != null)
                                {
                                    if (long.TryParse(ledgerResponse.Data.ToString(), out long newLedgerId))
                                    {
                                        var inv = await this.context.TblInvoicesHeaders.FirstOrDefaultAsync(i => i.InvoiceNumber == invoiceNumber);
                                        if (inv != null)
                                        {
                                            inv.LedgerId = newLedgerId;
                                            this.context.Entry(inv).Property(e => e.LedgerId).IsModified = true;
                                            await this.context.SaveChangesAsync();
                                        }
                                    }
                                }
                                await _ledgerService.RefreshOutstandingSummary(companyId);
                            }
                            else
                            {
                                _logger?.LogWarning($"[INVOICE_CREATION] Failed to create ledger entry for invoice {invoiceNumber}: {ledgerResponse?.ErrorMessage}");
                            }
                        }
                        else
                        {
                            // UPDATE: try to update existing ledger entry rather than creating a duplicate
                            _logger?.LogInformation($"[INVOICE_UPDATE] Invoice {invoiceNumber} updated. Updating linked ledger entry if present...");

                            var inv = await this.context.TblInvoicesHeaders.FirstOrDefaultAsync(i => i.InvoiceNumber == invoiceNumber);
                            bool updatedLedger = false;

                            if (inv != null && inv.LedgerId.HasValue && inv.LedgerId.Value > 0)
                            {
                                var ledger = await this.context.TblCustomerLedgers.FirstOrDefaultAsync(l => l.LedgerId == inv.LedgerId.Value && l.ReferenceType == "INVOICE" && (l.IsActive ?? true));
                                if (ledger != null)
                                {
                                    try
                                    {
                                        ledger.DebitAmount = invoiceAmount;
                                        ledger.OutstandingAmount = invoiceAmount; // Reset outstanding to invoice amount; allocations will adjust later
                                        ledger.ReferenceDate = invoiceDate;
                                        ledger.OriginalDueDate = dueDate;
                                        ledger.UpdateDate = DateTime.UtcNow;
                                        ledger.UpdateBy = userId;
                                        ledger.UpdateIp = ipAddress;

                                        this.context.Entry(ledger).Property(e => e.DebitAmount).IsModified = true;
                                        this.context.Entry(ledger).Property(e => e.OutstandingAmount).IsModified = true;
                                        this.context.Entry(ledger).Property(e => e.ReferenceDate).IsModified = true;
                                        this.context.Entry(ledger).Property(e => e.OriginalDueDate).IsModified = true;
                                        this.context.Entry(ledger).Property(e => e.UpdateDate).IsModified = true;
                                        this.context.Entry(ledger).Property(e => e.UpdateBy).IsModified = true;
                                        this.context.Entry(ledger).Property(e => e.UpdateIp).IsModified = true;

                                        await this.context.SaveChangesAsync();
                                        updatedLedger = true;
                                        await _ledgerService.RefreshOutstandingSummary(companyId);
                                    }
                                    catch (Exception exUp)
                                    {
                                        _logger?.LogError($"[INVOICE_UPDATE] Error updating ledger {inv.LedgerId}: {exUp.Message}");
                                        // Fall through to recreate ledger below
                                    }
                                }
                            }

                            if (!updatedLedger)
                            {
                                // Try locate by reference number
                                var ledgerByRef = await this.context.TblCustomerLedgers.FirstOrDefaultAsync(l => l.ReferenceNumber == invoiceNumber && l.ReferenceType == "INVOICE" && (l.IsActive ?? true));
                                if (ledgerByRef != null)
                                {
                                    // Attach ledger id to invoice if not set
                                    if (inv != null && (!inv.LedgerId.HasValue || inv.LedgerId == 0))
                                    {
                                        inv.LedgerId = ledgerByRef.LedgerId;
                                        this.context.Entry(inv).Property(e => e.LedgerId).IsModified = true;
                                        await this.context.SaveChangesAsync();
                                    }

                                    try
                                    {
                                        ledgerByRef.DebitAmount = invoiceAmount;
                                        ledgerByRef.OutstandingAmount = invoiceAmount;
                                        ledgerByRef.ReferenceDate = invoiceDate;
                                        ledgerByRef.OriginalDueDate = dueDate;
                                        ledgerByRef.UpdateDate = DateTime.UtcNow;
                                        ledgerByRef.UpdateBy = userId;
                                        ledgerByRef.UpdateIp = ipAddress;

                                        this.context.Entry(ledgerByRef).Property(e => e.DebitAmount).IsModified = true;
                                        this.context.Entry(ledgerByRef).Property(e => e.OutstandingAmount).IsModified = true;
                                        this.context.Entry(ledgerByRef).Property(e => e.ReferenceDate).IsModified = true;
                                        this.context.Entry(ledgerByRef).Property(e => e.OriginalDueDate).IsModified = true;
                                        this.context.Entry(ledgerByRef).Property(e => e.UpdateDate).IsModified = true;
                                        this.context.Entry(ledgerByRef).Property(e => e.UpdateBy).IsModified = true;
                                        this.context.Entry(ledgerByRef).Property(e => e.UpdateIp).IsModified = true;

                                        await this.context.SaveChangesAsync();
                                        updatedLedger = true;
                                        await _ledgerService.RefreshOutstandingSummary(companyId);
                                    }
                                    catch (Exception exUp2)
                                    {
                                        _logger?.LogError($"[INVOICE_UPDATE] Error updating ledger by ref {invoiceNumber}: {exUp2.Message}");
                                    }
                                }
                            }

                            if (!updatedLedger)
                            {
                                // Last resort: create a fresh ledger entry and link it to invoice header
                                var ledgerResponse = await _ledgerService.CreateInvoiceLedgerEntry(
                                    companyId,
                                    invoiceEntity.CustomerId,
                                    invoiceNumber,
                                    invoiceDate,
                                    dueDate,
                                    invoiceAmount,
                                    userId,
                                    ipAddress);

                                if (ledgerResponse?.Result == "pass" && ledgerResponse.Data != null && long.TryParse(ledgerResponse.Data.ToString(), out long newLedgerId2))
                                {
                                    if (inv != null)
                                    {
                                        inv.LedgerId = newLedgerId2;
                                        this.context.Entry(inv).Property(e => e.LedgerId).IsModified = true;
                                        await this.context.SaveChangesAsync();
                                    }
                                    await _ledgerService.RefreshOutstandingSummary(companyId);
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
                {
                    LogHelper.LogApiResponse(_logger, "Save", "POST", 200, 
                        new { result = result.Result, invoiceNumber = result.KyValue }, 
                        stopwatch.ElapsedMilliseconds);
                }
                
                return result ?? new ResponseType { Result = "fail", Message = "Unknown error" };
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogHelper.LogError(_logger, ex, "Failed to save invoice", "SAVE_INVOICE", 
                    new { displayInvNumber = invoiceEntity?.DisplayInvNumber, durationMs = stopwatch.ElapsedMilliseconds });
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

                var companyId = User.FindFirst("CompanyId")?.Value;
                var role = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
                bool isSuper = string.Equals(role, "super_admin", StringComparison.OrdinalIgnoreCase);
                var result = await this._container.Remove(InvoiceNo, companyId, isSuper);
                stopwatch.Stop();
                
                LogHelper.LogApiResponse(_logger, "Remove", "DELETE", 200, 
                    new { result = result.Result, invoiceNumber = InvoiceNo }, 
                    stopwatch.ElapsedMilliseconds);
                
                return result;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogHelper.LogError(_logger, ex, "Failed to remove invoice", "REMOVE_INVOICE", 
                    new { InvoiceNo, durationMs = stopwatch.ElapsedMilliseconds });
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

                LogHelper.LogInfo(_logger, "Starting PDF generation", "PDF_GENERATION", new { InvoiceNo });
                
                var pdfBytes = await _invoiceService.GenerateInvoicePdf(InvoiceNo);
                
                if (pdfBytes == null)
                {
                    stopwatch.Stop();
                    LogHelper.LogWarn(_logger, "Invoice not found for PDF generation", "PDF_GENERATION", 
                        new { InvoiceNo, durationMs = stopwatch.ElapsedMilliseconds });
                    return NotFound();
                }

                stopwatch.Stop();
                LogHelper.LogApiResponse(_logger, $"{InvoiceNo}/pdf", "GET", 200, 
                    new { pdfSize = pdfBytes.Length, fileName = $"Invoice_{InvoiceNo}.pdf" }, 
                    stopwatch.ElapsedMilliseconds);

                return File(pdfBytes, "application/pdf", $"Invoice_{InvoiceNo}.pdf");
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogHelper.LogError(_logger, ex, "Error generating PDF", "PDF_GENERATION", 
                    new { InvoiceNo, durationMs = stopwatch.ElapsedMilliseconds });
                return StatusCode(500, "Internal error while generating PDF");
            }
        }



        [HttpGet("{InvoiceNo}/statement-account-pdf")]
        public async Task<IActionResult> GenerateStatementAccountPdf(string InvoiceNo)
        {
            var stopwatch = Stopwatch.StartNew();
            LogHelper.LogApiRequest(_logger, $"{InvoiceNo}/pdf", "GET", new { InvoiceNo });

            try
            {
                if (string.IsNullOrWhiteSpace(InvoiceNo))
                {
                    LogHelper.LogValidationError(_logger, "InvoiceNo", "Invoice number is required for Statement Account PDF generation", InvoiceNo);
                    return BadRequest("Invoice number required");
                }

                LogHelper.LogInfo(_logger, "Starting Statement Account PDF generation", "STATEMENT_ACCOUNT_PDF_GENERATION", new { InvoiceNo });
                var pdfBytes = await _invoiceService.GenerateStatementAccountPdf(InvoiceNo);

                if (pdfBytes == null)
                {
                    stopwatch.Stop();
                    LogHelper.LogWarn(_logger, "Invoice not found for Statement Account PDF generation", "STATEMENT_ACCOUNT_PDF_GENERATION",
                        new { InvoiceNo, durationMs = stopwatch.ElapsedMilliseconds });
                    return NotFound();
                }

                stopwatch.Stop();
                LogHelper.LogApiResponse(_logger, $"{InvoiceNo}/pdf", "GET", 200,
                    new { pdfSize = pdfBytes.Length, fileName = $"StatementAccount_{InvoiceNo}.pdf" },
                    stopwatch.ElapsedMilliseconds);

                return File(pdfBytes, "application/pdf", $"StatementAccount_{InvoiceNo}.pdf");
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogHelper.LogError(_logger, ex, "Error generating Statement Account PDF", "STATEMENT_ACCOUNT_PDF_GENERATION",
                    new { InvoiceNo, durationMs = stopwatch.ElapsedMilliseconds });
                return StatusCode(500, "Internal error while generating Statement Account PDF");
            }
        }
    }
}
