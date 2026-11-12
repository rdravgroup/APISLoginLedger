using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using store_app_apis.Helper;
using store_app_apis.Modal;
using store_app_apis.Repos;
using store_app_apis.Service;
using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Text.Json.Serialization;

namespace store_app_apis.Controllers
{
    /// <summary>
    /// Customer Ledger API Controller
    /// Handles: Invoice posting, payment recording, statement queries, ageing reports
    /// Endpoint: /api/ledger
    /// </summary>
    [Route("api/ledger")]
    [Route("api/CustomerLedger")]
    [ApiController]
    [Authorize]
    public class CustomerLedgerController : ControllerBase
    {
        private readonly ICustomerLedgerService _ledgerService;
        private readonly ILogger<CustomerLedgerController> _logger;
        private readonly StoreAppContext _db;
        private readonly IEmailService _emailService;

        public CustomerLedgerController(
            ICustomerLedgerService ledgerService,
            ILogger<CustomerLedgerController> logger,
            StoreAppContext db,
            IEmailService emailService)
        {
            _ledgerService = ledgerService ?? throw new ArgumentNullException(nameof(ledgerService));
            _logger = logger;
            _db = db;
            _emailService = emailService;
        }

        #region Helper Methods

        /// <summary>
        /// Extract company ID and user info from JWT token claims
        /// </summary>
        private (string CompanyId, string UserId, string IpAddress, bool IsSuperAdmin) GetUserContext()
        {
            var companyId = User.FindFirst("CompanyId")?.Value ?? "UNKNOWN";
            var userId = User.FindFirst(ClaimTypes.Name)?.Value ?? "system";
            var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "0.0.0.0";
            // Accept several role claim variants (Admin, SuperAdmin, super_admin)
            var roleClaim = User.FindFirst("Role")?.Value ?? User.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty;
            var normalizedRole = roleClaim?.Replace(" ", string.Empty).ToLowerInvariant();
            var isSuperAdmin = normalizedRole == "superadmin" || normalizedRole == "super_admin" || normalizedRole == "admin";

            return (companyId, userId, ipAddress, isSuperAdmin);
        }

        #endregion

        /// <summary>
        /// Get invoice numbers for a company
        /// GET /api/CustomerLedger/invoices/company?companyId=COMP1
        /// </summary>
        [HttpGet("invoices/company")]
        [EnableRateLimiting("readLimiter")]
        public async Task<ActionResult<APIResponse>> GetCompanyInvoiceNumbers([FromQuery] string? companyId)
        {
            try
            {
                var (ctxCompanyId, _, _, _) = GetUserContext();
                var cid = string.IsNullOrWhiteSpace(companyId) ? ctxCompanyId : companyId;

                var invoices = await _ledgerService.GetCompanyInvoiceNumbers(cid);

                return Ok(new APIResponse { responseCode = 0, Result = "pass", ErrorMessage = null, Data = invoices });
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error fetching invoice numbers: {ex.Message}");
                return BadRequest(new APIResponse { responseCode = -1, Result = "fail", ErrorMessage = ex.Message, Data = null });
            }
        }

        #region LEDGER OPERATIONS

        /// <summary>
        /// Create invoice ledger entry (called when invoice is posted)
        /// POST /api/ledger/invoice
        /// </summary>
        [HttpPost("invoice")]
        [EnableRateLimiting("apiLimiter")]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<APIResponse>> CreateInvoiceLedgerEntry(
            [FromBody] CreateInvoiceLedgerRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request?.CustomerId) || string.IsNullOrWhiteSpace(request?.InvoiceNumber))
                    return BadRequest(new APIResponse { Result = "fail", ErrorMessage = "CustomerId and InvoiceNumber are required" });

                var (companyId, userId, ipAddress, _) = GetUserContext();

                var response = await _ledgerService.CreateInvoiceLedgerEntry(
                    companyId, 
                    request.CustomerId,
                    request.InvoiceNumber,
                    request.InvoiceDate,
                    request.DueDate,
                    request.InvoiceAmount,
                    userId,
                    ipAddress);

                return response.Result == "pass" 
                    ? Ok(response)  // Return 200 OK with complete response
                    : BadRequest(response);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error creating invoice ledger: {ex.Message}");
                return BadRequest(new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        /// <summary>
        /// Record customer payment
        /// POST /api/ledger/payment
        /// </summary>
        [HttpPost("payment")]
        [EnableRateLimiting("apiLimiter")]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<APIResponse>> RecordPayment(
            [FromBody] PaymentEntryRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request?.CustomerId))
                    return BadRequest(new APIResponse { Result = "fail", ErrorMessage = "CustomerId is required" });

