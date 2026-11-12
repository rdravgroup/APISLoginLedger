using Microsoft.EntityFrameworkCore;
using store_app_apis.Helper;
using store_app_apis.Modal;
using store_app_apis.Repos;
using store_app_apis.Repos.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace store_app_apis.Service
{
    /// <summary>
    /// Customer Ledger Service - Accounts Receivable Management
    /// Handles ledger entries, outstanding balances, payments, and ageing reports
    /// Implements multi-tenancy via company_id with isolation at service level
    /// </summary>
    public class CustomerLedgerService : ICustomerLedgerService
    {
        private readonly StoreAppContext _context;
        private readonly ILogger<CustomerLedgerService> _logger;

        public CustomerLedgerService(StoreAppContext context, ILogger<CustomerLedgerService> logger)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _logger = logger;
        }

        #region LEDGER OPERATIONS

        /// <summary>
        /// Create invoice ledger entry when invoice is posted
        /// Called automatically from InvoiceService
        /// </summary>
        public async Task<APIResponse> CreateInvoiceLedgerEntry(
            string companyId, string customerId, string invoiceNumber, 
            DateTime invoiceDate, DateTime dueDate, decimal invoiceAmount, 
            string createdBy, string ipAddress)
        {
            APIResponse response = new APIResponse();
            
            try
            {
                _logger?.LogInformation($"[LEDGER] Creating invoice entry: {invoiceNumber} for customer {customerId}");

                // Validate inputs
                if (string.IsNullOrWhiteSpace(companyId) || string.IsNullOrWhiteSpace(customerId) 
                    || string.IsNullOrWhiteSpace(invoiceNumber))
                {
                    _logger?.LogWarning("[LEDGER] Invalid parameters for invoice ledger entry");
                    response.Result = "fail";
                    response.ErrorMessage = "Company, customer, and invoice number are required";
                    return response;
                }

                // Verify customer exists
                var customer = await _context.TblCustomers
                    .FirstOrDefaultAsync(c => c.UniqueKeyID == customerId && c.CompanyId == companyId);
                
                if (customer == null)
                {
                    _logger?.LogWarning($"[LEDGER] Customer not found: {customerId}");
                    response.Result = "fail";
                    response.ErrorMessage = "Customer not found";
                    return response;
                }

                // Create ledger entry
                var ledgerEntry = new TblCustomerLedger
                {
                    CompanyId = companyId,
                    CustomerId = customerId,
                    ReferenceType = "INVOICE",
                    ReferenceNumber = invoiceNumber,
                    ReferenceDate = invoiceDate,
                    DebitAmount = invoiceAmount,
                    CreditAmount = 0,
                    OutstandingAmount = invoiceAmount,
                    OriginalDueDate = dueDate,
                    DaysOverdue = 0,
                    AgeingBucket = "0-30",
                    Description = $"Invoice {invoiceNumber}",
                    IsReconciled = false,
                    IsActive = true,
                    CreateDate = DateTime.UtcNow,
                    CreateBy = createdBy,
                    CreateIp = ipAddress
                };

                _context.TblCustomerLedgers.Add(ledgerEntry);
                await _context.SaveChangesAsync();

                _logger?.LogInformation($"[LEDGER] Invoice entry created successfully: {invoiceNumber}");

                // Update outstanding summary
                await RefreshOutstandingSummary(companyId);

                response.Result = "pass";
                response.ErrorMessage = "Invoice ledger entry created successfully";
                response.Data = ledgerEntry.LedgerId;
                return response;
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[LEDGER] Error creating invoice entry: {ex.Message}");
                response.Result = "fail";
                response.ErrorMessage = $"Error creating ledger entry: {ex.Message}";
                return response;
            }
        }

        /// <summary>
        /// Record customer payment
        /// </summary>
        public async Task<APIResponse> CreatePaymentEntry(
            string companyId, string customerId, PaymentEntryRequest req,
            string createdBy, string ipAddress)
        {
            APIResponse response = new APIResponse();

            try
            {
                _logger?.LogInformation($"[PAYMENT] Recording payment for customer {customerId}: ₹{req.Amount}");

                // Validate inputs
                if (string.IsNullOrWhiteSpace(companyId) || req.Amount <= 0)
                {
                    _logger?.LogWarning("[PAYMENT] Invalid payment amount or company");
                    response.Result = "fail";
                    response.ErrorMessage = "Valid amount and company are required";
                    return response;
                }

                // Verify customer exists
                var customer = await _context.TblCustomers
                    .FirstOrDefaultAsync(c => c.UniqueKeyID == customerId && c.CompanyId == companyId);

                if (customer == null)
                {
                    _logger?.LogWarning($"[PAYMENT] Customer not found: {customerId}");
                    response.Result = "fail";
                    response.ErrorMessage = "Customer not found";
                    return response;
                }

                // Invoice-level receipts stay on the selected invoice. Customer-level
                // receipts continue to use oldest-due-first auto-allocation.
                if (!string.IsNullOrWhiteSpace(req.InvoiceNumber))
                {
                    var invoiceNumber = req.InvoiceNumber.Trim();
                    var invoiceLedger = await _context.TblCustomerLedgers.FirstOrDefaultAsync(l =>
                        l.CompanyId == companyId && l.CustomerId == customerId &&
                        l.ReferenceType == "INVOICE" && l.ReferenceNumber == invoiceNumber &&
                        l.IsActive == true);
                    if (invoiceLedger == null || invoiceLedger.OutstandingAmount <= 0)
                    {
                        response.Result = "fail";
                        response.ErrorMessage = "The selected invoice has no outstanding balance.";
                        return response;
                    }
                    if (req.Amount > invoiceLedger.OutstandingAmount)
                    {
                        response.Result = "fail";
                        response.ErrorMessage = $"Payment exceeds invoice {invoiceNumber} outstanding balance of {invoiceLedger.OutstandingAmount:N2}.";
                        return response;
                    }
                }

                // Generate payment number
                var paymentNumber = await GeneratePaymentNumber(companyId);

                // Create payment record
                var payment = new TblCustomerPayment
                {
                    CompanyId = companyId,
                    CustomerId = customerId,
                    PaymentNumber = paymentNumber,
                    ReceiptDate = req.ReceiptDate,
                    PaymentAmount = req.Amount,
                    PaymentMethod = req.PaymentMethod,
                    ChequeNumber = req.ChequeNumber,
                    ChequeBank = req.ChequeBank,
                    ChequeBranch = req.ChequeBranch,
                    ChequeDate = req.ChequeDate,
                    TransactionId = req.TransactionId,
                    TransactionDate = req.TransactionDate,
                    AllocatedAmount = 0,
                    UnallocatedAmount = req.Amount,
                    Status = "PENDING",
                    Notes = req.Notes,
                    IsActive = true,
                    CreateDate = DateTime.UtcNow,
                    CreateBy = createdBy,
                    CreateIp = ipAddress
                };

                _context.TblCustomerPayments.Add(payment);
                await _context.SaveChangesAsync();

                _logger?.LogInformation($"[PAYMENT] Payment recorded: {paymentNumber}");

                // Create ledger entry for payment
                var paymentLedger = new TblCustomerLedger
                {
                    CompanyId = companyId,
                    CustomerId = customerId,
                    ReferenceType = "PAYMENT",
                    ReferenceNumber = paymentNumber,
                    ReferenceDate = req.ReceiptDate,
                    DebitAmount = 0,
                    CreditAmount = req.Amount,
                    OutstandingAmount = 0, // Will be updated on allocation
                    OriginalDueDate = req.ReceiptDate,
                    DaysOverdue = 0,
                    AgeingBucket = "Current",
                    Description = $"Payment {paymentNumber}",
                    IsReconciled = false,
                    IsActive = true,
                    CreateDate = DateTime.UtcNow,
                    CreateBy = createdBy,
                    CreateIp = ipAddress
                };

                _context.TblCustomerLedgers.Add(paymentLedger);
                await _context.SaveChangesAsync();

                _logger?.LogInformation($"[PAYMENT] Payment ledger entry created: {paymentNumber}");

                _logger?.LogInformation($"[PAYMENT] Allocating payment {paymentNumber} to {(string.IsNullOrWhiteSpace(req.InvoiceNumber) ? "oldest outstanding invoices" : $"invoice {req.InvoiceNumber}")}...");
                var allocationResult = await AutoAllocatePaymentToInvoices(
                    companyId, customerId, paymentNumber, req.Amount, createdBy, ipAddress,
                    req.InvoiceNumber?.Trim());

                if (allocationResult.Result == "pass")
                {
                    _logger?.LogInformation($"[PAYMENT] Auto-allocation completed: {allocationResult.ErrorMessage}");
                }
                else
                {
                    _logger?.LogWarning($"[PAYMENT] Auto-allocation partially failed: {allocationResult.ErrorMessage}");
                    // Note: Payment is still recorded, allocation failure is non-blocking
                }

                // Refresh outstanding summary
                await RefreshOutstandingSummary(companyId);

                response.Result = "pass";
                response.ErrorMessage = "Payment recorded and auto-allocated successfully";
                response.Data = new { PaymentNumber = paymentNumber, PaymentId = payment.PaymentId, AllocationDetails = allocationResult.Data };
                return response;
            }
            catch (Exception ex)
            {
                // Log full exception including inner exceptions for diagnostics
                _logger?.LogError(ex, "[PAYMENT] Error recording payment");
                if (ex.InnerException != null)
                {
                    _logger?.LogError(ex.InnerException, "[PAYMENT] Inner exception during payment save");
                }

                response.Result = "fail";
                response.ErrorMessage = $"Error recording payment: {ex.Message}";
                return response;
            }
        }

        /// <summary>
        /// Record adjustment (credit note, debit note, write-off)
        /// </summary>
        public async Task<APIResponse> CreateAdjustmentEntry(
            string companyId, string customerId, AdjustmentEntryRequest req,
            string createdBy, string ipAddress)
        {
            APIResponse response = new APIResponse();

            try
            {
                _logger?.LogInformation($"[ADJUSTMENT] Recording {req.AdjustmentType} for customer {customerId}: ₹{req.Amount}");

                // Validate
                if (req.Amount <= 0)
                {
                    response.Result = "fail";
                    response.ErrorMessage = "Amount must be greater than zero";
                    return response;
                }

                // Validate adjustment type
                if (string.IsNullOrWhiteSpace(req.AdjustmentType))
                {
                    response.Result = "fail";
                    response.ErrorMessage = "Adjustment type is required";
                    return response;
                }

                // Generate adjustment number
                var adjustmentNumber = await GenerateAdjustmentNumber(companyId, req.AdjustmentType);

                // Determine debit/credit based on type
                decimal debitAmount = 0;
                decimal creditAmount = 0;

                switch (req.AdjustmentType)
                {
                    case "DEBIT_NOTE":
                        debitAmount = req.Amount; // Customer owes more
                        break;
                    case "CREDIT_NOTE":
                        creditAmount = req.Amount; // Customer owes less
                        break;
                    case "WRITE_OFF":
                        creditAmount = req.Amount; // Write off as bad debt
                        break;
                }

                // Create ledger entry
                var ledgerEntry = new TblCustomerLedger
                {
                    CompanyId = companyId,
                    CustomerId = customerId,
                    ReferenceType = req.AdjustmentType,
                    ReferenceNumber = adjustmentNumber,
                    ReferenceDate = DateTime.UtcNow,
                    DebitAmount = debitAmount,
                    CreditAmount = creditAmount,
                    OutstandingAmount = debitAmount - creditAmount,
                    OriginalDueDate = DateTime.UtcNow,
                    DaysOverdue = 0,
                    AgeingBucket = "Current",
                    Description = req.Reason,
                    IsReconciled = false,
                    IsActive = true,
                    CreateDate = DateTime.UtcNow,
                    CreateBy = createdBy,
                    CreateIp = ipAddress
                };

                _context.TblCustomerLedgers.Add(ledgerEntry);
                await _context.SaveChangesAsync();

                _logger?.LogInformation($"[ADJUSTMENT] {req.AdjustmentType} recorded: {adjustmentNumber}");

                // Refresh outstanding if write-off
                if (req.AdjustmentType == "WRITE_OFF")
                {
                    await RefreshOutstandingSummary(companyId);
                }

                response.Result = "pass";
                response.ErrorMessage = $"{req.AdjustmentType} recorded successfully";
                response.Data = adjustmentNumber;
                return response;
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[ADJUSTMENT] Error: {ex.Message}");
                response.Result = "fail";
                response.ErrorMessage = $"Error recording adjustment: {ex.Message}";
                return response;
            }
        }



        #endregion

        #region LEDGER QUERIES

        /// <summary>
        /// Get complete customer ledger detail
        /// </summary>
        public async Task<CustomerLedgerDetailDTO> GetCustomerLedgerDetail(
            string companyId, string customerId)
        {
            try
            {
                _logger?.LogInformation($"[QUERY] Getting ledger detail for {customerId}");

                // Get customer info
                var customer = await _context.TblCustomers
                    .FirstOrDefaultAsync(c => c.UniqueKeyID == customerId && c.CompanyId == companyId);

                if (customer == null)
                    return null!;

                // Get all transactions
                var transactions = await _context.TblCustomerLedgers
                    .Where(l => l.CompanyId == companyId && l.CustomerId == customerId && l.IsActive == true)
                    .OrderByDescending(l => l.ReferenceDate)
                    .ToListAsync();

                // Calculate running balance
                decimal runningBalance = 0;
                var ledgerDTOs = new List<LedgerTransactionDTO>();

                foreach (var txn in transactions.Reverse<TblCustomerLedger>().ToList())
                {
                    runningBalance += txn.DebitAmount - txn.CreditAmount;
                    ledgerDTOs.Add(new LedgerTransactionDTO
                    {
                        LedgerId = txn.LedgerId,
                        ReferenceType = txn.ReferenceType ?? "",
                        ReferenceNumber = txn.ReferenceNumber ?? "",
                        TransactionDate = txn.ReferenceDate,
                        Debit = txn.DebitAmount,
                        Credit = txn.CreditAmount,
                        Balance = runningBalance,
                        Description = txn.Description ?? "",
                        DaysOverdue = txn.DaysOverdue,
                        AgeingBucket = txn.AgeingBucket ?? "0-30"
                    });
                }
                ledgerDTOs.Reverse();

                // Get outstanding and ageing
                var outstanding = await GetOutstandingBalance(companyId, customerId);
                var ageing = await GetCustomerAgeingReport(companyId, customerId);

                var totalInvoiced = transactions.Where(t => t.ReferenceType == "INVOICE")
                    .Sum(t => t.DebitAmount);
                var totalPaid = transactions.Where(t => t.ReferenceType == "PAYMENT")
                    .Sum(t => t.CreditAmount);
                var totalReturns = transactions.Where(t => t.ReferenceType == "RETURN")
                    .Sum(t => t.CreditAmount);
                var totalRefunds = transactions.Where(t => t.ReferenceType == "REFUND")
                    .Sum(t => t.DebitAmount);
                var openInvoices = transactions.Where(t => t.ReferenceType == "INVOICE" && t.OutstandingAmount > 0m).ToList();
                var today = DateTime.UtcNow.Date;
                var daysOutstanding = openInvoices
                    .Where(t => t.OriginalDueDate.Date < today)
                    .Select(t => (today - t.OriginalDueDate.Date).Days)
                    .DefaultIfEmpty(0)
                    .Max();

                return new CustomerLedgerDetailDTO
                {
                    CustomerId = customerId,
                    CustomerName = customer.Name ?? customer.UniqueKeyID,
                    Email = customer.Email,
                    TotalInvoiced = totalInvoiced,
                    TotalPaid = totalPaid,
                    TotalReturns = totalReturns,
                    TotalRefunds = totalRefunds,
                    InvoiceCount = transactions.Count(t => t.ReferenceType == "INVOICE"),
                    OpenInvoiceCount = openInvoices.Count,
                    PaymentCount = transactions.Count(t => t.ReferenceType == "PAYMENT"),
                    DaysOutstanding = daysOutstanding,
                    Outstanding = outstanding?.OutstandingAmount ?? 0,
                    Transactions = ledgerDTOs,
                    OutstandingBalance = outstanding,
                    Ageing = ageing
                };
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[QUERY] Error getting ledger detail: {ex.Message}");
                return null!;
            }
        }

        /// <summary>
        /// Get paginated customer statement
        /// </summary>
        public async Task<PagedResult<LedgerTransactionDTO>> GetCustomerStatementPaged(
            string companyId, string customerId, int pageNumber = 1, int pageSize = 20)
        {
            try
            {
                pageNumber = Math.Max(pageNumber, 1);
                pageSize = Math.Min(pageSize, 100); // Max 100 per page

                var query = _context.TblCustomerLedgers
                    .Where(l => l.CompanyId == companyId && l.CustomerId == customerId && l.IsActive == true)
                    .OrderByDescending(l => l.ReferenceDate);

                var totalRecords = await query.CountAsync();
                var totalPages = (int)Math.Ceiling((decimal)totalRecords / pageSize);

                var transactions = await query
                    .Skip((pageNumber - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();

                var dtos = transactions.Select(t => new LedgerTransactionDTO
                {
                    LedgerId = t.LedgerId,
                    ReferenceType = t.ReferenceType,
                    ReferenceNumber = t.ReferenceNumber,
                    TransactionDate = t.ReferenceDate,
                    Debit = t.DebitAmount,
                    Credit = t.CreditAmount,
                    Balance = t.OutstandingAmount,
                    Description = t.Description,
                    DaysOverdue = t.DaysOverdue,
                    AgeingBucket = t.AgeingBucket
                }).ToList();

                return new PagedResult<LedgerTransactionDTO>
                {
                    Data = dtos,
                    CurrentPage = pageNumber,
                    TotalPages = totalPages,
                    TotalRecords = totalRecords,
                    PageSize = pageSize
                };
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[QUERY] Error in pagination: {ex.Message}");
                return new PagedResult<LedgerTransactionDTO> { Data = new List<LedgerTransactionDTO>() };
            }
        }

        #endregion

        #region OUTSTANDING BALANCE

        /// <summary>
        /// Get outstanding balance for single customer
        /// </summary>
        public async Task<OutstandingBalanceDTO> GetOutstandingBalance(
            string companyId, string customerId)
        {
            try
            {
                _logger?.LogInformation($"[OUTSTANDING] Fetching balance for {customerId}");

                // Left outer join - customer exists, outstanding may not
                var query = from cust in _context.TblCustomers
                            join outst in _context.TblCustomerOutstandings
                            on new { cust.UniqueKeyID, cust.CompanyId } 
                            equals new { UniqueKeyID = outst.CustomerId, outst.CompanyId }
                            into outstandingGroup
                            from outstandingRecord in outstandingGroup.DefaultIfEmpty()
                            where cust.UniqueKeyID == customerId && cust.CompanyId == companyId
                            select new
                            {
                                Customer = cust,
                                Outstanding = outstandingRecord
                            };

                var data = await query.FirstOrDefaultAsync();

                if (data?.Customer == null)
                    return null!;

                var customer = data.Customer;
                var outstanding = data.Outstanding;

                return new OutstandingBalanceDTO
                {
                    // Customer Information
                    CustomerId = customer.UniqueKeyID ?? customerId,
                    CustomerName = customer.Name ?? customer.UniqueKeyID ?? customerId,
                    CustomerCompanyName = customer.customer_company,
                    MobileNo = customer.MobileNo,
                    EmailId = customer.Email,

                    // Amount Summary
                    TotalInvoiced = outstanding?.TotalInvoiced ?? 0,
                    OutstandingAmount = outstanding?.OutstandingAmount ?? 0,
                    TotalPaid = outstanding?.TotalPaid ?? 0,

                    // Ageing Buckets
                    Current_0_30 = outstanding?.Current_0_30 ?? 0,
                    Overdue_31_60 = outstanding?.Overdue_31_60 ?? 0,
                    Overdue_61_90 = outstanding?.Overdue_61_90 ?? 0,
                    Overdue_90_Plus = outstanding?.Overdue_90Plus ?? 0,

                    // Key Metrics
                    LastTransactionDate = outstanding?.LastTransactionDate,
                    LastPaymentDate = outstanding?.LastPaymentDate,
                    HighestOutstanding = outstanding?.HighestOutstanding ?? 0,
                    AverageDaysToPay = outstanding?.AverageDaysToPay ?? 0,
                    OutstandingInvoices = await GetOutstandingInvoices(companyId, customerId)
                };
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[OUTSTANDING] Error: {ex.Message}");
                return null!;
            }
        }

        /// <summary>
        /// Get company-level outstanding report
        /// </summary>
        public async Task<PagedResult<OutstandingBalanceDTO>> GetCompanyOutstandingReport(
            string companyId, bool isSuperAdmin, OutstandingFilterRequest filter)
        {
            try
            {
                _logger?.LogInformation($"[REPORT] Getting company outstanding report with filters");

                // Build query with JOIN for customer data
                var query = from outstanding in _context.TblCustomerOutstandings
                           join customer in _context.TblCustomers
                           on new { outstanding.CompanyId, outstanding.CustomerId } 
                           equals new { customer.CompanyId, CustomerId = customer.UniqueKeyID }
                           where outstanding.CompanyId == companyId
                           select new OutstandingBalanceDTO
                           {
                               // Customer Information
                               CustomerId = customer.UniqueKeyID,
                               CustomerName = customer.Name,
                               CustomerCompanyName = customer.customer_company,
                               MobileNo = customer.MobileNo,
                               EmailId = customer.Email,

                               // Amount Summary
                               TotalInvoiced = outstanding.TotalInvoiced,
                               OutstandingAmount = outstanding.OutstandingAmount,
                               TotalPaid = outstanding.TotalPaid,

                               // Ageing Buckets
                               Current_0_30 = outstanding.Current_0_30,
                               Overdue_31_60 = outstanding.Overdue_31_60,
                               Overdue_61_90 = outstanding.Overdue_61_90,
                               Overdue_90_Plus = outstanding.Overdue_90Plus,

                               // Key Metrics
                               LastTransactionDate = outstanding.LastTransactionDate,
                               LastPaymentDate = outstanding.LastPaymentDate,
                               HighestOutstanding = outstanding.HighestOutstanding,
                               AverageDaysToPay = outstanding.AverageDaysToPay
                           };

                // ===== FLEXIBLE FILTERING =====
                // By default: NO filtering - show all records
                // Only apply filters when explicitly requested

                // 1. Outstanding Amount Range Filter (only if min/max specified)
                if (filter.MinOutstanding.HasValue || filter.MaxOutstanding.HasValue)
                {
                    if (filter.MinOutstanding.HasValue)
                        query = query.Where(o => o.OutstandingAmount >= filter.MinOutstanding.Value);
                    
                    if (filter.MaxOutstanding.HasValue)
                        query = query.Where(o => o.OutstandingAmount <= filter.MaxOutstanding.Value);
                    
                    _logger?.LogInformation($"[REPORT] Filtering by outstanding amount: Min={filter.MinOutstanding}, Max={filter.MaxOutstanding}");
                }

                // 2. Overdue Filter
                if (filter.ShowOnlyOverdue)
                {
                    query = query.Where(o => o.Overdue_31_60 > 0 || o.Overdue_61_90 > 0 || o.Overdue_90_Plus > 0);
                    _logger?.LogInformation($"[REPORT] Filtering for overdue customers only");
                }

                // 3. Ageing Bucket Filter
                if (!string.IsNullOrWhiteSpace(filter.AgeingBucket))
                {
                    query = filter.AgeingBucket.ToLower() switch
                    {
                        "0-30" => query.Where(o => o.Current_0_30 > 0),
                        "31-60" => query.Where(o => o.Overdue_31_60 > 0),
                        "61-90" => query.Where(o => o.Overdue_61_90 > 0),
                        "90+" => query.Where(o => o.Overdue_90_Plus > 0),
                        _ => query
                    };
                    _logger?.LogInformation($"[REPORT] Filtering by ageing bucket: {filter.AgeingBucket}");
                }

                // 4. Payment History Filter - Never Paid
                if (filter.NeverPaid)
                {
                    query = query.Where(o => o.LastPaymentDate == null && o.TotalPaid == 0);
                    _logger?.LogInformation($"[REPORT] Filtering for customers who never paid");
                }

                // 5. Payment History Filter - No Payment for X Days
                if (filter.MinLastPaymentDays.HasValue && filter.MinLastPaymentDays.Value > 0)
                {
                    var cutoffDate = DateTime.UtcNow.AddDays(-filter.MinLastPaymentDays.Value);
                    query = query.Where(o => o.LastPaymentDate == null || o.LastPaymentDate < cutoffDate);
                    _logger?.LogInformation($"[REPORT] Filtering for no payment in last {filter.MinLastPaymentDays} days");
                }

                // Exact customer selected from the A/R autocomplete.
                if (!string.IsNullOrWhiteSpace(filter.CustomerId))
                    query = query.Where(o => o.CustomerId == filter.CustomerId);

                // 6. Customer Name Filter (partial match, case-insensitive)
                if (!string.IsNullOrWhiteSpace(filter.CustomerName))
                {
                    var nameFilter = filter.CustomerName.ToLower();
                    query = query.Where(o => o.CustomerName.ToLower().Contains(nameFilter));
                    _logger?.LogInformation($"[REPORT] Filtering by customer name: {filter.CustomerName}");
                }

                // 7. Customer Company Filter (partial match, case-insensitive)
                if (!string.IsNullOrWhiteSpace(filter.CustomerCompany))
                {
                    var companyFilter = filter.CustomerCompany.ToLower();
                    query = query.Where(o => o.CustomerCompanyName != null && o.CustomerCompanyName.ToLower().Contains(companyFilter));
                    _logger?.LogInformation($"[REPORT] Filtering by customer company: {filter.CustomerCompany}");
                }

                // Activity-date filter selects customers whose last account activity fell in the range.
                if (filter.FromDate.HasValue)
                    query = query.Where(o => o.LastTransactionDate >= filter.FromDate.Value.Date);
                if (filter.ToDate.HasValue)
                {
                    var endExclusive = filter.ToDate.Value.Date.AddDays(1);
                    query = query.Where(o => o.LastTransactionDate < endExclusive);
                }

                // ===== SORTING =====
                query = filter.SortBy switch
                {
                    "outstanding" => query.OrderByDescending(o => o.OutstandingAmount),
                    "daysOverdue" => query.OrderByDescending(o => o.AverageDaysToPay),
                    "name" => query.OrderBy(o => o.CustomerName),
                    "lastPaymentDate" => query.OrderByDescending(o => o.LastPaymentDate),
                    "highestOutstanding" => query.OrderByDescending(o => o.HighestOutstanding),
                    _ => query.OrderByDescending(o => o.OutstandingAmount)
                };

                var totalRecords = await query.CountAsync();
                
                // ===== PAGINATION =====
                int pageNumber = filter.PageNumber ?? 1;
                int pageSize = filter.PageSize ?? 100;
                var dtos = await query
                    .Skip((pageNumber - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();

                var customerIds = dtos.Select(row => row.CustomerId)
                    .Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => id!).Distinct().ToList();
                if (customerIds.Count > 0)
                {
                    var breakdowns = await _context.TblCustomerLedgers.AsNoTracking()
                        .Where(row => row.CompanyId == companyId && row.IsActive == true && customerIds.Contains(row.CustomerId!))
                        .GroupBy(row => row.CustomerId!)
                        .Select(group => new
                        {
                            CustomerId = group.Key,
                            InvoiceCount = group.Count(row => row.ReferenceType == "INVOICE"),
                            OpenInvoiceCount = group.Count(row => row.ReferenceType == "INVOICE" && row.OutstandingAmount > 0m),
                            PaymentCount = group.Count(row => row.ReferenceType == "PAYMENT"),
                            TotalReturns = group.Where(row => row.ReferenceType == "RETURN").Sum(row => (decimal?)row.CreditAmount) ?? 0m,
                            TotalRefunds = group.Where(row => row.ReferenceType == "REFUND").Sum(row => (decimal?)row.DebitAmount) ?? 0m
                        })
                        .ToDictionaryAsync(row => row.CustomerId);

                    var openInvoiceRows = await _context.TblCustomerLedgers.AsNoTracking()
                        .Where(row => row.CompanyId == companyId && row.IsActive == true
                            && row.ReferenceType == "INVOICE" && row.OutstandingAmount > 0m
                            && customerIds.Contains(row.CustomerId!))
                        .Select(row => new { row.CustomerId, row.OriginalDueDate })
                        .ToListAsync();
                    var today = DateTime.UtcNow.Date;

                    foreach (var dto in dtos)
                    {
                        if (dto.CustomerId != null && breakdowns.TryGetValue(dto.CustomerId, out var breakdown))
                        {
                            dto.InvoiceCount = breakdown.InvoiceCount;
                            dto.OpenInvoiceCount = breakdown.OpenInvoiceCount;
                            dto.PaymentCount = breakdown.PaymentCount;
                            dto.TotalReturns = breakdown.TotalReturns;
                            dto.TotalRefunds = breakdown.TotalRefunds;
                        }

                        dto.DaysOutstanding = openInvoiceRows
                            .Where(row => row.CustomerId == dto.CustomerId && row.OriginalDueDate.Date < today)
                            .Select(row => (today - row.OriginalDueDate.Date).Days)
                            .DefaultIfEmpty(0)
                            .Max();
                    }
                }

                int totalPages = (int)Math.Ceiling((double)totalRecords / pageSize);

                _logger?.LogInformation($"[REPORT] Report retrieved: {dtos.Count} records out of {totalRecords} total, Page {pageNumber}/{totalPages}");

                return new PagedResult<OutstandingBalanceDTO>
                {
                    Data = dtos,
                    CurrentPage = pageNumber,
                    TotalPages = totalPages,
                    TotalRecords = totalRecords,
                    PageSize = pageSize
                };
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[REPORT] Error: {ex.Message}");
                return new PagedResult<OutstandingBalanceDTO> { Data = new List<OutstandingBalanceDTO>() };
            }
        }

        /// <summary>
        /// Get outstanding summary records updated since a given UTC date/time
        /// Useful for polling or notifications when new customers appear
        /// </summary>
        public async Task<List<RecentOutstandingDTO>> GetRecentOutstandings(string companyId, DateTime sinceUtc)
        {
            try
            {
                var records = await _context.TblCustomerOutstandings
                    .Where(o => o.CompanyId == companyId && o.UpdateDate != null && o.UpdateDate >= sinceUtc)
                    .OrderBy(o => o.UpdateDate)
                    .ToListAsync();

                return records.Select(r => new RecentOutstandingDTO
                {
                    CustomerId = r.CustomerId,
                    OutstandingAmount = r.OutstandingAmount,
                    Current_0_30 = r.Current_0_30,
                    Overdue_31_60 = r.Overdue_31_60,
                    Overdue_61_90 = r.Overdue_61_90,
                    Overdue_90Plus = r.Overdue_90Plus,
                    UpdateDateUtc = r.UpdateDate
                }).ToList();
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[REPORT] Error getting recent outstandings: {ex.Message}");
                return new List<RecentOutstandingDTO>();
            }
        }

        #endregion

        #region AGEING REPORT

        /// <summary>
        /// Get single customer ageing report with health score
        /// </summary>
        public async Task<AgeingReportDTO> GetCustomerAgeingReport(string companyId, string customerId)
        {
            try
            {
                _logger?.LogInformation($"[AGEING] Getting ageing report for {customerId}");

                var transactions = await _context.TblCustomerLedgers
                    .Where(l => l.CompanyId == companyId && l.CustomerId == customerId && l.IsActive == true && l.OutstandingAmount > 0)
                    .ToListAsync();

                var current_0_30 = transactions
                    .Where(t => t.AgeingBucket == "0-30")
                    .Sum(t => t.OutstandingAmount);

                var overdue_31_60 = transactions
                    .Where(t => t.AgeingBucket == "31-60")
                    .Sum(t => t.OutstandingAmount);

                var overdue_61_90 = transactions
                    .Where(t => t.AgeingBucket == "61-90")
                    .Sum(t => t.OutstandingAmount);

                var overdue_90_plus = transactions
                    .Where(t => t.AgeingBucket == "90+")
                    .Sum(t => t.OutstandingAmount);

                var grandTotal = current_0_30 + overdue_31_60 + overdue_61_90 + overdue_90_plus;

                // Calculate health score
                var healthScore = CalculateHealthScore(current_0_30, overdue_31_60, overdue_61_90, overdue_90_plus, grandTotal);

                var customer = await _context.TblCustomers
                    .FirstOrDefaultAsync(c => c.UniqueKeyID == customerId && c.CompanyId == companyId);

                return new AgeingReportDTO
                {
                    CustomerId = customerId,
                    CustomerName = customer?.Name ?? customerId,
                    Current_0_30 = current_0_30,
                    Overdue_31_60 = overdue_31_60,
                    Overdue_61_90 = overdue_61_90,
                    Overdue_90Plus = overdue_90_plus,
                    GrandTotal = grandTotal,
                    ReportDate = DateTime.UtcNow,
                    HealthScore = healthScore
                };
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[AGEING] Error: {ex.Message}");
                return new AgeingReportDTO();
            }
        }

        /// <summary>
        /// Get company-level ageing report (paginated)
        /// </summary>
        public async Task<PagedResult<AgeingReportDTO>> GetCompanyAgeingReport(
            string companyId, bool isSuperAdmin, int pageNumber = 1, int pageSize = 20)
        {
            try
            {
                pageNumber = Math.Max(pageNumber, 1);
                pageSize = Math.Min(pageSize, 100);

                var customers = await _context.TblCustomers
                    .Where(c => c.CompanyId == companyId && c.IsActive == true)
                    .Skip((pageNumber - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();

                var ageingReports = new List<AgeingReportDTO>();
                foreach (var customer in customers)
                {
                    var report = await GetCustomerAgeingReport(companyId, customer.UniqueKeyID ?? "");
                    if (report?.GrandTotal > 0)
                        ageingReports.Add(report);
                }

                var totalCustomers = await _context.TblCustomers
                    .CountAsync(c => c.CompanyId == companyId && c.IsActive == true);

                return new PagedResult<AgeingReportDTO>
                {
                    Data = ageingReports,
                    CurrentPage = pageNumber,
                    TotalPages = (int)Math.Ceiling((decimal)totalCustomers / pageSize),
                    TotalRecords = totalCustomers,
                    PageSize = pageSize
                };
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[AGEING] Error in report: {ex.Message}");
                return new PagedResult<AgeingReportDTO> { Data = new List<AgeingReportDTO>() };
            }
        }

        #endregion

        #region PAYMENT ALLOCATION

        /// <summary>
        /// Allocate payment to specific invoices
        /// </summary>
        public async Task<APIResponse> AllocatePaymentToInvoices(
            string companyId, PaymentAllocationRequest req,
            string allocatedBy, string ipAddress)
        {
            APIResponse response = new APIResponse();

            using (var transaction = await _context.Database.BeginTransactionAsync())
            {
                try
                {
                    _logger?.LogInformation($"[ALLOCATION] Allocating payment {req.PaymentNumber}");

                    // Get payment
                    var payment = await _context.TblCustomerPayments
                        .FirstOrDefaultAsync(p => p.CompanyId == companyId && p.PaymentNumber == req.PaymentNumber);

                    if (payment == null)
                    {
                        response.Result = "fail";
                        response.ErrorMessage = "Payment not found";
                        return response;
                    }

                    // Validate allocations
                    if (req.Allocations == null || req.Allocations.Count == 0)
                    {
                        response.Result = "fail";
                        response.ErrorMessage = "No allocations provided";
                        return response;
                    }

                    decimal newAllocationsTotal = 0;
                    var invoiceValidationErrors = new List<string>();

                    // VALIDATION STEP: Check each allocation before making any changes
                    foreach (var allocation in req.Allocations)
                    {
                        if (allocation.AllocatedAmount <= 0)
                        {
                            invoiceValidationErrors.Add($"Invalid amount for {allocation.InvoiceNumber}");
                            continue;
                        }

                        // Get invoice ledger to check balance
                        var invoiceLedger = await _context.TblCustomerLedgers
                            .FirstOrDefaultAsync(l => l.CompanyId == companyId 
                                && l.ReferenceNumber == allocation.InvoiceNumber
                                && l.ReferenceType == "INVOICE");

                        if (invoiceLedger == null)
                        {
                            invoiceValidationErrors.Add($"Invoice {allocation.InvoiceNumber} not found");
                            continue;
                        }

                        // Check if invoice has enough outstanding balance
                        if (allocation.AllocatedAmount > invoiceLedger.OutstandingAmount)
                        {
                            invoiceValidationErrors.Add(
                                $"Invoice {allocation.InvoiceNumber}: Cannot allocate ₹{allocation.AllocatedAmount}, " +
                                $"only ₹{invoiceLedger.OutstandingAmount} outstanding");
                            continue;
                        }

                        newAllocationsTotal += allocation.AllocatedAmount;
                    }

                    // If there are validation errors, return without making changes
                    if (invoiceValidationErrors.Count > 0)
                    {
                        await transaction.RollbackAsync();
                        response.Result = "fail";
                        response.ErrorMessage = string.Join("; ", invoiceValidationErrors);
                        return response;
                    }

                    // Check if total new allocation exceeds available payment balance
                    if (newAllocationsTotal > payment.PaymentAmount)
                    {
                        await transaction.RollbackAsync();
                        response.Result = "fail";
                        response.ErrorMessage = $"Total allocation ₹{newAllocationsTotal} exceeds payment amount ₹{payment.PaymentAmount}";
                        return response;
                    }

                    // PROCESSING STEP: Now process allocations with upsert logic
                    foreach (var allocation in req.Allocations)
                    {
                        if (allocation.AllocatedAmount <= 0)
                            continue;

                        // Check if allocation already exists for this payment+invoice combination
                        var existingAllocation = await _context.TblPaymentAllocations
                            .FirstOrDefaultAsync(a => a.CompanyId == companyId
                                && a.PaymentNumber == req.PaymentNumber
                                && a.InvoiceNumber == allocation.InvoiceNumber);

                        if (existingAllocation != null)
                        {
                            // UPDATE: Allocation already exists, update the amount
                            var oldAmount = existingAllocation.AllocatedAmount;
                            existingAllocation.AllocatedAmount = allocation.AllocatedAmount;
                            existingAllocation.AllocationNotes = $"Updated allocation: {allocation.AllocatedAmount} (was {oldAmount})";

                            _logger?.LogInformation($"[ALLOCATION] Updated existing allocation: {req.PaymentNumber} -> {allocation.InvoiceNumber}: ₹{oldAmount} -> ₹{allocation.AllocatedAmount}");

                            // Adjust invoice ledger by NET difference
                            var invoiceLedger = await _context.TblCustomerLedgers
                                .FirstOrDefaultAsync(l => l.CompanyId == companyId 
                                    && l.ReferenceNumber == allocation.InvoiceNumber
                                    && l.ReferenceType == "INVOICE");

                            if (invoiceLedger != null)
                            {
                                invoiceLedger.OutstandingAmount += (oldAmount - allocation.AllocatedAmount);  // Reverse old, apply new
                                invoiceLedger.UpdateDate = DateTime.UtcNow;
                                invoiceLedger.UpdateBy = allocatedBy;
                                invoiceLedger.UpdateIp = ipAddress;
                            }
                        }
                        else
                        {
                            // CREATE: New allocation record
                            var allocationRecord = new TblPaymentAllocation
                            {
                                CompanyId = companyId,
                                CustomerId = payment.CustomerId,
                                PaymentNumber = req.PaymentNumber,
                                InvoiceNumber = allocation.InvoiceNumber,
                                AllocatedAmount = allocation.AllocatedAmount,
                                AllocationNotes = $"Allocated: ₹{allocation.AllocatedAmount}",
                                CreateDate = DateTime.UtcNow,
                                CreateBy = allocatedBy,
                                CreateIp = ipAddress
                            };

                            _context.TblPaymentAllocations.Add(allocationRecord);

                            // Update invoice outstanding in ledger
                            var invoiceLedger = await _context.TblCustomerLedgers
                                .FirstOrDefaultAsync(l => l.CompanyId == companyId 
                                    && l.ReferenceNumber == allocation.InvoiceNumber
                                    && l.ReferenceType == "INVOICE");

                            if (invoiceLedger != null)
                            {
                                invoiceLedger.OutstandingAmount -= allocation.AllocatedAmount;
                                invoiceLedger.UpdateDate = DateTime.UtcNow;
                                invoiceLedger.UpdateBy = allocatedBy;
                                invoiceLedger.UpdateIp = ipAddress;
                            }

                            _logger?.LogInformation($"[ALLOCATION] Created new allocation: {req.PaymentNumber} -> {allocation.InvoiceNumber}: ₹{allocation.AllocatedAmount}");
                        }
                    }

                    // Recalculate total allocated amount from ALL allocations for this payment
                    var totalAllocatedFromDb = await _context.TblPaymentAllocations
                        .Where(a => a.CompanyId == companyId && a.PaymentNumber == req.PaymentNumber)
                        .SumAsync(a => a.AllocatedAmount);

                    // Update payment record with cumulative total
                    payment.AllocatedAmount = totalAllocatedFromDb;
                    payment.UnallocatedAmount = payment.PaymentAmount - totalAllocatedFromDb;
                    payment.Status = payment.UnallocatedAmount == 0 ? "FULLY_ALLOCATED" 
                        : payment.AllocatedAmount == 0 ? "PENDING" : "PARTIALLY_ALLOCATED";
                    payment.UpdateDate = DateTime.UtcNow;
                    payment.UpdateBy = allocatedBy;
                    payment.UpdateIp = ipAddress;

                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    _logger?.LogInformation($"[ALLOCATION] Complete: ₹{totalAllocatedFromDb} allocated, ₹{payment.UnallocatedAmount} remaining");

                    // Refresh outstanding summary
                    await RefreshOutstandingSummary(companyId);

                    response.Result = "pass";
                    response.ErrorMessage = $"Payment allocated successfully: ₹{totalAllocatedFromDb}";
                    response.Data = new { AllocatedAmount = totalAllocatedFromDb, RemainingAmount = payment.UnallocatedAmount };
                    return response;
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    _logger?.LogError($"[ALLOCATION] Error: {ex.Message}");
                    response.Result = "fail";
                    response.ErrorMessage = $"Error allocating payment: {ex.Message}";
                    return response;
                }
            }
        }

        /// <summary>
        /// Update payment allocation
        /// </summary>
        public async Task<APIResponse> UpdatePaymentAllocation(
            string companyId, long allocationId, decimal newAmount,
            string updatedBy, string ipAddress)
        {
            APIResponse response = new APIResponse();

            try
            {
                var allocation = await _context.TblPaymentAllocations
                    .FirstOrDefaultAsync(a => a.AllocationId == allocationId && a.CompanyId == companyId);

                if (allocation == null)
                {
                    response.Result = "fail";
                    response.ErrorMessage = "Allocation not found";
                    return response;
                }

                var oldAmount = allocation.AllocatedAmount;
                allocation.AllocatedAmount = newAmount;

                // Update invoice outstanding
                var invoice = await _context.TblCustomerLedgers
                    .FirstOrDefaultAsync(l => l.ReferenceNumber == allocation.InvoiceNumber && l.CompanyId == companyId);

                if (invoice != null)
                {
                    invoice.OutstandingAmount += (oldAmount - newAmount); // Adjust by difference
                }

                await _context.SaveChangesAsync();

                response.Result = "pass";
                response.ErrorMessage = "Allocation updated successfully";
                return response;
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[ALLOCATION] Error updating: {ex.Message}");
                response.Result = "fail";
                response.ErrorMessage = $"Error updating allocation: {ex.Message}";
                return response;
            }
        }

        /// <summary>
        /// Get payment detail with allocations
        /// </summary>
        public async Task<PaymentDetailDTO> GetPaymentDetail(string companyId, string paymentNumber)
        {
            try
            {
                var payment = await _context.TblCustomerPayments
                    .FirstOrDefaultAsync(p => p.CompanyId == companyId && p.PaymentNumber == paymentNumber);

                if (payment == null)
                    return null!;

                var allocations = await _context.TblPaymentAllocations
                    .Where(a => a.PaymentNumber == paymentNumber && a.CompanyId == companyId)
                    .ToListAsync();

                var allocationDTOs = new List<PaymentAllocationDTO>();
                foreach (var allocation in allocations)
                {
                    var invoice = await _context.TblCustomerLedgers
                        .FirstOrDefaultAsync(l => l.ReferenceNumber == allocation.InvoiceNumber && l.CompanyId == companyId);

                    allocationDTOs.Add(new PaymentAllocationDTO
                    {
                        InvoiceNumber = allocation.InvoiceNumber,
                        AllocatedAmount = allocation.AllocatedAmount,
                        OriginalInvoiceAmount = invoice?.DebitAmount ?? 0,
                        InvoiceBalance = invoice?.OutstandingAmount ?? 0
                    });
                }

                return new PaymentDetailDTO
                {
                    PaymentNumber = paymentNumber,
                    Amount = payment.PaymentAmount,
                    ReceiptDate = payment.ReceiptDate,
                    PaymentMethod = payment.PaymentMethod,
                    Status = payment.Status,
                    AllocatedAmount = payment.AllocatedAmount,
                    UnallocatedAmount = payment.UnallocatedAmount,
                    Allocations = allocationDTOs
                };
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[PAYMENT] Error getting detail: {ex.Message}");
                return null!;
            }
        }

        /// <summary>
        /// Get comprehensive payment details with company and customer names (joined query)
        /// </summary>
        public async Task<PaymentComprehensiveDetailDTO> GetPaymentComprehensiveDetail(
            string companyId, string customerId, string paymentNumber)
        {
            try
            {
                _logger?.LogInformation($"[PAYMENT] Getting comprehensive details for payment {paymentNumber}");

                // Join payment with customer and company details
                var payment = await _context.TblCustomerPayments
                    .Where(p => p.CompanyId == companyId && p.PaymentNumber == paymentNumber && p.CustomerId == customerId)
                    .Select(p => new PaymentComprehensiveDetailDTO
                    {
                        PaymentId = p.PaymentId,
                        PaymentNumber = p.PaymentNumber,
                        CompanyId = p.CompanyId,
                        CompanyName = _context.TblCompaniesImproved
                            .Where(c => c.CompanyId == p.CompanyId)
                            .Select(c => c.Name)
                            .FirstOrDefault(),
                        CustomerId = p.CustomerId,
                        CustomerName = _context.TblCustomers
                            .Where(c => c.CompanyId == p.CompanyId && c.UniqueKeyID == p.CustomerId)
                            .Select(c => c.Name)
                            .FirstOrDefault(),
                        PaymentAmount = p.PaymentAmount,
                        AllocatedAmount = p.AllocatedAmount,
                        UnallocatedAmount = p.UnallocatedAmount,
                        ReceiptDate = p.ReceiptDate,
                        PaymentMethod = p.PaymentMethod,
                        ChequeNumber = p.ChequeNumber,
                        ChequeBank = p.ChequeBank,
                        ChequeBranch = p.ChequeBranch,
                        ChequeDate = p.ChequeDate,
                        TransactionId = p.TransactionId,
                        TransactionDate = p.TransactionDate ?? DateTime.MinValue,
                        Status = p.Status,
                        Notes = p.Notes,
                        IsActive = p.IsActive ?? true,
                        CreateDate = p.CreateDate ?? DateTime.UtcNow,
                        CreateBy = p.CreateBy,
                        UpdateDate = p.UpdateDate,
                        UpdateBy = p.UpdateBy
                    })
                    .FirstOrDefaultAsync();

                if (payment == null)
                {
                    _logger?.LogWarning($"[PAYMENT] Payment not found: {paymentNumber}");
                    return null!;
                }

                // Get allocations with invoice details
                var allocations = await _context.TblPaymentAllocations
                    .Where(a => a.PaymentNumber == paymentNumber && a.CompanyId == companyId)
                    .Select(a => new PaymentComprehensiveAllocationDTO
                    {
                        AllocationId = a.AllocationId,
                        InvoiceNumber = a.InvoiceNumber,
                        AllocatedAmount = a.AllocatedAmount,
                        OriginalInvoiceAmount = _context.TblCustomerLedgers
                            .Where(l => l.ReferenceNumber == a.InvoiceNumber && l.CompanyId == companyId && l.ReferenceType == "INVOICE")
                            .Select(l => l.DebitAmount)
                            .FirstOrDefault(),
                        InvoiceBalance = _context.TblCustomerLedgers
                            .Where(l => l.ReferenceNumber == a.InvoiceNumber && l.CompanyId == companyId && l.ReferenceType == "INVOICE")
                            .Select(l => l.OutstandingAmount)
                            .FirstOrDefault(),
                        InvoiceDate = _context.TblCustomerLedgers
                            .Where(l => l.ReferenceNumber == a.InvoiceNumber && l.CompanyId == companyId && l.ReferenceType == "INVOICE")
                            .Select(l => l.ReferenceDate)
                            .FirstOrDefault(),
                        DueDate = _context.TblCustomerLedgers
                            .Where(l => l.ReferenceNumber == a.InvoiceNumber && l.CompanyId == companyId && l.ReferenceType == "INVOICE")
                            .Select(l => l.OriginalDueDate)
                            .FirstOrDefault()
                    })
                    .ToListAsync();

                payment.Allocations = allocations;

                _logger?.LogInformation($"[PAYMENT] ✅ Comprehensive details retrieved: {paymentNumber}, {allocations.Count} allocations");
                return payment;
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[PAYMENT] Error getting comprehensive detail: {ex.Message}\n{ex.StackTrace}");
                return null!;
            }
        }

        /// <summary>
        /// Get all payments for a company exclusively by company ID with joined details
        /// </summary>
        public async Task<List<PaymentComprehensiveDetailDTO>> GetPaymentsByCompanyId(string companyId)
        {
            try
            {
                _logger?.LogInformation($"[PAYMENT] Getting all payments for company: {companyId}");

                var payments = await _context.TblCustomerPayments
                    .Where(p => p.CompanyId == companyId)
                    .Select(p => new PaymentComprehensiveDetailDTO
                    {
                        PaymentId = p.PaymentId,
                        PaymentNumber = p.PaymentNumber,
                        CompanyId = p.CompanyId,
                        CompanyName = _context.TblCompaniesImproved
                            .Where(c => c.CompanyId == p.CompanyId)
                            .Select(c => c.Name)
                            .FirstOrDefault(),
                        CustomerId = p.CustomerId,
                        CustomerName = _context.TblCustomers
                            .Where(c => c.CompanyId == p.CompanyId && c.UniqueKeyID == p.CustomerId)
                            .Select(c => c.Name)
                            .FirstOrDefault(),
                        PaymentAmount = p.PaymentAmount,
                        AllocatedAmount = p.AllocatedAmount,
                        UnallocatedAmount = p.UnallocatedAmount,
                        ReceiptDate = p.ReceiptDate,
                        PaymentMethod = p.PaymentMethod,
                        ChequeNumber = p.ChequeNumber,
                        ChequeBank = p.ChequeBank,
                        ChequeBranch = p.ChequeBranch,
                        ChequeDate = p.ChequeDate,
                        TransactionId = p.TransactionId,
                        TransactionDate = p.TransactionDate,
                        Status = p.Status,
                        Notes = p.Notes,
                        IsActive = p.IsActive ?? true,
                        CreateDate = p.CreateDate,
                        CreateBy = p.CreateBy,
                        UpdateDate = p.UpdateDate,
                        UpdateBy = p.UpdateBy
                    })
                    .ToListAsync();

                // Handle null datetime values on client-side
                payments.ForEach(payment =>
                {
                    if (payment.TransactionDate == null || payment.TransactionDate == DateTime.MinValue)
                        payment.TransactionDate = DateTime.MinValue;
                    if (payment.CreateDate == null)
                        payment.CreateDate = DateTime.UtcNow;
                });

                _logger?.LogInformation($"[PAYMENT] ✅ Retrieved {payments.Count} payments for company {companyId}");
                return payments;
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[PAYMENT] Error getting payments by company: {ex.Message}");
                return new List<PaymentComprehensiveDetailDTO>();
            }
        }

        /// <summary>
        /// Get all payments for a customer exclusively by customer ID with joined details
        /// </summary>
        public async Task<List<PaymentComprehensiveDetailDTO>> GetPaymentsByCustomerId(
            string companyId, string customerId)
        {
            try
            {
                _logger?.LogInformation($"[PAYMENT] Getting all payments for customer: {customerId} in company: {companyId}");

                var payments = await _context.TblCustomerPayments
                    .Where(p => p.CompanyId == companyId && p.CustomerId == customerId)
                    .Select(p => new PaymentComprehensiveDetailDTO
                    {
                        PaymentId = p.PaymentId,
                        PaymentNumber = p.PaymentNumber,
                        CompanyId = p.CompanyId,
                        CompanyName = _context.TblCompaniesImproved
                            .Where(c => c.CompanyId == p.CompanyId)
                            .Select(c => c.Name)
                            .FirstOrDefault(),
                        CustomerId = p.CustomerId,
                        CustomerName = _context.TblCustomers
                            .Where(c => c.CompanyId == p.CompanyId && c.UniqueKeyID == p.CustomerId)
                            .Select(c => c.Name)
                            .FirstOrDefault(),
                        PaymentAmount = p.PaymentAmount,
                        AllocatedAmount = p.AllocatedAmount,
                        UnallocatedAmount = p.UnallocatedAmount,
                        ReceiptDate = p.ReceiptDate,
                        PaymentMethod = p.PaymentMethod,
                        ChequeNumber = p.ChequeNumber,
                        ChequeBank = p.ChequeBank,
                        ChequeBranch = p.ChequeBranch,
                        ChequeDate = p.ChequeDate,
                        TransactionId = p.TransactionId,
                        TransactionDate = p.TransactionDate,
                        Status = p.Status,
                        Notes = p.Notes,
                        IsActive = p.IsActive ?? true,
                        CreateDate = p.CreateDate,
                        CreateBy = p.CreateBy,
                        UpdateDate = p.UpdateDate,
                        UpdateBy = p.UpdateBy
                    })
                    .ToListAsync();

                // Handle null datetime values on client-side
                payments.ForEach(payment =>
                {
                    if (payment.TransactionDate == null || payment.TransactionDate == DateTime.MinValue)
                        payment.TransactionDate = DateTime.MinValue;
                    if (payment.CreateDate == null)
                        payment.CreateDate = DateTime.UtcNow;
                });

                _logger?.LogInformation($"[PAYMENT] ✅ Retrieved {payments.Count} payments for customer {customerId}");
                return payments;
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[PAYMENT] Error getting payments by customer: {ex.Message}");
                return new List<PaymentComprehensiveDetailDTO>();
            }
        }

        /// <summary>
        /// Get payment details exclusively by payment number with joined details
        /// </summary>
        public async Task<PaymentComprehensiveDetailDTO> GetPaymentByPaymentNumber(
            string companyId, string paymentNumber)
        {
            try
            {
                _logger?.LogInformation($"[PAYMENT] Getting payment by payment number: {paymentNumber}");

                var payment = await _context.TblCustomerPayments
                    .Where(p => p.CompanyId == companyId && p.PaymentNumber == paymentNumber)
                    .Select(p => new PaymentComprehensiveDetailDTO
                    {
                        PaymentId = p.PaymentId,
                        PaymentNumber = p.PaymentNumber,
                        CompanyId = p.CompanyId,
                        CompanyName = _context.TblCompaniesImproved
                            .Where(c => c.CompanyId == p.CompanyId)
                            .Select(c => c.Name)
                            .FirstOrDefault(),
                        CustomerId = p.CustomerId,
                        CustomerName = _context.TblCustomers
                            .Where(c => c.CompanyId == p.CompanyId && c.UniqueKeyID == p.CustomerId)
                            .Select(c => c.Name)
                            .FirstOrDefault(),
                        PaymentAmount = p.PaymentAmount,
                        AllocatedAmount = p.AllocatedAmount,
                        UnallocatedAmount = p.UnallocatedAmount,
                        ReceiptDate = p.ReceiptDate,
                        PaymentMethod = p.PaymentMethod,
                        ChequeNumber = p.ChequeNumber,
                        ChequeBank = p.ChequeBank,
                        ChequeBranch = p.ChequeBranch,
                        ChequeDate = p.ChequeDate,
                        TransactionId = p.TransactionId,
                        TransactionDate = p.TransactionDate,
                        Status = p.Status,
                        Notes = p.Notes,
                        IsActive = p.IsActive ?? true,
                        CreateDate = p.CreateDate,
                        CreateBy = p.CreateBy,
                        UpdateDate = p.UpdateDate,
                        UpdateBy = p.UpdateBy
                    })
                    .FirstOrDefaultAsync();

                if (payment == null)
                {
                    _logger?.LogWarning($"[PAYMENT] Payment not found: {paymentNumber}");
                    return null!;
                }



                // Get allocations with invoice details
                var allocations = await _context.TblPaymentAllocations
                    .Where(a => a.PaymentNumber == paymentNumber && a.CompanyId == companyId)
                    .Select(a => new PaymentComprehensiveAllocationDTO
                    {
                        AllocationId = a.AllocationId,
                        InvoiceNumber = a.InvoiceNumber,
                        AllocatedAmount = a.AllocatedAmount,
                        OriginalInvoiceAmount = _context.TblCustomerLedgers
                            .Where(l => l.ReferenceNumber == a.InvoiceNumber && l.CompanyId == companyId && l.ReferenceType == "INVOICE")
                            .Select(l => l.DebitAmount)
                            .FirstOrDefault(),
                        InvoiceBalance = _context.TblCustomerLedgers
                            .Where(l => l.ReferenceNumber == a.InvoiceNumber && l.CompanyId == companyId && l.ReferenceType == "INVOICE")
                            .Select(l => l.OutstandingAmount)
                            .FirstOrDefault(),
                        InvoiceDate = _context.TblCustomerLedgers
                            .Where(l => l.ReferenceNumber == a.InvoiceNumber && l.CompanyId == companyId && l.ReferenceType == "INVOICE")
                            .Select(l => l.ReferenceDate)
                            .FirstOrDefault(),
                        DueDate = _context.TblCustomerLedgers
                            .Where(l => l.ReferenceNumber == a.InvoiceNumber && l.CompanyId == companyId && l.ReferenceType == "INVOICE")
                            .Select(l => l.OriginalDueDate)
                            .FirstOrDefault()
                    })
                    .ToListAsync();

                payment.Allocations = allocations;

                _logger?.LogInformation($"[PAYMENT] ✅ Payment retrieved: {paymentNumber}, {allocations.Count} allocations");
                return payment;
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[PAYMENT] Error getting payment by payment number: {ex.Message}");
                return null!;
            }
        }

        /// <summary>
        /// Get unallocated payments for customer
        /// </summary>
        public async Task<List<UnallocatedPaymentDTO>> GetUnallocatedPayments(
            string companyId, string customerId)
        {
            try
            {
                var payments = await _context.TblCustomerPayments
                    .Where(p => p.CompanyId == companyId && p.CustomerId == customerId 
                        && (p.Status == "PENDING" || p.Status == "PARTIALLY_ALLOCATED") && p.IsActive == true)
                    .OrderByDescending(p => p.ReceiptDate)
                    .ToListAsync();

                return payments.Select(p => new UnallocatedPaymentDTO
                {
                    PaymentNumber = p.PaymentNumber,
                    PaymentAmount = p.PaymentAmount,
                    ReceiptDate = p.ReceiptDate,
                    UnallocatedAmount = p.UnallocatedAmount,
                    PaymentMethod = p.PaymentMethod
                }).ToList();
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[PAYMENT] Error getting unallocated: {ex.Message}");
                return new List<UnallocatedPaymentDTO>();
            }
        }

        #endregion

        #region RECONCILIATION & ANALYTICS

        /// <summary>
        /// Mark payment as fully reconciled
        /// </summary>
        public async Task<APIResponse> ReconcilePayment(
            string companyId, string paymentNumber, string reconciledBy, string ipAddress)
        {
            APIResponse response = new APIResponse();

            try
            {
                var payment = await _context.TblCustomerPayments
                    .FirstOrDefaultAsync(p => p.CompanyId == companyId && p.PaymentNumber == paymentNumber);

                if (payment == null)
                {
                    response.Result = "fail";
                    response.ErrorMessage = "Payment not found";
                    return response;
                }

                // Update payment ledger entry
                var paymentLedger = await _context.TblCustomerLedgers
                    .FirstOrDefaultAsync(l => l.ReferenceNumber == paymentNumber && l.ReferenceType == "PAYMENT");

                if (paymentLedger != null)
                {
                    paymentLedger.IsReconciled = true;
                    paymentLedger.ReconciledBy = reconciledBy;
                    paymentLedger.ReconciledDate = DateTime.UtcNow;
                }

                await _context.SaveChangesAsync();

                _logger?.LogInformation($"[RECONCILE] Payment {paymentNumber} reconciled");

                response.Result = "pass";
                response.ErrorMessage = "Payment reconciled successfully";
                return response;
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[RECONCILE] Error: {ex.Message}");
                response.Result = "fail";
                response.ErrorMessage = $"Error reconciling payment: {ex.Message}";
                return response;
            }
        }

        /// <summary>
        /// Get DSO (Days Sales Outstanding) analysis
        /// </summary>
        public async Task<DSOAnalysisDTO> GetDSOAnalysis(string companyId)
        {
            try
            {
                _logger?.LogInformation("[DSO] Calculating DSO analysis");

                // Get all outstanding invoices
                var invoices = await _context.TblCustomerLedgers
                    .Where(l => l.CompanyId == companyId && l.ReferenceType == "INVOICE" 
                        && l.IsActive == true && l.OutstandingAmount > 0)
                    .ToListAsync();

                if (invoices.Count == 0)
                {
                    return new DSOAnalysisDTO { AverageDaysToCollect = 0 };
                }

                var avgDaysOverdue = (int)invoices.Average(i => i.DaysOverdue);
                var avgOutstanding = invoices.Sum(i => i.OutstandingAmount) / invoices.Count;

                var highRiskCustomers = await _context.TblCustomerOutstandings
                    .Where(o => o.CompanyId == companyId && o.Overdue_90Plus > 0)
                    .CountAsync();

                var highRiskAmount = await _context.TblCustomerOutstandings
                    .Where(o => o.CompanyId == companyId)
                    .SumAsync(o => o.Overdue_90Plus);

                return new DSOAnalysisDTO
                {
                    AverageDaysToCollect = avgDaysOverdue,
                    AverageOutstanding = avgOutstanding,
                    HighRiskCustomers = highRiskCustomers,
                    HighRiskAmount = highRiskAmount,
                    CustomerMetrics = new List<CustomerCollectionMetric>()
                };
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[DSO] Error: {ex.Message}");
                return new DSOAnalysisDTO();
            }
        }

        /// <summary>
        /// Get customer health score based on payment history
        /// </summary>
        public async Task<HealthScoreDTO> GetCustomerHealthScore(string companyId, string customerId)
        {
            try
            {
                var outstanding = await _context.TblCustomerOutstandings
                    .FirstOrDefaultAsync(o => o.CompanyId == companyId && o.CustomerId == customerId);

                if (outstanding == null)
                {
                    return new HealthScoreDTO { Score = 100, Rating = "Excellent", Recommendation = "New customer" };
                }

                int score = 100;
                string rating = "Excellent";
                string recommendation = "Maintain relationship";

                // Deduct points based on ageing
                if (outstanding.Current_0_30 > 0) score -= 5;
                if (outstanding.Overdue_31_60 > 0) { score -= 20; rating = "Good"; }
                if (outstanding.Overdue_61_90 > 0) { score -= 35; rating = "Fair"; }
                if (outstanding.Overdue_90Plus > 0) { score -= 50; rating = "Poor"; }

                // Set final rating based on score
                rating = score switch
                {
                    >= 85 => "Excellent",
                    >= 70 => "Good",
                    >= 50 => "Fair",
                    >= 25 => "Poor",
                    _ => "Critical"
                };

                recommendation = rating switch
                {
                    "Excellent" => "Maintain relationship, consider increasing credit limit",
                    "Good" => "Monitor payment pattern",
                    "Fair" => "Send payment reminder",
                    "Poor" => "Escalate to collection",
                    _ => "Urgent action required - risk of non-payment"
                };

                return new HealthScoreDTO
                {
                    Score = Math.Max(0, score),
                    Rating = rating,
                    Recommendation = recommendation
                };
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[HEALTH] Error: {ex.Message}");
                return new HealthScoreDTO { Score = 0, Rating = "Unknown" };
            }
        }

        /// <summary>
        /// Get distinct invoice numbers for a company (used by UI dropdowns)
        /// </summary>
        public async Task<List<string>> GetCompanyInvoiceNumbers(string companyId)
        {
            try
            {
                var invoices = await _context.TblCustomerLedgers
                    .Where(l => l.CompanyId == companyId && l.ReferenceType == "INVOICE" && l.IsActive == true)
                    .OrderByDescending(l => l.ReferenceDate)
                    .Select(l => l.ReferenceNumber!)
                    .Where(r => !string.IsNullOrEmpty(r))
                    .Distinct()
                    .Take(1000)
                    .ToListAsync();

                return invoices ?? new List<string>();
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[LEDGER] Error fetching invoice numbers: {ex.Message}");
                return new List<string>();
            }
        }

        #endregion

        #region EXPORTS

        /// <summary>
        /// Export customer statement as PDF
        /// Basic implementation - can be enhanced with a PDF library
        /// </summary>
        public async Task<byte[]> ExportCustomerStatementPDF(string companyId, string customerId)
        {
            // TODO: Implement PDF generation using iTextSharp or similar
            // Placeholder for now
            return System.Text.Encoding.UTF8.GetBytes("Statement PDF - Not yet implemented");
        }

        /// <summary>
        /// Export ageing report as Excel
        /// Basic implementation - can be enhanced with a library like EPPlus
        /// </summary>
        public async Task<byte[]> ExportAgeingReportExcel(string companyId, bool isSuperAdmin)
        {
            // TODO: Implement Excel generation using EPPlus or similar
            // Placeholder for now
            return System.Text.Encoding.UTF8.GetBytes("Ageing Report Excel - Not yet implemented");
        }

        #endregion

        #region MAINTENANCE OPERATIONS

        /// <summary>
        /// Update ageing buckets (run daily via scheduled task)
        /// </summary>
        public async Task<APIResponse> UpdateAgeingBuckets(string companyId)
        {
            APIResponse response = new APIResponse();

            try
            {
                _logger?.LogInformation("[MAINTENANCE] Updating ageing buckets");

                var ledgers = await _context.TblCustomerLedgers
                    .Where(l => l.CompanyId == companyId && l.IsActive == true && l.OutstandingAmount > 0)
                    .ToListAsync();

                int updated = 0;
                foreach (var ledger in ledgers)
                {
                    int daysOverdue = (DateTime.UtcNow - ledger.OriginalDueDate).Days;
                    ledger.DaysOverdue = daysOverdue;

                    string newBucket = daysOverdue switch
                    {
                        <= 30 => "0-30",
                        <= 60 => "31-60",
                        <= 90 => "61-90",
                        _ => "90+"
                    };

                    if (ledger.AgeingBucket != newBucket)
                    {
                        ledger.AgeingBucket = newBucket;
                        updated++;
                    }
                }

                if (updated > 0)
                {
                    await _context.SaveChangesAsync();
                }

                _logger?.LogInformation($"[MAINTENANCE] Updated {updated} ledger records");

                response.Result = "pass";
                response.ErrorMessage = $"Ageing buckets updated: {updated} records";
                return response;
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[MAINTENANCE] Error updating buckets: {ex.Message}");
                response.Result = "fail";
                response.ErrorMessage = $"Error: {ex.Message}";
                return response;
            }
        }

        /// <summary>
        /// Refresh outstanding summary table (denormalized for fast queries)
        /// </summary>
        public async Task<APIResponse> RefreshOutstandingSummary(string companyId)
        {
            APIResponse response = new APIResponse();

            try
            {
                _logger?.LogInformation("[MAINTENANCE] Refreshing outstanding summary");

                // Get all active ledger entries (including fully paid ones)
                var allLedgerEntries = await _context.TblCustomerLedgers
                    .Where(l => l.CompanyId == companyId && l.IsActive == true)
                    .ToListAsync();

                // Group by customer
                var customerGroups = allLedgerEntries
                    .GroupBy(l => new { l.CompanyId, l.CustomerId })
                    .Select(g => new
                    {
                        g.Key.CompanyId,
                        g.Key.CustomerId,
                        // Amount calculations - sum all invoices and payments
                        TotalInvoiced = g.Where(x => x.ReferenceType == "INVOICE").Sum(x => x.DebitAmount),
                        TotalPaid = g.Where(x => x.ReferenceType == "PAYMENT").Sum(x => x.CreditAmount),
                        // Credit notes reduce receivables; cash refunds settle customer credit.
                        TotalOutstanding = g.Where(x => x.ReferenceType == "INVOICE").Sum(x => x.DebitAmount) 
                                         - g.Where(x => x.ReferenceType == "PAYMENT" || x.ReferenceType == "RETURN").Sum(x => x.CreditAmount)
                                         + g.Where(x => x.ReferenceType == "REFUND").Sum(x => x.DebitAmount),
                        // Ageing buckets from current outstanding amounts
                        Current_0_30 = g.Where(x => x.AgeingBucket == "0-30" && x.OutstandingAmount > 0).Sum(x => x.OutstandingAmount),
                        Overdue_31_60 = g.Where(x => x.AgeingBucket == "31-60" && x.OutstandingAmount > 0).Sum(x => x.OutstandingAmount),
                        Overdue_61_90 = g.Where(x => x.AgeingBucket == "61-90" && x.OutstandingAmount > 0).Sum(x => x.OutstandingAmount),
                        Overdue_90Plus = g.Where(x => x.AgeingBucket == "90+" && x.OutstandingAmount > 0).Sum(x => x.OutstandingAmount),
                        // Metrics
                        LastTransactionDate = g.Max(x => x.ReferenceDate),
                        LastPaymentDate = g.Where(x => x.ReferenceType == "PAYMENT").Max(x => (DateTime?)x.ReferenceDate),
                        // Highest outstanding - max of all outstanding amounts
                        HighestOutstanding = g.Where(x => x.OutstandingAmount > 0).Max(x => (decimal?)x.OutstandingAmount) ?? 0,
                        // Average days for invoices
                        Invoices = g.Where(x => x.ReferenceType == "INVOICE").ToList()
                    })
                    .ToList();

                int updated = 0;
                foreach (var item in customerGroups)
                {
                    var existing = await _context.TblCustomerOutstandings
                        .FirstOrDefaultAsync(o => o.CompanyId == item.CompanyId && o.CustomerId == item.CustomerId);

                    // Calculate average days to pay
                    int averageDaysToPay = 0;
                    if (item.Invoices.Count > 0)
                    {
                        // Get all payments for this customer
                        var customerPayments = allLedgerEntries
                            .Where(l => l.CompanyId == item.CompanyId && l.CustomerId == item.CustomerId 
                                && l.ReferenceType == "PAYMENT")
                            .OrderBy(x => x.ReferenceDate)
                            .ToList();

                        if (customerPayments.Count > 0)
                        {
                            // Calculate average days between invoice dates and last payment date
                            var daysList = item.Invoices.Select(inv => 
                            {
                                var lastPayment = customerPayments.LastOrDefault();
                                if (lastPayment != null)
                                {
                                    var days = (int)(lastPayment.ReferenceDate - inv.ReferenceDate).TotalDays;
                                    return days >= 0 ? days : 0;
                                }
                                return 0;
                            }).ToList();

                            if (daysList.Count > 0)
                                averageDaysToPay = (int)daysList.Average();
                        }
                    }

                    if (existing == null)
                    {
                        var newRecord = new TblCustomerOutstanding
                        {
                            CompanyId = item.CompanyId,
                            CustomerId = item.CustomerId,
                            TotalInvoiced = item.TotalInvoiced,
                            TotalPaid = item.TotalPaid,
                            OutstandingAmount = item.TotalOutstanding > 0 ? item.TotalOutstanding : 0,
                            Current_0_30 = item.Current_0_30,
                            Overdue_31_60 = item.Overdue_31_60,
                            Overdue_61_90 = item.Overdue_61_90,
                            Overdue_90Plus = item.Overdue_90Plus,
                            LastTransactionDate = item.LastTransactionDate,
                            LastPaymentDate = item.LastPaymentDate,
                            HighestOutstanding = item.HighestOutstanding,
                            AverageDaysToPay = averageDaysToPay,
                            UpdateDate = DateTime.UtcNow
                        };
                        _context.TblCustomerOutstandings.Add(newRecord);
                        _logger?.LogInformation($"[MAINTENANCE] Created outstanding record for {item.CustomerId}");
                    }
                    else
                    {
                        existing.TotalInvoiced = item.TotalInvoiced;
                        existing.TotalPaid = item.TotalPaid;
                        existing.OutstandingAmount = item.TotalOutstanding > 0 ? item.TotalOutstanding : 0;
                        existing.Current_0_30 = item.Current_0_30;
                        existing.Overdue_31_60 = item.Overdue_31_60;
                        existing.Overdue_61_90 = item.Overdue_61_90;
                        existing.Overdue_90Plus = item.Overdue_90Plus;
                        existing.LastTransactionDate = item.LastTransactionDate;
                        existing.LastPaymentDate = item.LastPaymentDate;
                        existing.HighestOutstanding = item.HighestOutstanding;
                        existing.AverageDaysToPay = averageDaysToPay;
                        existing.UpdateDate = DateTime.UtcNow;
                        _logger?.LogInformation($"[MAINTENANCE] Updated outstanding record for {item.CustomerId}");
                    }
                    updated++;
                }

                if (updated > 0)
                {
                    await _context.SaveChangesAsync();
                }

                _logger?.LogInformation($"[MAINTENANCE] Outstanding summary refreshed: {updated} records");

                response.Result = "pass";
                response.ErrorMessage = $"Summary refreshed: {updated} records updated";
                return response;
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[MAINTENANCE] Error refreshing summary: {ex.Message}");
                response.Result = "fail";
                response.ErrorMessage = $"Error: {ex.Message}";
                return response;
            }
        }

        /// <summary>
        /// Create ageing snapshot for historical analysis
        /// </summary>
        public async Task<APIResponse> CreateAgeingSnapshot(string companyId, string createdBy)
        {
            APIResponse response = new APIResponse();

            try
            {
                _logger?.LogInformation("[SNAPSHOT] Creating ageing snapshot");

                var outstandings = await _context.TblCustomerOutstandings
                    .Where(o => o.CompanyId == companyId && o.OutstandingAmount > 0)
                    .ToListAsync();

                foreach (var outstanding in outstandings)
                {
                    var snapshot = new TblAgeingSnapshot
                    {
                        CompanyId = companyId,
                        CustomerId = outstanding.CustomerId,
                        SnapshotDate = DateTime.UtcNow,
                        TotalCurrent_0_30 = outstanding.Current_0_30,
                        TotalOverdue_31_60 = outstanding.Overdue_31_60,
                        TotalOverdue_61_90 = outstanding.Overdue_61_90,
                        TotalOverdue_90Plus = outstanding.Overdue_90Plus,
                        GrandTotal = outstanding.OutstandingAmount,
                        // Truncate CreatedBy to match DB column max length (20)
                        CreatedBy = string.IsNullOrWhiteSpace(createdBy) ? null : (createdBy.Length > 20 ? createdBy.Substring(0, 20) : createdBy)
                    };
                    _context.TblAgeingSnapshots.Add(snapshot);
                }

                await _context.SaveChangesAsync();

                _logger?.LogInformation($"[SNAPSHOT] Snapshots created for {outstandings.Count} customers");

                response.Result = "pass";
                response.ErrorMessage = $"Snapshots created for {outstandings.Count} customers";
                return response;
            }
            catch (Exception ex)
            {
                // Log inner exception details when available (EF core wraps SQL errors)
                var inner = ex.InnerException?.Message;
                _logger?.LogError(ex, "[SNAPSHOT] Error creating ageing snapshot. Inner: {inner}", inner);
                response.Result = "fail";
                response.ErrorMessage = inner != null ? $"Error: {inner}" : $"Error: {ex.Message}";
                return response;
            }
        }

        #endregion

        #region HELPER METHODS

        /// <summary>
        /// Calculate outstanding from ledger (if summary doesn't exist)
        /// </summary>
        private async Task<OutstandingBalanceDTO> CalculateOutstandingFromLedger(
            string companyId, string customerId, TblCustomer customer)
        {
            var ledgers = await _context.TblCustomerLedgers
                .Where(l => l.CompanyId == companyId && l.CustomerId == customerId && l.IsActive == true)
                .ToListAsync();

            var invoices = ledgers.Where(l => l.ReferenceType == "INVOICE").Sum(l => l.DebitAmount);
            var payments = ledgers.Where(l => l.ReferenceType == "PAYMENT").Sum(l => l.CreditAmount);
            var outstanding = invoices - payments;

            return new OutstandingBalanceDTO
            {
                CustomerId = customerId,
                CustomerName = customer.Name ?? customerId,
                CustomerCompanyName = customer.customer_company,
                MobileNo = customer.MobileNo,
                EmailId = customer.Email,
                TotalInvoiced = invoices,
                OutstandingAmount = outstanding,
                TotalPaid = payments,
                Current_0_30 = 0,
                Overdue_31_60 = 0,
                Overdue_61_90 = 0,
                Overdue_90_Plus = 0,
                LastTransactionDate = null,
                LastPaymentDate = null,
                HighestOutstanding = 0,
                AverageDaysToPay = 0
            };
        }

        /// <summary>
        /// Get list of outstanding invoices
        /// </summary>
        private async Task<List<OutstandingInvoiceDTO>> GetOutstandingInvoices(
            string companyId, string customerId)
        {
            var invoices = await _context.TblCustomerLedgers
                .Where(l => l.CompanyId == companyId && l.CustomerId == customerId 
                    && l.ReferenceType == "INVOICE" && l.IsActive == true && l.OutstandingAmount > 0)
                .OrderByDescending(l => l.ReferenceDate)
                .ToListAsync();

            return invoices.Select(inv => new OutstandingInvoiceDTO
            {
                InvoiceNumber = inv.ReferenceNumber,
                InvoiceDate = inv.ReferenceDate,
                DueDate = inv.OriginalDueDate,
                OriginalAmount = inv.DebitAmount,
                AmountPaid = inv.DebitAmount - inv.OutstandingAmount,
                Outstanding = inv.OutstandingAmount,
                DaysOverdue = inv.DaysOverdue,
                AgeingBucket = inv.AgeingBucket
            }).ToList();
        }

        /// <summary>
        /// Calculate health score based on ageing
        /// </summary>
        private HealthScoreDTO CalculateHealthScore(
            decimal current_0_30, decimal overdue_31_60, 
            decimal overdue_61_90, decimal overdue_90_plus, decimal grandTotal)
        {
            if (grandTotal == 0)
            {
                return new HealthScoreDTO { Score = 100, Rating = "Excellent", Recommendation = "No outstanding" };
            }

            int score = 100;

            if (current_0_30 > 0 && overdue_31_60 == 0 && overdue_61_90 == 0 && overdue_90_plus == 0)
            {
                score = 95; // Only current dues
            }
            else if (overdue_31_60 > 0)
            {
                score -= 20;
            }

            if (overdue_61_90 > 0)
            {
                score -= 35;
            }

            if (overdue_90_plus > 0)
            {
                score -= 50;
            }

            string rating = score switch
            {
                >= 85 => "Excellent",
                >= 70 => "Good",
                >= 50 => "Fair",
                >= 25 => "Poor",
                _ => "Critical"
            };

            string recommendation = rating switch
            {
                "Excellent" => "Maintain relationship",
                "Good" => "Monitor payment pattern",
                "Fair" => "Send payment reminder",
                "Poor" => "Escalate to collection",
                _ => "Urgent action required"
            };

            return new HealthScoreDTO
            {
                Score = Math.Max(0, score),
                Rating = rating,
                Recommendation = recommendation
            };
        }

        /// <summary>
        /// Generate unique payment number
        /// </summary>
        private async Task<string> GeneratePaymentNumber(string companyId)
        {
            var lastPayment = await _context.TblCustomerPayments
                .Where(p => p.CompanyId == companyId && p.PaymentNumber != null && p.PaymentNumber.StartsWith("REC-"))
                .OrderByDescending(p => p.PaymentId)
                .FirstOrDefaultAsync();

            int nextNumber = 1;
            if (lastPayment != null)
            {
                var parts = (lastPayment.PaymentNumber ?? "").Split('-');
                if (parts.Length > 0 && int.TryParse(parts[parts.Length - 1], out int lastNum))
                {
                    nextNumber = lastNum + 1;
                }
            }

            return $"REC-{DateTime.UtcNow:yyyyMMdd}-{nextNumber:D5}";
        }

        /// <summary>
        /// Generate unique adjustment number
        /// </summary>
        private async Task<string> GenerateAdjustmentNumber(string companyId, string adjustmentType)
        {
            var prefix = adjustmentType switch
            {
                "CREDIT_NOTE" => "CN",
                "DEBIT_NOTE" => "DN",
                "WRITE_OFF" => "WO",
                _ => "ADJ"
            };

            var lastAdjustment = await _context.TblCustomerLedgers
                .Where(l => l.CompanyId == companyId && l.ReferenceNumber != null && l.ReferenceNumber.StartsWith(prefix))
                .OrderByDescending(l => l.LedgerId)
                .FirstOrDefaultAsync();

            int nextNumber = 1;
            if (lastAdjustment != null)
            {
                var parts = (lastAdjustment.ReferenceNumber ?? "").Split('-');
                if (int.TryParse(parts[parts.Length - 1], out int lastNum))
                {
                    nextNumber = lastNum + 1;
                }
            }

            return $"{prefix}-{DateTime.UtcNow:yyyyMMdd}-{nextNumber:D5}";
        }

        /// <summary>
        /// Reverse/cancel an invoice while keeping the original ledger row for audit history.
        /// This follows the business rule 'where is_inactive = 0' for active calculations while
        /// retaining inactive records as historical ledger entries.
        /// </summary>
        public async Task<APIResponse> ReverseInvoiceLedger(
            string companyId, string invoiceNumber, string reversedBy, string ipAddress)
        {
            APIResponse response = new APIResponse();

            using (var transaction = await _context.Database.BeginTransactionAsync())
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(companyId) || string.IsNullOrWhiteSpace(invoiceNumber))
                    {
                        response.Result = "fail";
                        response.ErrorMessage = "Company ID and invoice number are required";
                        return response;
                    }

                    var invoiceLedger = await _context.TblCustomerLedgers
                        .Where(l => l.CompanyId == companyId
                            && l.ReferenceType == "INVOICE"
                            && l.ReferenceNumber == invoiceNumber)
                        .OrderByDescending(l => l.LedgerId)
                        .FirstOrDefaultAsync();

                    if (invoiceLedger == null)
                    {
                        response.Result = "fail";
                        response.ErrorMessage = $"Invoice {invoiceNumber} not found in ledger";
                        return response;
                    }

                    if (invoiceLedger.IsActive == false)
                    {
                        response.Result = "fail";
                        response.ErrorMessage = $"Invoice {invoiceNumber} is already marked as cancelled/reversed";
                        return response;
                    }

                    var originalAmount = invoiceLedger.DebitAmount;
                    var invoiceCustomerId = invoiceLedger.CustomerId;

                    // Preserve audit history: do not delete source record; hide it from active live calculations.
                    invoiceLedger.IsActive = false;
                    invoiceLedger.OutstandingAmount = 0;
                    invoiceLedger.AgeingBucket = "Cancelled";
                    invoiceLedger.Notes = string.IsNullOrWhiteSpace(invoiceLedger.Notes)
                        ? "Cancelled / reversed — kept in history for audit trail."
                        : invoiceLedger.Notes + " | Cancelled / reversed — kept in history for audit trail.";
                    invoiceLedger.Description = string.IsNullOrWhiteSpace(invoiceLedger.Description)
                        ? $"Invoice {invoiceNumber} cancelled / reversed"
                        : invoiceLedger.Description + " | Cancelled / reversed";
                    invoiceLedger.UpdateDate = DateTime.UtcNow;
                    invoiceLedger.UpdateBy = reversedBy;
                    invoiceLedger.UpdateIp = ipAddress;

                    // Reverse any active allocation rows linked to this invoice so the live outstanding balance does not include the cancelled amount.
                    var allocations = await _context.TblPaymentAllocations
                        .Where(a => a.CompanyId == companyId && a.InvoiceNumber == invoiceNumber)
                        .ToListAsync();

                    foreach (var allocation in allocations)
                    {
                        var payment = await _context.TblCustomerPayments
                            .FirstOrDefaultAsync(p => p.CompanyId == companyId && p.PaymentNumber == allocation.PaymentNumber && p.IsActive != false);

                        if (payment != null)
                        {
                            payment.AllocatedAmount = Math.Max(0, payment.AllocatedAmount - allocation.AllocatedAmount);
                            payment.UnallocatedAmount = Math.Max(0, payment.PaymentAmount - payment.AllocatedAmount);
                            payment.Status = payment.UnallocatedAmount == 0 ? "FULLY_ALLOCATED" : payment.AllocatedAmount == 0 ? "PENDING" : "PARTIALLY_ALLOCATED";
                            payment.UpdateDate = DateTime.UtcNow;
                            payment.UpdateBy = reversedBy;
                            payment.UpdateIp = ipAddress;
                        }

                        _context.TblPaymentAllocations.Remove(allocation);
                    }

                    await _context.SaveChangesAsync();
                    await RefreshOutstandingSummary(companyId);
                    await transaction.CommitAsync();

                    _logger?.LogInformation($"[INVOICE_REVERSE] Invoice {invoiceNumber} has been marked cancelled/reversed while preserving history for audit.");

                    response.Result = "pass";
                    response.ErrorMessage = $"Invoice {invoiceNumber} was reversed/cancelled successfully. Original ledger record preserved for audit and active balance has been cleared.";
                    response.Data = new
                    {
                        InvoiceNumber = invoiceNumber,
                        CustomerId = invoiceCustomerId,
                        ReversedAmount = originalAmount,
                        HistoryPreserved = true,
                        ActiveBalanceCleared = true
                    };
                    return response;
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    _logger?.LogError(ex, $"[INVOICE_REVERSE] Error reversing invoice {invoiceNumber}");
                    response.Result = "fail";
                    response.ErrorMessage = $"Error reversing invoice: {ex.Message}";
                    return response;
                }
            }
        }

        /// <summary>
        /// Revert/Delete payment - mark as inactive and reverse all allocations
        /// </summary>
        public async Task<APIResponse> RevertPayment(
            string companyId, string paymentNumber, string revertedBy, string ipAddress)
        {
            APIResponse response = new APIResponse();

            using (var transaction = await _context.Database.BeginTransactionAsync())
            {
                try
                {
                    _logger?.LogInformation($"[PAYMENT_REVERT] Starting payment reversal: {paymentNumber}");

                    // Get payment
                    var payment = await _context.TblCustomerPayments
                        .FirstOrDefaultAsync(p => p.CompanyId == companyId && p.PaymentNumber == paymentNumber);

                    if (payment == null)
                    {
                        _logger?.LogWarning($"[PAYMENT_REVERT] Payment not found: {paymentNumber}");
                        response.Result = "fail";
                        response.ErrorMessage = "Payment not found";
                        return response;
                    }

                    if (payment.IsActive == false)
                    {
                        _logger?.LogWarning($"[PAYMENT_REVERT] Payment already inactive: {paymentNumber}");
                        response.Result = "fail";
                        response.ErrorMessage = "Payment is already inactive";
                        return response;
                    }

                    _logger?.LogInformation($"[PAYMENT_REVERT] Reversing allocations for payment {paymentNumber}");

                    // Get all allocations for this payment
                    var allocations = await _context.TblPaymentAllocations
                        .Where(a => a.CompanyId == companyId && a.PaymentNumber == paymentNumber)
                        .ToListAsync();

                    // Reverse each allocation
                    foreach (var allocation in allocations)
                    {
                        _logger?.LogInformation($"[PAYMENT_REVERT] Reversing allocation for invoice {allocation.InvoiceNumber}: ₹{allocation.AllocatedAmount}");

                        // Find the corresponding invoice ledger entry
                        var invoiceLedger = await _context.TblCustomerLedgers
                            .FirstOrDefaultAsync(l => l.CompanyId == companyId 
                                && l.ReferenceNumber == allocation.InvoiceNumber 
                                && l.ReferenceType == "INVOICE"
                                && l.IsActive == true);

                        if (invoiceLedger != null)
                        {
                            // Restore the outstanding amount
                            invoiceLedger.OutstandingAmount += allocation.AllocatedAmount;
                            _logger?.LogInformation($"[PAYMENT_REVERT] Restored outstanding for {allocation.InvoiceNumber}: ₹{invoiceLedger.OutstandingAmount}");
                        }

                        // Delete allocation (no IsActive property in TblPaymentAllocation)
                        _context.TblPaymentAllocations.Remove(allocation);
                    }

                    // Mark payment as inactive (soft delete)
                    payment.IsActive = false;
                    payment.UpdateDate = DateTime.UtcNow;
                    payment.UpdateBy = revertedBy;
                    payment.UpdateIp = ipAddress;
                    payment.Status = "REVERTED";

                    _logger?.LogInformation($"[PAYMENT_REVERT] Marking payment {paymentNumber} as inactive");

                    // Mark payment ledger entry as inactive
                    var paymentLedger = await _context.TblCustomerLedgers
                        .FirstOrDefaultAsync(l => l.CompanyId == companyId 
                            && l.ReferenceNumber == paymentNumber 
                            && l.ReferenceType == "PAYMENT"
                            && l.IsActive == true);

                    if (paymentLedger != null)
                    {
                        paymentLedger.IsActive = false;
                        paymentLedger.UpdateDate = DateTime.UtcNow;
                        paymentLedger.UpdateBy = revertedBy;
                        paymentLedger.UpdateIp = ipAddress;
                        _logger?.LogInformation($"[PAYMENT_REVERT] Marked payment ledger entry as inactive");
                    }

                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    _logger?.LogInformation($"[PAYMENT_REVERT] ✅ Payment reverted successfully: {paymentNumber}");

                    // Refresh outstanding summary
                    await RefreshOutstandingSummary(companyId);

                    response.Result = "pass";
                    response.ErrorMessage = $"Payment {paymentNumber} reverted successfully. {allocations.Count} allocations reversed.";
                    response.Data = new { PaymentNumber = paymentNumber, AllocationsReversed = allocations.Count };
                    return response;
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    _logger?.LogError($"[PAYMENT_REVERT] ❌ Error reverting payment: {ex.Message}\n{ex.StackTrace}");
                    response.Result = "fail";
                    response.ErrorMessage = $"Error reverting payment: {ex.Message}";
                    return response;
                }
            }
        }

        /// <summary>
        private async Task<APIResponse> AutoAllocatePaymentToInvoices(
            string companyId, string customerId, string paymentNumber, decimal paymentAmount,
            string allocatedBy, string ipAddress, string? requestedInvoiceNumber = null)
        {
            APIResponse response = new APIResponse();

            using (var transaction = await _context.Database.BeginTransactionAsync())
            {
                try
                {
                    _logger?.LogInformation($"[AUTO_ALLOCATE] Starting auto-allocation for payment {paymentNumber}, amount: ₹{paymentAmount}");

                    // Invoice-specific receipts stay on the selected invoice.
                    var invoiceQuery = _context.TblCustomerLedgers
                        .Where(l => l.CompanyId == companyId
                            && l.CustomerId == customerId
                            && l.ReferenceType == "INVOICE"
                            && l.IsActive == true
                            && l.OutstandingAmount > 0);
                    if (!string.IsNullOrWhiteSpace(requestedInvoiceNumber))
                        invoiceQuery = invoiceQuery.Where(l => l.ReferenceNumber == requestedInvoiceNumber);

                    var outstandingInvoices = await invoiceQuery
                        .OrderBy(l => l.OriginalDueDate)
                        .ToListAsync();

                    if (outstandingInvoices.Count == 0)
                    {
                        _logger?.LogInformation($"[AUTO_ALLOCATE] No outstanding invoices found for customer {customerId}");
                        await transaction.RollbackAsync();
                        response.Result = "pass";
                        response.ErrorMessage = "No outstanding invoices to allocate against";
                        return response;
                    }

                    decimal remainingPayment = paymentAmount;
                    int invoicesAllocated = 0;
                    decimal totalAllocated = 0;

                    // Allocate payment to invoices
                    foreach (var invoice in outstandingInvoices)
                    {
                        if (remainingPayment <= 0)
                            break;

                        // Allocate up to invoice outstanding amount
                        decimal allocationAmount = Math.Min(remainingPayment, invoice.OutstandingAmount);

                        _logger?.LogInformation($"[AUTO_ALLOCATE] Allocating ₹{allocationAmount} to invoice {invoice.ReferenceNumber}");

                        // Create allocation record
                        var allocation = new TblPaymentAllocation
                        {
                            CompanyId = companyId,
                            CustomerId = customerId,
                            PaymentNumber = paymentNumber,
                            InvoiceNumber = invoice.ReferenceNumber,
                            AllocatedAmount = allocationAmount,
                            CreateDate = DateTime.UtcNow,
                            CreateBy = allocatedBy,
                            CreateIp = ipAddress
                        };

                        _context.TblPaymentAllocations.Add(allocation);

                        // Update invoice outstanding
                        invoice.OutstandingAmount -= allocationAmount;
                        
                        // Update ageing bucket if fully paid
                        if (invoice.OutstandingAmount == 0)
                        {
                            invoice.AgeingBucket = "Current";
                        }

                        remainingPayment -= allocationAmount;
                        totalAllocated += allocationAmount;
                        invoicesAllocated++;
                    }

                    // Update payment record
                    var payment = await _context.TblCustomerPayments
                        .FirstOrDefaultAsync(p => p.CompanyId == companyId && p.PaymentNumber == paymentNumber);

                    if (payment != null)
                    {
                        payment.AllocatedAmount = totalAllocated;
                        payment.UnallocatedAmount = remainingPayment;
                        payment.Status = remainingPayment == 0 ? "FULLY_ALLOCATED" 
                            : totalAllocated == 0 ? "PENDING" : "PARTIALLY_ALLOCATED";
                        payment.UpdateDate = DateTime.UtcNow;
                        payment.UpdateBy = allocatedBy;
                        payment.UpdateIp = ipAddress;

                        _logger?.LogInformation($"[AUTO_ALLOCATE] Updated payment status: {payment.Status}, Allocated: ₹{totalAllocated}, Remaining: ₹{remainingPayment}");
                    }

                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    _logger?.LogInformation($"[AUTO_ALLOCATE] Completed: {invoicesAllocated} invoices allocated, Total: ₹{totalAllocated}");

                    response.Result = "pass";
                    response.ErrorMessage = $"Auto-allocated ₹{totalAllocated} to {invoicesAllocated} invoices. Remaining: ₹{remainingPayment}";
                    response.Data = new { InvoicesAllocated = invoicesAllocated, AllocatedAmount = totalAllocated, RemainingAmount = remainingPayment };
                    return response;
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    _logger?.LogError($"[AUTO_ALLOCATE] Error: {ex.Message}\n{ex.StackTrace}");
                    response.Result = "fail";
                    response.ErrorMessage = $"Auto-allocation failed: {ex.Message}";
                    return response;
                }
            }
        }

        #endregion
    }
}



