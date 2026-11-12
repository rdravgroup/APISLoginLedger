using store_app_apis.Helper;
using store_app_apis.Modal;
using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace store_app_apis.Service
{
    /// <summary>
    /// Interface for Customer Ledger Service
    /// Handles accounts receivable, outstanding balances, payments, and ageing reports
    /// </summary>
    public interface ICustomerLedgerService
    {
        // ===== LEDGER OPERATIONS =====

        /// <summary>
        /// Create ledger entry when invoice is created
        /// Automatically called from InvoiceService
        /// </summary>
        Task<APIResponse> CreateInvoiceLedgerEntry(string companyId, string customerId, 
            string invoiceNumber, DateTime invoiceDate, DateTime dueDate, 
            decimal invoiceAmount, string createdBy, string ipAddress);

        /// <summary>
        /// Record payment from customer
        /// </summary>
        Task<APIResponse> CreatePaymentEntry(string companyId, string customerId, 
            PaymentEntryRequest req, string createdBy, string ipAddress);

        /// <summary>
        /// Record adjustment (credit note, debit note, write-off)
        /// </summary>
        Task<APIResponse> CreateAdjustmentEntry(string companyId, string customerId, 
            AdjustmentEntryRequest req, string createdBy, string ipAddress);



        // ===== LEDGER QUERIES =====

        /// <summary>
        /// Get complete customer ledger with transactions
        /// </summary>
        Task<CustomerLedgerDetailDTO> GetCustomerLedgerDetail(string companyId, string customerId);

        /// <summary>
        /// Get paginated customer statement
        /// </summary>
        Task<PagedResult<LedgerTransactionDTO>> GetCustomerStatementPaged(
            string companyId, string customerId, int pageNumber = 1, int pageSize = 20);

        // ===== OUTSTANDING BALANCE =====

        /// <summary>
        /// Get outstanding balance summary for single customer
        /// </summary>
        Task<OutstandingBalanceDTO> GetOutstandingBalance(string companyId, string customerId);

        /// <summary>
        /// Get company-level outstanding report with filtering/sorting
        /// </summary>
        Task<PagedResult<OutstandingBalanceDTO>> GetCompanyOutstandingReport(
            string companyId, bool isSuperAdmin, OutstandingFilterRequest filter);

        // ===== AGEING REPORT =====

        /// <summary>
        /// Get single customer ageing report with health score
        /// </summary>
        Task<AgeingReportDTO> GetCustomerAgeingReport(string companyId, string customerId);

        /// <summary>
        /// Get company-level ageing report (paginated)
        /// </summary>
        Task<PagedResult<AgeingReportDTO>> GetCompanyAgeingReport(
            string companyId, bool isSuperAdmin, int pageNumber = 1, int pageSize = 20);

        // ===== PAYMENT ALLOCATION =====

        /// <summary>
        /// Allocate payment to specific invoices
        /// </summary>
        Task<APIResponse> AllocatePaymentToInvoices(string companyId, 
            PaymentAllocationRequest req, string allocatedBy, string ipAddress);

        /// <summary>
        /// Update existing payment allocation
        /// </summary>
        Task<APIResponse> UpdatePaymentAllocation(string companyId, long allocationId, 
            decimal newAmount, string updatedBy, string ipAddress);

        /// <summary>
        /// Get payment detail with allocations
        /// </summary>
        Task<PaymentDetailDTO> GetPaymentDetail(string companyId, string paymentNumber);

        /// <summary>
        /// Get comprehensive payment details with company and customer names joined
        /// </summary>
        Task<PaymentComprehensiveDetailDTO> GetPaymentComprehensiveDetail(
            string companyId, string customerId, string paymentNumber);

        /// <summary>
        /// Get all payments for a company exclusively by company ID
        /// </summary>
        Task<List<PaymentComprehensiveDetailDTO>> GetPaymentsByCompanyId(string companyId);

        /// <summary>
        /// Get all payments for a customer exclusively by customer ID
        /// </summary>
        Task<List<PaymentComprehensiveDetailDTO>> GetPaymentsByCustomerId(string companyId, string customerId);

        /// <summary>
        /// Get payment details exclusively by payment number
        /// </summary>
        Task<PaymentComprehensiveDetailDTO> GetPaymentByPaymentNumber(string companyId, string paymentNumber);

        /// <summary>
        /// Get unallocated payments for customer
        /// </summary>
        Task<List<UnallocatedPaymentDTO>> GetUnallocatedPayments(string companyId, string customerId);

        // ===== RECONCILIATION =====

        /// <summary>
        /// Mark payment as fully reconciled
        /// </summary>
        Task<APIResponse> ReconcilePayment(string companyId, string paymentNumber, 
            string reconciledBy, string ipAddress);

        /// <summary>
        /// Reverse/cancel an invoice while preserving the original ledger history for audit trails.
        /// </summary>
        Task<APIResponse> ReverseInvoiceLedger(string companyId, string invoiceNumber,
            string reversedBy, string ipAddress);

        /// <summary>
        /// Revert/Delete payment - mark as inactive and reverse all allocations
        /// </summary>
        Task<APIResponse> RevertPayment(string companyId, string paymentNumber, 
            string revertedBy, string ipAddress);

        // ===== ANALYTICS =====

        /// <summary>
        /// Get DSO (Days Sales Outstanding) analysis
        /// </summary>
        Task<DSOAnalysisDTO> GetDSOAnalysis(string companyId);

        /// <summary>
        /// Get customer health score based on payment history
        /// </summary>
        Task<HealthScoreDTO> GetCustomerHealthScore(string companyId, string customerId);

        // ===== EXPORTS =====

        /// <summary>
        /// Export customer statement as PDF
        /// </summary>
        Task<byte[]> ExportCustomerStatementPDF(string companyId, string customerId);

        /// <summary>
        /// Export ageing report as Excel
        /// </summary>
        Task<byte[]> ExportAgeingReportExcel(string companyId, bool isSuperAdmin);

        // ===== INTERNAL MAINTENANCE =====

        /// <summary>
        /// Update ageing buckets and days overdue (run daily)
        /// </summary>
        Task<APIResponse> UpdateAgeingBuckets(string companyId);

        /// <summary>
        /// Refresh outstanding summary table (run periodically)
        /// </summary>
        Task<APIResponse> RefreshOutstandingSummary(string companyId);

        /// <summary>
        /// Get list of outstanding summaries updated since a given UTC date/time
        /// Useful for polling/notifications when new outstanding rows are created
        /// </summary>
        Task<List<RecentOutstandingDTO>> GetRecentOutstandings(string companyId, DateTime sinceUtc);

        /// <summary>
        /// Create ageing snapshot for historical analysis
        /// </summary>
        Task<APIResponse> CreateAgeingSnapshot(string companyId, string createdBy);

        /// <summary>
        /// Get distinct invoice numbers for a company (for dropdowns/search)
        /// </summary>
        Task<List<string>> GetCompanyInvoiceNumbers(string companyId);
    }

    // ===== REQUEST DTOs =====

    public class PaymentEntryRequest
    {
        [JsonPropertyName("customerId")]
        public string? CustomerId { get; set; }

        [JsonPropertyName("invoiceNumber")]
        public string? InvoiceNumber { get; set; }

        [JsonPropertyName("paymentAmount")]
        public decimal Amount { get; set; }

        [JsonPropertyName("receiptDate")]
        public DateTime ReceiptDate { get; set; }

        [JsonPropertyName("paymentMethod")]
        public string? PaymentMethod { get; set; } // CASH, CHEQUE, BANK_TRANSFER, CREDIT_CARD

        [JsonPropertyName("notes")]
        public string? Notes { get; set; }

        // For cheque payments
        [JsonPropertyName("chequeNumber")]
        public string? ChequeNumber { get; set; }

        [JsonPropertyName("chequeBank")]
        public string? ChequeBank { get; set; }

        [JsonPropertyName("chequeBranch")]
        public string? ChequeBranch { get; set; }

        [JsonPropertyName("chequeDate")]
        public DateTime? ChequeDate { get; set; }

        // For bank transfer
        [JsonPropertyName("transactionId")]
        public string? TransactionId { get; set; }

        [JsonPropertyName("transactionDate")]
        public DateTime? TransactionDate { get; set; }
    }

    public class AdjustmentEntryRequest
    {
        [JsonPropertyName("customerId")]
        public string? CustomerId { get; set; }

        [JsonPropertyName("adjustmentType")]
        public string? AdjustmentType { get; set; } // DEBIT_NOTE, CREDIT_NOTE, WRITE_OFF

        [JsonPropertyName("amount")]
        public decimal Amount { get; set; }

        [JsonPropertyName("reason")]
        public string? Reason { get; set; }

        [JsonPropertyName("relatedInvoices")]
        public List<string>? RelatedInvoices { get; set; } // Which invoices this relates to
    }

    public class PaymentAllocationRequest
    {
        [JsonPropertyName("paymentNumber")]
        public string? PaymentNumber { get; set; }

        [JsonPropertyName("allocations")]
        public List<AllocationDetail>? Allocations { get; set; }
    }

    public class AllocationDetail
    {
        [JsonPropertyName("invoiceNumber")]
        public string? InvoiceNumber { get; set; }

        [JsonPropertyName("allocationAmount")]
        public decimal AllocatedAmount { get; set; }
    }

    public class OutstandingFilterRequest
    {
        // ===== SORTING =====
        [JsonPropertyName("sortBy")]
        public string? SortBy { get; set; } = "outstanding"; 
        // outstanding | daysOverdue | name | lastPaymentDate | highestOutstanding

        // ===== AMOUNT FILTERS =====
        [JsonPropertyName("minOutstanding")]
        public decimal? MinOutstanding { get; set; } = null; // Minimum outstanding amount

        [JsonPropertyName("maxOutstanding")]
        public decimal? MaxOutstanding { get; set; } = null; // Maximum outstanding amount

        [JsonPropertyName("includeFullyPaid")]
        public bool IncludeFullyPaid { get; set; } = false; // Include customers with 0 outstanding

        // ===== OVERDUE FILTERS =====
        [JsonPropertyName("showOnlyOverdue")]
        public bool ShowOnlyOverdue { get; set; } = false; // Has any overdue amounts

        [JsonPropertyName("minDaysOverdue")]
        public int MinDaysOverdue { get; set; } = 0; // Minimum days overdue threshold

        [JsonPropertyName("ageingBucket")]
        public string? AgeingBucket { get; set; } = null; // Filter by specific bucket: 0-30, 31-60, 61-90, 90+

        // ===== PAYMENT HISTORY FILTERS =====
        [JsonPropertyName("minLastPaymentDays")]
        public int? MinLastPaymentDays { get; set; } = null; // No payment for X days

        [JsonPropertyName("neverPaid")]
        public bool NeverPaid { get; set; } = false; // Customers who have never made a payment

        // ===== CUSTOMER FILTERS =====
        [JsonPropertyName("customerId")]
        public string? CustomerId { get; set; }

        [JsonPropertyName("customerName")]
        public string? CustomerName { get; set; } = null; // Search by customer name (partial match)

        [JsonPropertyName("fromDate")]
        public DateTime? FromDate { get; set; }

        [JsonPropertyName("toDate")]
        public DateTime? ToDate { get; set; }

        [JsonPropertyName("customerCompany")]
        public string? CustomerCompany { get; set; } = null; // Search by company name (partial match)

        // ===== PAGINATION =====
        [JsonPropertyName("pageNumber")]
        public int? PageNumber { get; set; } = 1;

        [JsonPropertyName("pageSize")]
        public int? PageSize { get; set; } = 100;
    }

    // ===== RESPONSE DTOs =====

    public class CustomerLedgerDetailDTO
    {
        [JsonPropertyName("customerId")]
        public string? CustomerId { get; set; }

        [JsonPropertyName("customerName")]
        public string? CustomerName { get; set; }

        [JsonPropertyName("email")]
        public string? Email { get; set; }

        [JsonPropertyName("totalInvoiced")]
        public decimal TotalInvoiced { get; set; }

        [JsonPropertyName("totalPaid")]
        public decimal TotalPaid { get; set; }

        [JsonPropertyName("totalReturns")]
        public decimal TotalReturns { get; set; }

        [JsonPropertyName("totalRefunds")]
        public decimal TotalRefunds { get; set; }

        [JsonPropertyName("invoiceCount")]
        public int InvoiceCount { get; set; }

        [JsonPropertyName("openInvoiceCount")]
        public int OpenInvoiceCount { get; set; }

        [JsonPropertyName("paymentCount")]
        public int PaymentCount { get; set; }

        [JsonPropertyName("daysOutstanding")]
        public int DaysOutstanding { get; set; }

        [JsonPropertyName("outstanding")]
        public decimal Outstanding { get; set; }

        [JsonPropertyName("transactions")]
        public List<LedgerTransactionDTO>? Transactions { get; set; }

        [JsonPropertyName("outstandingBalance")]
        public OutstandingBalanceDTO? OutstandingBalance { get; set; }

        [JsonPropertyName("ageing")]
        public AgeingReportDTO? Ageing { get; set; }
    }

    public class LedgerTransactionDTO
    {
        [JsonPropertyName("ledgerId")]
        public long LedgerId { get; set; }

        [JsonPropertyName("referenceType")]
        public string? ReferenceType { get; set; }

        [JsonPropertyName("referenceNumber")]
        public string? ReferenceNumber { get; set; }

        [JsonPropertyName("transactionDate")]
        public DateTime TransactionDate { get; set; }

        [JsonPropertyName("debit")]
        public decimal Debit { get; set; }

        [JsonPropertyName("credit")]
        public decimal Credit { get; set; }

        [JsonPropertyName("balance")]
        public decimal Balance { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }

        [JsonPropertyName("daysOverdue")]
        public int DaysOverdue { get; set; }

        [JsonPropertyName("ageingBucket")]
        public string? AgeingBucket { get; set; }
    }

    public class OutstandingBalanceDTO
    {
        // Customer Information
        [JsonPropertyName("customerId")]
        public string? CustomerId { get; set; }

        [JsonPropertyName("customerName")]
        public string? CustomerName { get; set; }

        [JsonPropertyName("customerCompanyName")]
        public string? CustomerCompanyName { get; set; }

        [JsonPropertyName("mobileNo")]
        public string? MobileNo { get; set; }

        [JsonPropertyName("emailId")]
        public string? EmailId { get; set; }

        // Amount Summary
        [JsonPropertyName("totalInvoiced")]
        public decimal TotalInvoiced { get; set; }

        [JsonPropertyName("outstandingAmount")]
        public decimal OutstandingAmount { get; set; }

        [JsonPropertyName("totalPaid")]
        public decimal TotalPaid { get; set; }

        [JsonPropertyName("totalReturns")]
        public decimal TotalReturns { get; set; }

        [JsonPropertyName("totalRefunds")]
        public decimal TotalRefunds { get; set; }

        [JsonPropertyName("invoiceCount")]
        public int InvoiceCount { get; set; }

        [JsonPropertyName("openInvoiceCount")]
        public int OpenInvoiceCount { get; set; }

        [JsonPropertyName("paymentCount")]
        public int PaymentCount { get; set; }

        [JsonPropertyName("daysOutstanding")]
        public int DaysOutstanding { get; set; }

        // Ageing Buckets
        [JsonPropertyName("current_0_30")]
        public decimal Current_0_30 { get; set; }

        [JsonPropertyName("overdue_31_60")]
        public decimal Overdue_31_60 { get; set; }

        [JsonPropertyName("overdue_61_90")]
        public decimal Overdue_61_90 { get; set; }

        [JsonPropertyName("overdue_90_plus")]
        public decimal Overdue_90_Plus { get; set; }

        // Key Metrics
        [JsonPropertyName("lastTransactionDate")]
        public DateTime? LastTransactionDate { get; set; }

        [JsonPropertyName("lastPaymentDate")]
        public DateTime? LastPaymentDate { get; set; }

        [JsonPropertyName("highestOutstanding")]
        public decimal HighestOutstanding { get; set; }

        [JsonPropertyName("averageDaysToPay")]
        public int AverageDaysToPay { get; set; }

        [JsonPropertyName("outstandingInvoices")]
        public List<OutstandingInvoiceDTO>? OutstandingInvoices { get; set; }
    }

    public class OutstandingInvoiceDTO
    {
        [JsonPropertyName("invoiceNumber")]
        public string? InvoiceNumber { get; set; }

        [JsonPropertyName("invoiceDate")]
        public DateTime InvoiceDate { get; set; }

        [JsonPropertyName("dueDate")]
        public DateTime DueDate { get; set; }

        [JsonPropertyName("originalAmount")]
        public decimal OriginalAmount { get; set; }

        [JsonPropertyName("amountPaid")]
        public decimal AmountPaid { get; set; }

        [JsonPropertyName("outstanding")]
        public decimal Outstanding { get; set; }

        [JsonPropertyName("daysOverdue")]
        public int DaysOverdue { get; set; }

        [JsonPropertyName("ageingBucket")]
        public string? AgeingBucket { get; set; }
    }

    public class AgeingReportDTO
    {
        [JsonPropertyName("customerId")]
        public string? CustomerId { get; set; }

        [JsonPropertyName("customerName")]
        public string? CustomerName { get; set; }

        [JsonPropertyName("current_0_30")]
        public decimal Current_0_30 { get; set; }

        [JsonPropertyName("overdue_31_60")]
        public decimal Overdue_31_60 { get; set; }

        [JsonPropertyName("overdue_61_90")]
        public decimal Overdue_61_90 { get; set; }

        [JsonPropertyName("overdue_90Plus")]
        public decimal Overdue_90Plus { get; set; }

        [JsonPropertyName("grandTotal")]
        public decimal GrandTotal { get; set; }

        [JsonPropertyName("reportDate")]
        public DateTime ReportDate { get; set; }

        [JsonPropertyName("healthScore")]
        public HealthScoreDTO? HealthScore { get; set; }
    }

    public class HealthScoreDTO
    {
        [JsonPropertyName("score")]
        public int Score { get; set; } // 0-100

        [JsonPropertyName("rating")]
        public string? Rating { get; set; } // Excellent, Good, Fair, Poor, Critical

        [JsonPropertyName("recommendation")]
        public string? Recommendation { get; set; }
    }

    public class PaymentDetailDTO
    {
        [JsonPropertyName("paymentNumber")]
        public string? PaymentNumber { get; set; }

        [JsonPropertyName("amount")]
        public decimal Amount { get; set; }

        [JsonPropertyName("receiptDate")]
        public DateTime ReceiptDate { get; set; }

        [JsonPropertyName("paymentMethod")]
        public string? PaymentMethod { get; set; }

        [JsonPropertyName("status")]
        public string? Status { get; set; }

        [JsonPropertyName("allocatedAmount")]
        public decimal AllocatedAmount { get; set; }

        [JsonPropertyName("unallocatedAmount")]
        public decimal UnallocatedAmount { get; set; }

        [JsonPropertyName("allocations")]
        public List<PaymentAllocationDTO>? Allocations { get; set; }
    }

    public class PaymentAllocationDTO
    {
        [JsonPropertyName("invoiceNumber")]
        public string? InvoiceNumber { get; set; }

        [JsonPropertyName("allocatedAmount")]
        public decimal AllocatedAmount { get; set; }

        [JsonPropertyName("originalInvoiceAmount")]
        public decimal OriginalInvoiceAmount { get; set; }

        [JsonPropertyName("invoiceBalance")]
        public decimal InvoiceBalance { get; set; }
    }

    public class UnallocatedPaymentDTO
    {
        [JsonPropertyName("paymentNumber")]
        public string? PaymentNumber { get; set; }

        [JsonPropertyName("paymentAmount")]
        public decimal PaymentAmount { get; set; }

        [JsonPropertyName("receiptDate")]
        public DateTime ReceiptDate { get; set; }

        [JsonPropertyName("unallocatedAmount")]
        public decimal UnallocatedAmount { get; set; }

        [JsonPropertyName("paymentMethod")]
        public string? PaymentMethod { get; set; }
    }

    public class PaymentComprehensiveDetailDTO
    {
        [JsonPropertyName("paymentId")]
        public long PaymentId { get; set; }

        [JsonPropertyName("paymentNumber")]
        public string? PaymentNumber { get; set; }

        [JsonPropertyName("companyId")]
        public string? CompanyId { get; set; }

        [JsonPropertyName("companyName")]
        public string? CompanyName { get; set; }

        [JsonPropertyName("customerId")]
        public string? CustomerId { get; set; }

        [JsonPropertyName("customerName")]
        public string? CustomerName { get; set; }

        [JsonPropertyName("paymentAmount")]
        public decimal PaymentAmount { get; set; }

        [JsonPropertyName("allocatedAmount")]
        public decimal AllocatedAmount { get; set; }

        [JsonPropertyName("unallocatedAmount")]
        public decimal UnallocatedAmount { get; set; }

        [JsonPropertyName("receiptDate")]
        public DateTime ReceiptDate { get; set; }

        [JsonPropertyName("paymentMethod")]
        public string? PaymentMethod { get; set; }

        [JsonPropertyName("chequeNumber")]
        public string? ChequeNumber { get; set; }

        [JsonPropertyName("chequeBank")]
        public string? ChequeBank { get; set; }

        [JsonPropertyName("chequeBranch")]
        public string? ChequeBranch { get; set; }

        [JsonPropertyName("chequeDate")]
        public DateTime? ChequeDate { get; set; }

        [JsonPropertyName("transactionId")]
        public string? TransactionId { get; set; }

        [JsonPropertyName("transactionDate")]
        public DateTime? TransactionDate { get; set; }

        [JsonPropertyName("status")]
        public string? Status { get; set; }

        [JsonPropertyName("notes")]
        public string? Notes { get; set; }

        [JsonPropertyName("isActive")]
        public bool IsActive { get; set; }

        [JsonPropertyName("createDate")]
        public DateTime? CreateDate { get; set; }

        [JsonPropertyName("createBy")]
        public string? CreateBy { get; set; }

        [JsonPropertyName("updateDate")]
        public DateTime? UpdateDate { get; set; }

        [JsonPropertyName("updateBy")]
        public string? UpdateBy { get; set; }

        [JsonPropertyName("allocations")]
        public List<PaymentComprehensiveAllocationDTO>? Allocations { get; set; }
    }

    public class PaymentComprehensiveAllocationDTO
    {
        [JsonPropertyName("allocationId")]
        public long AllocationId { get; set; }

        [JsonPropertyName("invoiceNumber")]
        public string? InvoiceNumber { get; set; }

        [JsonPropertyName("allocatedAmount")]
        public decimal AllocatedAmount { get; set; }

        [JsonPropertyName("originalInvoiceAmount")]
        public decimal OriginalInvoiceAmount { get; set; }

        [JsonPropertyName("invoiceBalance")]
        public decimal InvoiceBalance { get; set; }

        [JsonPropertyName("invoiceDate")]
        public DateTime? InvoiceDate { get; set; }

        [JsonPropertyName("dueDate")]
        public DateTime? DueDate { get; set; }
    }

    public class DSOAnalysisDTO
    {
        [JsonPropertyName("averageDaysToCollect")]
        public int AverageDaysToCollect { get; set; }

        [JsonPropertyName("averageOutstanding")]
        public decimal AverageOutstanding { get; set; }

        [JsonPropertyName("averageMonthlyRevenue")]
        public decimal AverageMonthlyRevenue { get; set; }

        [JsonPropertyName("collectionEfficiency")]
        public decimal CollectionEfficiency { get; set; } // % collected in time

        [JsonPropertyName("highRiskCustomers")]
        public int HighRiskCustomers { get; set; }

        [JsonPropertyName("highRiskAmount")]
        public decimal HighRiskAmount { get; set; }

        [JsonPropertyName("customerMetrics")]
        public List<CustomerCollectionMetric>? CustomerMetrics { get; set; }
    }

    public class CustomerCollectionMetric
    {
        [JsonPropertyName("customerId")]
        public string? CustomerId { get; set; }

        [JsonPropertyName("customerName")]
        public string? CustomerName { get; set; }

        [JsonPropertyName("daysToCollect")]
        public int DaysToCollect { get; set; }

        [JsonPropertyName("collectionRate")]
        public decimal CollectionRate { get; set; }
    }

    public class PagedResult<T>
    {
        [JsonPropertyName("data")]
        public List<T>? Data { get; set; }

        [JsonPropertyName("currentPage")]
        public int CurrentPage { get; set; }

        [JsonPropertyName("totalPages")]
        public int TotalPages { get; set; }

        [JsonPropertyName("totalRecords")]
        public int TotalRecords { get; set; }

        [JsonPropertyName("pageSize")]
        public int PageSize { get; set; }
    }

    // DTO used to notify about recently-updated outstanding summaries
    public class RecentOutstandingDTO
    {
        [JsonPropertyName("customerId")]
        public string? CustomerId { get; set; }

        [JsonPropertyName("outstandingAmount")]
        public decimal OutstandingAmount { get; set; }

        [JsonPropertyName("current_0_30")]
        public decimal Current_0_30 { get; set; }

        [JsonPropertyName("overdue_31_60")]
        public decimal Overdue_31_60 { get; set; }

        [JsonPropertyName("overdue_61_90")]
        public decimal Overdue_61_90 { get; set; }

        [JsonPropertyName("overdue_90_plus")]
        public decimal Overdue_90Plus { get; set; }

        [JsonPropertyName("updateDateUtc")]
        public DateTime? UpdateDateUtc { get; set; }
    }
}