                var (companyId, userId, ipAddress, _) = GetUserContext();

                var response = await _ledgerService.CreatePaymentEntry(
                    companyId,
                    request.CustomerId,
                    request,
                    userId,
                    ipAddress);

                return response.Result == "pass" 
                    ? Ok(response)  // Return 200 OK instead of 201 Created with redirect
                    : BadRequest(response);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error recording payment: {ex.Message}");
                return BadRequest(new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        /// <summary>
        /// Record adjustment (credit note, debit note, write-off)
        /// POST /api/ledger/adjustment
        /// </summary>
        [HttpPost("adjustment")]
        [EnableRateLimiting("apiLimiter")]
        public async Task<ActionResult<APIResponse>> CreateAdjustment(
            [FromBody] AdjustmentEntryRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request?.CustomerId))
                    return BadRequest(new APIResponse { Result = "fail", ErrorMessage = "CustomerId is required" });

                var (companyId, userId, ipAddress, _) = GetUserContext();

                var response = await _ledgerService.CreateAdjustmentEntry(
                    companyId,
                    request.CustomerId,
                    request,
                    userId,
                    ipAddress);

                return response.Result == "pass" ? Ok(response) : BadRequest(response);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error creating adjustment: {ex.Message}");
                return BadRequest(new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        #endregion

        #region LEDGER QUERIES

        /// <summary>
        /// Get complete customer ledger detail with running balance
        /// GET /api/ledger/customer/{customerId}
        /// </summary>
        [HttpGet("customer/{customerId}")]
        [EnableRateLimiting("readLimiter")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<CustomerLedgerDetailDTO>> GetCustomerLedgerDetail(string customerId)
        {
            try
            {
                var (companyId, _, _, _) = GetUserContext();
                var result = await _ledgerService.GetCustomerLedgerDetail(companyId, customerId);

                return result == null ? NotFound() : Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error fetching ledger detail: {ex.Message}");
                return BadRequest(ex.Message);
            }
        }

        /// <summary>Send an email reminder for a customer's current open receivables.</summary>
        [HttpPost("outstanding/reminder/{customerId}")]
        [EnableRateLimiting("readLimiter")]
        public async Task<IActionResult> SendOutstandingReminder(string customerId)
        {
            var (companyId, _, _, _) = GetUserContext();
            var customer = await _db.TblCustomers.AsNoTracking()
                .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.UniqueKeyID == customerId);
            if (customer == null) return NotFound(new APIResponse { Result = "fail", ErrorMessage = "Customer not found." });
            if (string.IsNullOrWhiteSpace(customer.Email))
                return BadRequest(new APIResponse { Result = "fail", ErrorMessage = "This customer has no email address on file." });

            try
            {
                var openInvoices = await _db.TblCustomerLedgers.AsNoTracking()
                    .Where(row => row.CompanyId == companyId && row.CustomerId == customerId
                        && row.IsActive == true && row.ReferenceType == "INVOICE" && row.OutstandingAmount > 0m)
                    .OrderBy(row => row.OriginalDueDate)
                    .Select(row => new { row.ReferenceNumber, row.OriginalDueDate, row.OutstandingAmount })
                    .ToListAsync();
                var balance = await _db.TblCustomerOutstandings.AsNoTracking()
                    .Where(row => row.CompanyId == companyId && row.CustomerId == customerId)
                    .Select(row => (decimal?)row.OutstandingAmount)
                    .FirstOrDefaultAsync() ?? openInvoices.Sum(row => row.OutstandingAmount);
                if (balance <= 0m)
                    return BadRequest(new APIResponse { Result = "fail", ErrorMessage = "This customer has no outstanding balance to remind them about." });

                var culture = CultureInfo.GetCultureInfo("en-IN");
                var invoiceRows = string.Join("", openInvoices.Select(invoice =>
                    $"<tr><td>{WebUtility.HtmlEncode(invoice.ReferenceNumber)}</td><td>{invoice.OriginalDueDate:dd/MM/yyyy}</td>" +
                    $"<td style='text-align:right'>₹{invoice.OutstandingAmount.ToString("N2", culture)}</td></tr>"));
                var name = WebUtility.HtmlEncode(customer.Name);
                var body = $"<p>Dear {name},</p><p>Our records show an outstanding balance of <strong>₹{balance.ToString("N2", culture)}</strong>.</p>" +
                    (invoiceRows.Length > 0
                        ? $"<table style='border-collapse:collapse;width:100%' border='1' cellpadding='8'><thead><tr><th>Invoice</th><th>Due date</th><th>Outstanding</th></tr></thead><tbody>{invoiceRows}</tbody></table>"
                        : string.Empty) +
                    "<p>Please arrange payment at your earliest convenience. If you have already paid, please ignore this message and share the payment reference with us.</p>";

                await _emailService.SendEmail(new Mailrequest
                {
                    ToEmail = customer.Email,
                    Subject = "Payment reminder – outstanding balance",
                    Body = body,
                    IsBodyHtml = true
                });
                return Ok(new APIResponse { Result = "pass", ErrorMessage = "Reminder email sent." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send AR reminder for customer {CustomerId} in company {CompanyId}", customerId, companyId);
                return StatusCode(StatusCodes.Status502BadGateway,
                    new APIResponse { Result = "fail", ErrorMessage = "Email could not be sent. Check the email service configuration and try again." });
            }
        }

        /// <summary>
        /// Get paginated customer statement
        /// GET /api/ledger/customer/{customerId}/statement?pageNumber=1&pageSize=20
        /// </summary>
        [HttpGet("customer/{customerId}/statement")]
        [EnableRateLimiting("readLimiter")]
        public async Task<ActionResult<PagedResult<LedgerTransactionDTO>>> GetCustomerStatement(
            string customerId,
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = 20)
        {
            try
            {
                var (companyId, _, _, _) = GetUserContext();
                var result = await _ledgerService.GetCustomerStatementPaged(companyId, customerId, pageNumber, pageSize);

                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error fetching statement: {ex.Message}");
                return BadRequest(ex.Message);
            }
        }

        /// <summary>
        /// Reverse/cancel an invoice while preserving the original ledger history.
        /// This keeps deleted/inactive invoice records in the ledger for audit purposes,
        /// while excluding the invoice from current active receivables.
        /// POST /api/CustomerLedger/invoice/{invoiceNumber}/cancel
        /// </summary>
        [HttpPost("invoice/{invoiceNumber}/cancel")]
        [EnableRateLimiting("apiLimiter")]
        public async Task<ActionResult<APIResponse>> ReverseInvoice(
            string invoiceNumber)
        {
            try
            {
                var (companyId, userId, ipAddress, _) = GetUserContext();
                var response = await _ledgerService.ReverseInvoiceLedger(
                    companyId,
                    invoiceNumber,
                    string.IsNullOrWhiteSpace(userId) ? "SYSTEM" : userId,
                    ipAddress);

                return response.Result == "pass" ? Ok(response) : BadRequest(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error cancelling invoice {invoiceNumber}");
                return BadRequest(new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        #endregion

        #region OUTSTANDING BALANCE

        /// <summary>
        /// Get outstanding balance for single customer with collection risk
        /// GET /api/ledger/outstanding/{customerId}
        /// </summary>
        [HttpGet("outstanding/{customerId}")]
        [EnableRateLimiting("readLimiter")]
        public async Task<ActionResult<OutstandingBalanceDTO>> GetOutstandingBalance(string customerId)
        {
            try
            {
                var (companyId, _, _, _) = GetUserContext();
                var result = await _ledgerService.GetOutstandingBalance(companyId, customerId);

                return result == null ? NotFound() : Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error fetching outstanding: {ex.Message}");
                return BadRequest(ex.Message);
            }
        }

        /// <summary>
        /// Get company-level outstanding report (paginated with flexible filters)
        /// GET /api/CustomerLedger/outstanding/report/company?pageNumber=1&pageSize=10&sortBy=outstanding&minOutstanding=1000&includeFullyPaid=false
        /// 
        /// Filter Parameters:
        /// - sortBy: outstanding | daysOverdue | name | lastPaymentDate | highestOutstanding (default: outstanding)
        /// - minOutstanding: Minimum outstanding amount filter
        /// - maxOutstanding: Maximum outstanding amount filter
        /// - includeFullyPaid: Include customers with 0 outstanding (default: false)
        /// - showOnlyOverdue: Only show customers with overdue amounts (default: false)
        /// - minDaysOverdue: Minimum days overdue threshold (default: 0)
        /// - ageingBucket: Filter by specific bucket (0-30, 31-60, 61-90, 90+)
        /// - minLastPaymentDays: No payment for X days
        /// - neverPaid: Show only customers who never paid (default: false)
        /// - customerName: Search by customer name (partial match)
        /// - customerCompany: Search by company name (partial match)
        /// - pageNumber: Page number (default: 1)
        /// - pageSize: Records per page (default: 100)
        /// </summary>
        [HttpGet("outstanding/report/company")]
        [EnableRateLimiting("readLimiter")]
        public async Task<ActionResult<PagedResult<OutstandingBalanceDTO>>> GetCompanyOutstandingReport(
            [FromQuery] string sortBy = "outstanding",
            [FromQuery] bool showOnlyOverdue = false,
            [FromQuery] int minDaysOverdue = 0,
            [FromQuery] decimal? minOutstanding = null,
            [FromQuery] decimal? maxOutstanding = null,
            [FromQuery] bool includeFullyPaid = false,
            [FromQuery] string? ageingBucket = null,
            [FromQuery] int? minLastPaymentDays = null,
            [FromQuery] bool neverPaid = false,
            [FromQuery] string? customerName = null,
            [FromQuery] string? customerId = null,
            [FromQuery] string? customerCompany = null,
            [FromQuery] DateTime? fromDate = null,
            [FromQuery] DateTime? toDate = null,
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = 100)
        {
            try
            {
                var (companyId, _, _, isSuperAdmin) = GetUserContext();

                var filter = new OutstandingFilterRequest
                {
                    SortBy = sortBy,
                    ShowOnlyOverdue = showOnlyOverdue,
                    MinDaysOverdue = minDaysOverdue,
                    MinOutstanding = minOutstanding,
                    MaxOutstanding = maxOutstanding,
                    IncludeFullyPaid = includeFullyPaid,
                    AgeingBucket = ageingBucket,
                    MinLastPaymentDays = minLastPaymentDays,
                    NeverPaid = neverPaid,
                    CustomerName = customerName,
                    CustomerId = customerId,
                    CustomerCompany = customerCompany,
                    FromDate = fromDate,
                    ToDate = toDate,
                    PageNumber = pageNumber,
                    PageSize = pageSize
                };

                var result = await _ledgerService.GetCompanyOutstandingReport(companyId, isSuperAdmin, filter);
                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error fetching outstanding report: {ex.Message}");
                return BadRequest(ex.Message);
            }
        }

        /// <summary>
        /// Get outstanding summary records updated since the supplied UTC timestamp.
        /// Example: GET /api/CustomerLedger/outstanding/recent?sinceUtc=2026-04-04T00:00:00Z
        /// </summary>
        [HttpGet("outstanding/recent")]
        [EnableRateLimiting("readLimiter")]
        public async Task<ActionResult<List<object>>> GetRecentOutstandings([FromQuery] DateTime? sinceUtc)
        {
            try
            {
                var (companyId, _, _, _) = GetUserContext();
                var since = sinceUtc ?? DateTime.UtcNow.AddHours(-24);

                var result = await _ledgerService.GetRecentOutstandings(companyId, since);
                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error fetching recent outstandings: {ex.Message}");
                return BadRequest(ex.Message);
            }
        }

        #endregion

        #region AGEING REPORTS

        /// <summary>
        /// Get single customer ageing report with health score
        /// GET /api/ledger/ageing/{customerId}
        /// </summary>
        [HttpGet("ageing/{customerId}")]
        [EnableRateLimiting("readLimiter")]
        public async Task<ActionResult<AgeingReportDTO>> GetCustomerAgeingReport(string customerId)
        {
            try
            {
                var (companyId, _, _, _) = GetUserContext();
                var result = await _ledgerService.GetCustomerAgeingReport(companyId, customerId);

                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error fetching ageing report: {ex.Message}");
                return BadRequest(ex.Message);
            }
        }

        /// <summary>
        /// Get company-level ageing report (paginated)
        /// GET /api/ledger/ageing/report/company?pageNumber=1&pageSize=20
        /// </summary>
        [HttpGet("ageing/report/company")]
        [EnableRateLimiting("readLimiter")]
        public async Task<ActionResult<PagedResult<AgeingReportDTO>>> GetCompanyAgeingReport(
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = 20)
        {
            try
            {
                var (companyId, _, _, isSuperAdmin) = GetUserContext();
                var result = await _ledgerService.GetCompanyAgeingReport(companyId, isSuperAdmin, pageNumber, pageSize);

                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error fetching ageing report: {ex.Message}");
                return BadRequest(ex.Message);
            }
        }

        #endregion

        #region PAYMENT ALLOCATION

        /// <summary>
        /// Allocate payment to specific invoices
        /// POST /api/ledger/payment/allocate
        /// </summary>
        [HttpPost("payment/allocate")]
        [EnableRateLimiting("apiLimiter")]
        public async Task<ActionResult<APIResponse>> AllocatePayment(
            [FromBody] PaymentAllocationRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request?.PaymentNumber) || request.Allocations == null || request.Allocations.Count == 0)
                    return BadRequest(new APIResponse { Result = "fail", ErrorMessage = "PaymentNumber and Allocations are required" });

                var (companyId, userId, ipAddress, _) = GetUserContext();
                var response = await _ledgerService.AllocatePaymentToInvoices(companyId, request, userId, ipAddress);

                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error allocating payment: {ex.Message}");
                return BadRequest(new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        /// <summary>
        /// Get payment detail with allocations
        /// GET /api/ledger/payment/{paymentNumber}
        /// </summary>
        [HttpGet("payment/{paymentNumber}")]
        [EnableRateLimiting("readLimiter")]
        public async Task<ActionResult<PaymentDetailDTO>> GetPaymentDetail(string paymentNumber)
        {
            try
            {
                var (companyId, _, _, _) = GetUserContext();
                var result = await _ledgerService.GetPaymentDetail(companyId, paymentNumber);

                return result == null ? NotFound() : Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error fetching payment detail: {ex.Message}");
                return BadRequest(ex.Message);
            }
        }

        /// <summary>
        /// Get comprehensive payment details with company and customer names
        /// Joins tbl_customer_payment, tbl_customer, tbl_company, tbl_payment_allocation, tbl_customer_ledger
        /// GET /api/ledger/customer/{customerId}/payment/{paymentNumber}/details
        /// </summary>
        [HttpGet("customer/{customerId}/payment/{paymentNumber}/details")]
        [EnableRateLimiting("readLimiter")]
        public async Task<ActionResult<PaymentComprehensiveDetailDTO>> GetPaymentComprehensiveDetails(
            string customerId, 
            string paymentNumber)
        {
            try
            {
                var (companyId, _, _, _) = GetUserContext();
                var result = await _ledgerService.GetPaymentComprehensiveDetail(companyId, customerId, paymentNumber);

                return result == null ? NotFound() : Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error fetching comprehensive payment detail: {ex.Message}");
                return BadRequest(ex.Message);
            }
        }

        /// <summary>
        /// Get all payments for a company exclusively by company ID
        /// Joins tbl_customer_payment with tbl_customer and tbl_company
        /// GET /api/ledger/payments/company
        /// </summary>
        [HttpGet("payments/company")]
        [EnableRateLimiting("readLimiter")]
        public async Task<ActionResult<List<PaymentComprehensiveDetailDTO>>> GetPaymentsByCompanyId()
        {
            try
            {
                var (companyId, _, _, _) = GetUserContext();
                var result = await _ledgerService.GetPaymentsByCompanyId(companyId);

                return Ok(result ?? new List<PaymentComprehensiveDetailDTO>());
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error fetching payments by company: {ex.Message}");
                return BadRequest(ex.Message);
            }
        }

        /// <summary>
        /// Get all payments for a customer exclusively by customer ID
        /// Joins tbl_customer_payment with tbl_customer and tbl_company
        /// GET /api/ledger/payments/customer/{customerId}
        /// </summary>
        [HttpGet("payments/customer/{customerId}")]
        [EnableRateLimiting("readLimiter")]
        public async Task<ActionResult<List<PaymentComprehensiveDetailDTO>>> GetPaymentsByCustomerId(string customerId)
        {
            try
            {
                var (companyId, _, _, _) = GetUserContext();
                var result = await _ledgerService.GetPaymentsByCustomerId(companyId, customerId);

                return Ok(result ?? new List<PaymentComprehensiveDetailDTO>());
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error fetching payments by customer: {ex.Message}");
                return BadRequest(ex.Message);
            }
        }

        /// <summary>
        /// Get payment details exclusively by payment number
        /// Joins tbl_customer_payment with tbl_customer and tbl_company
        /// GET /api/ledger/payments/{paymentNumber}/detail
        /// </summary>
        [HttpGet("payments/{paymentNumber}/detail")]
        [EnableRateLimiting("readLimiter")]
        public async Task<ActionResult<PaymentComprehensiveDetailDTO>> GetPaymentByPaymentNumber(string paymentNumber)
        {
            try
            {
                var (companyId, _, _, _) = GetUserContext();
                var result = await _ledgerService.GetPaymentByPaymentNumber(companyId, paymentNumber);

                return result == null ? NotFound() : Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error fetching payment: {ex.Message}");
                return BadRequest(ex.Message);
            }
        }

        /// <summary>
        /// Revert/Delete payment - mark as inactive and reverse allocations
        /// DELETE /api/ledger/payment/{paymentNumber}
        /// </summary>
        [HttpDelete("payment/{paymentNumber}")]
        [EnableRateLimiting("apiLimiter")]
        public async Task<ActionResult<APIResponse>> RevertPayment(string paymentNumber)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(paymentNumber))
                    return BadRequest(new APIResponse { Result = "fail", ErrorMessage = "PaymentNumber is required" });

                var (companyId, userId, ipAddress, _) = GetUserContext();
                var response = await _ledgerService.RevertPayment(companyId, paymentNumber, userId, ipAddress);

                return response.Result == "pass" ? Ok(response) : BadRequest(response);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error reverting payment: {ex.Message}");
                return BadRequest(new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        /// <summary>
        /// Get unallocated payments for customer
        /// GET /api/ledger/customer/{customerId}/unallocated-payments
        /// </summary>
        [HttpGet("customer/{customerId}/unallocated-payments")]
        [EnableRateLimiting("readLimiter")]
        public async Task<ActionResult<List<UnallocatedPaymentDTO>>> GetUnallocatedPayments(string customerId)
        {
            try
            {
                var (companyId, _, _, _) = GetUserContext();
                var result = await _ledgerService.GetUnallocatedPayments(companyId, customerId);

                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error fetching unallocated payments: {ex.Message}");
                return BadRequest(ex.Message);
            }
        }

        #endregion

        #region RECONCILIATION & ANALYTICS

        /// <summary>
        /// Mark payment as fully reconciled (bank-verified)
        /// POST /api/ledger/payment/{paymentNumber}/reconcile
        /// </summary>
        [HttpPost("payment/{paymentNumber}/reconcile")]
        [EnableRateLimiting("apiLimiter")]
        public async Task<ActionResult<APIResponse>> ReconcilePayment(string paymentNumber)
        {
            try
            {
                var (companyId, userId, ipAddress, _) = GetUserContext();
                var response = await _ledgerService.ReconcilePayment(companyId, paymentNumber, userId, ipAddress);

                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error reconciling payment: {ex.Message}");
                return BadRequest(new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        /// <summary>
        /// Get DSO (Days Sales Outstanding) Analysis
        /// GET /api/ledger/analytics/dso
        /// </summary>
        [HttpGet("analytics/dso")]
        [EnableRateLimiting("readLimiter")]
        public async Task<ActionResult<DSOAnalysisDTO>> GetDSOAnalysis()
        {
            try
            {
                var (companyId, _, _, _) = GetUserContext();
                var result = await _ledgerService.GetDSOAnalysis(companyId);

                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error calculating DSO: {ex.Message}");
                return BadRequest(ex.Message);
            }
        }

        /// <summary>
        /// Get customer health score (credit rating)
        /// GET /api/ledger/customer/{customerId}/health-score
        /// </summary>
        [HttpGet("customer/{customerId}/health-score")]
        [EnableRateLimiting("readLimiter")]
        public async Task<ActionResult<HealthScoreDTO>> GetCustomerHealthScore(string customerId)
        {
            try
            {
                var (companyId, _, _, _) = GetUserContext();
                var result = await _ledgerService.GetCustomerHealthScore(companyId, customerId);

                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error calculating health score: {ex.Message}");
                return BadRequest(ex.Message);
            }
        }

        #endregion

        #region EXPORTS

        /// <summary>
        /// Export customer statement as PDF
        /// GET /api/ledger/customer/{customerId}/export/pdf
        /// </summary>
        [HttpGet("customer/{customerId}/export/pdf")]
        [EnableRateLimiting("readLimiter")]
        public async Task<ActionResult> ExportStatementPDF(string customerId)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(customerId))
                    return BadRequest("CustomerId is required");

                var (companyId, _, _, _) = GetUserContext();
                var pdfBytes = await _ledgerService.ExportCustomerStatementPDF(companyId, customerId);

                if (pdfBytes == null || pdfBytes.Length == 0)
                    return NotFound("No data to export");

                return File(pdfBytes, "application/pdf", $"Statement_{customerId}_{DateTime.UtcNow:yyyyMMdd}.pdf");
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error exporting PDF: {ex.Message}");
                return BadRequest(ex.Message);
            }
        }

        /// <summary>
        /// Export ageing report as Excel
        /// GET /api/ledger/ageing/export/excel
        /// </summary>
        [HttpGet("ageing/export/excel")]
        [EnableRateLimiting("readLimiter")]
        public async Task<ActionResult> ExportAgeingReportExcel()
        {
            try
            {
                var (companyId, _, _, isSuperAdmin) = GetUserContext();
                var excelBytes = await _ledgerService.ExportAgeingReportExcel(companyId, isSuperAdmin);

                if (excelBytes == null || excelBytes.Length == 0)
                    return NotFound("No data to export");

                return File(excelBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    $"AgeingReport_{DateTime.UtcNow:yyyyMMdd}.xlsx");
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error exporting Excel: {ex.Message}");
                return BadRequest(ex.Message);
            }
        }

        #endregion

        #region MAINTENANCE OPERATIONS

        /// <summary>
        /// Update ageing buckets (recalculate aged invoices)
        /// POST /api/ledger/maintenance/update-ageing
        /// Runs automatically daily @ 1 AM, but can be triggered manually by Admins
        /// </summary>
        [HttpPost("maintenance/update-ageing")]
        [EnableRateLimiting("apiLimiter")]
        // Allow both Admin and SuperAdmin role variants (server accepts Admin or super_admin tokens)
        [Authorize(Roles = "Admin,SuperAdmin,super_admin")]
        public async Task<ActionResult<APIResponse>> UpdateAgeingBuckets()
        {
            try
            {
                var (companyId, _, _, _) = GetUserContext();
                var response = await _ledgerService.UpdateAgeingBuckets(companyId);

                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error updating ageing: {ex.Message}");
                return BadRequest(new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        /// <summary>
        /// Refresh outstanding summary table (recalculate outstanding AR)
        /// POST /api/ledger/maintenance/refresh-outstanding
        /// Runs automatically daily @ 1:15 AM, but can be triggered manually by Admins
        /// </summary>
        [HttpPost("maintenance/refresh-outstanding")]
        [EnableRateLimiting("apiLimiter")]
        [Authorize(Roles = "Admin,SuperAdmin,super_admin")]
        public async Task<ActionResult<APIResponse>> RefreshOutstandingSummary()
        {
            try
            {
                var (companyId, _, _, _) = GetUserContext();
                var response = await _ledgerService.RefreshOutstandingSummary(companyId);

                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error refreshing outstanding: {ex.Message}");
                return BadRequest(new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        /// <summary>
        /// Create ageing snapshot for historical tracking
        /// POST /api/ledger/maintenance/create-snapshot
        /// Runs automatically on 1st of month @ 2 AM, but can be triggered manually by Admins
        /// </summary>
        [HttpPost("maintenance/create-snapshot")]
        [EnableRateLimiting("apiLimiter")]
        [Authorize(Roles = "Admin,SuperAdmin,super_admin")]
        public async Task<ActionResult<APIResponse>> CreateAgeingSnapshot()
        {
            try
            {
                var (companyId, userId, _, _) = GetUserContext();
                var response = await _ledgerService.CreateAgeingSnapshot(companyId, userId);

                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error creating snapshot: {ex.Message}");
                return BadRequest(new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        #endregion
    }

    #region REQUEST/RESPONSE DTOs (Local to Controller)

    public class CreateInvoiceLedgerRequest
    {
        [JsonPropertyName("customerId")]
        public string? CustomerId { get; set; }

        [JsonPropertyName("invoiceNumber")]
        public string? InvoiceNumber { get; set; }

        [JsonPropertyName("invoiceDate")]
        public DateTime InvoiceDate { get; set; }

        [JsonPropertyName("dueDate")]
        public DateTime DueDate { get; set; }

        [JsonPropertyName("invoiceAmount")]
        public decimal InvoiceAmount { get; set; }
    }

    #endregion
}
