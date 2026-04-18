using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace store_app_apis.Repos.Models
{
    /// <summary>
    /// tbl_customer_ledger - Main accounts receivable ledger
    /// Tracks every transaction: invoice, payment, adjustment
    /// </summary>
    [Table("tbl_customer_ledger")]
    public class TblCustomerLedger
    {
        [Key]
        [Column("ledger_id")]
        public long LedgerId { get; set; }

        [Column("company_id")]
        [StringLength(10)]
        [Required]
        public string? CompanyId { get; set; }

        [Column("customer_id")]
        [StringLength(20)]
        [Required]
        public string? CustomerId { get; set; }

        [Column("reference_type")]
        [StringLength(20)]
        [Required]
        public string? ReferenceType { get; set; } // INVOICE, PAYMENT, CREDIT_NOTE, DEBIT_NOTE, ADJUSTMENT

        [Column("reference_number")]
        [StringLength(50)]
        [Required]
        public string? ReferenceNumber { get; set; } // INV-001, REC-001, CN-001

        [Column("reference_date")]
        public DateTime ReferenceDate { get; set; }

        // Amount tracking
        [Column("debit_amount")]
        [Precision(18, 2)]
        public decimal DebitAmount { get; set; } = 0;

        [Column("credit_amount")]
        [Precision(18, 2)]
        public decimal CreditAmount { get; set; } = 0;

        [Column("outstanding_amount")]
        [Precision(18, 2)]
        public decimal OutstandingAmount { get; set; } = 0;

        // Due date and ageing
        [Column("original_due_date")]
        public DateTime OriginalDueDate { get; set; }

        [Column("days_overdue")]
        public int DaysOverdue { get; set; } = 0;

        [Column("ageing_bucket")]
        [StringLength(10)]
        public string AgeingBucket { get; set; } = "0-30"; // 0-30, 31-60, 61-90, 90+

        // Details
        [Column("description")]
        [StringLength(500)]
        public string? Description { get; set; }

        [Column("notes")]
        [StringLength(500)]
        public string? Notes { get; set; }

        // Reconciliation
        [Column("is_reconciled")]
        public bool IsReconciled { get; set; } = false;

        [Column("reconciled_by")]
        [StringLength(20)]
        [Unicode(false)]
        public string? ReconciledBy { get; set; }

        [Column("reconciled_date")]
        public DateTime? ReconciledDate { get; set; }

        // ===== AUDIT FIELDS (6 columns - consistent with your pattern) =====
        [Column("create_date")]
        public DateTime? CreateDate { get; set; } // Default: GETUTCDATE()

        [Column("update_date")]
        public DateTime? UpdateDate { get; set; }

        [Column("create_by")]
        [StringLength(20)]
        [Unicode(false)]
        public string? CreateBy { get; set; }

        [Column("update_by")]
        [StringLength(20)]
        [Unicode(false)]
        public string? UpdateBy { get; set; }

        [Column("create_ip")]
        [StringLength(20)]
        public string? CreateIp { get; set; }

        [Column("update_ip")]
        [StringLength(20)]
        public string? UpdateIp { get; set; }

        // Soft delete
        [Column("isactive")]
        public bool? IsActive { get; set; } = true;

        // Navigation properties
        [ForeignKey(nameof(CustomerId))]
        public virtual TblCustomer? Customer { get; set; }
    }

    /// <summary>
    /// tbl_customer_outstanding - Denormalized summary for fast queries
    /// Updated periodically with aggregated outstanding balance
    /// </summary>
    [Table("tbl_customer_outstanding")]
    public class TblCustomerOutstanding
    {
        [Key]
        [Column("outstanding_id")]
        public long OutstandingId { get; set; }

        [Column("company_id")]
        [StringLength(10)]
        [Required]
        public string? CompanyId { get; set; }

        [Column("customer_id")]
        [StringLength(20)]
        [Required]
        public string? CustomerId { get; set; }

        // Amount summary
        [Column("total_invoiced")]
        [Precision(18, 2)]
        public decimal TotalInvoiced { get; set; } = 0;

        [Column("total_paid")]
        [Precision(18, 2)]
        public decimal TotalPaid { get; set; } = 0;

        [Column("outstanding_amount")]
        [Precision(18, 2)]
        public decimal OutstandingAmount { get; set; } = 0;

        // Ageing summary
        [Column("current_0_30")]
        [Precision(18, 2)]
        public decimal Current_0_30 { get; set; } = 0;

        [Column("overdue_31_60")]
        [Precision(18, 2)]
        public decimal Overdue_31_60 { get; set; } = 0;

        [Column("overdue_61_90")]
        [Precision(18, 2)]
        public decimal Overdue_61_90 { get; set; } = 0;

        [Column("overdue_90_plus")]
        [Precision(18, 2)]
        public decimal Overdue_90Plus { get; set; } = 0;

        // Metrics
        [Column("last_transaction_date")]
        public DateTime? LastTransactionDate { get; set; }

        [Column("last_payment_date")]
        public DateTime? LastPaymentDate { get; set; }

        [Column("highest_outstanding")]
        [Precision(18, 2)]
        public decimal HighestOutstanding { get; set; } = 0;

        [Column("average_days_to_pay")]
        public int AverageDaysToPay { get; set; } = 0;

        [Column("update_date")]
        public DateTime? UpdateDate { get; set; }

        // Navigation properties
        [ForeignKey(nameof(CustomerId))]
        public virtual TblCustomer? Customer { get; set; }
    }

    /// <summary>
    /// tbl_customer_payment - Payment receipt tracking
    /// Tracks payment methods, cheque details, and allocation status
    /// </summary>
    [Table("tbl_customer_payment")]
    public class TblCustomerPayment
    {
        [Key]
        [Column("payment_id")]
        public long PaymentId { get; set; }

        [Column("company_id")]
        [StringLength(10)]
        [Required]
        public string? CompanyId { get; set; }

        [Column("customer_id")]
        [StringLength(20)]
        [Required]
        public string? CustomerId { get; set; }

        [Column("payment_number")]
        [StringLength(50)]
        [Required]
        public string? PaymentNumber { get; set; } // REC-20260328-001

        [Column("receipt_date")]
        public DateTime ReceiptDate { get; set; }

        [Column("payment_amount")]
        [Precision(18, 2)]
        [Required]
        public decimal PaymentAmount { get; set; }

        [Column("payment_method")]
        [StringLength(20)]
        [Required]
        public string? PaymentMethod { get; set; } // CASH, CHEQUE, BANK_TRANSFER, CREDIT_CARD

        // Cheque details (if applicable)
        [Column("cheque_number")]
        [StringLength(50)]
        public string? ChequeNumber { get; set; }

        [Column("cheque_bank")]
        [StringLength(100)]
        public string? ChequeBank { get; set; }

        [Column("cheque_branch")]
        [StringLength(100)]
        public string? ChequeBranch { get; set; }

        [Column("cheque_date")]
        public DateTime? ChequeDate { get; set; }

        [Column("cheque_cleared_date")]
        public DateTime? ChequeClearedDate { get; set; }

        // Bank transfer details
        [Column("transaction_id")]
        [StringLength(100)]
        public string? TransactionId { get; set; }

        [Column("transaction_date")]
        public DateTime? TransactionDate { get; set; }

        // Allocation tracking
        [Column("allocated_amount")]
        [Precision(18, 2)]
        public decimal AllocatedAmount { get; set; } = 0;

        [Column("unallocated_amount")]
        [Precision(18, 2)]
        public decimal UnallocatedAmount { get; set; } = 0;

        [Column("status")]
        [StringLength(20)]
        public string? Status { get; set; } = "PENDING"; // PENDING, PARTIALLY_ALLOCATED, FULLY_ALLOCATED, CANCELLED

        [Column("notes")]
        [StringLength(500)]
        public string? Notes { get; set; }

        // ===== AUDIT FIELDS =====
        [Column("create_date")]
        public DateTime? CreateDate { get; set; }

        [Column("update_date")]
        public DateTime? UpdateDate { get; set; }

        [Column("create_by")]
        [StringLength(20)]
        [Unicode(false)]
        public string? CreateBy { get; set; }

        [Column("update_by")]
        [StringLength(20)]
        [Unicode(false)]
        public string? UpdateBy { get; set; }

        [Column("create_ip")]
        [StringLength(20)]
        public string? CreateIp { get; set; }

        [Column("update_ip")]
        [StringLength(20)]
        public string? UpdateIp { get; set; }

        [Column("isactive")]
        public bool? IsActive { get; set; } = true;

        // Navigation properties
        [ForeignKey(nameof(CustomerId))]
        public virtual TblCustomer? Customer { get; set; }
    }

    /// <summary>
    /// tbl_payment_allocation - Maps payments to invoices
    /// One payment can be split across multiple invoices
    /// </summary>
    [Table("tbl_payment_allocation")]
    public class TblPaymentAllocation
    {
        [Key]
        [Column("allocation_id")]
        public long AllocationId { get; set; }

        [Column("company_id")]
        [StringLength(10)]
        [Required]
        public string? CompanyId { get; set; }

        [Column("customer_id")]
        [StringLength(20)]
        [Required]
        public string? CustomerId { get; set; }

        [Column("payment_number")]
        [StringLength(50)]
        [Required]
        public string? PaymentNumber { get; set; }

        [Column("invoice_number")]
        [StringLength(50)]
        [Required]
        public string? InvoiceNumber { get; set; }

        [Column("allocated_amount")]
        [Precision(18, 2)]
        [Required]
        public decimal AllocatedAmount { get; set; }

        [Column("allocation_notes")]
        [StringLength(255)]
        public string? AllocationNotes { get; set; }

        // Audit fields (minimal for this mapping table)
        [Column("create_date")]
        public DateTime? CreateDate { get; set; }

        [Column("create_by")]
        [StringLength(20)]
        [Unicode(false)]
        public string? CreateBy { get; set; }

        [Column("create_ip")]
        [StringLength(20)]
        public string? CreateIp { get; set; }

        // NOTE: No navigation properties - loose coupling design
        // Service layer queries payments by PaymentNumber directly
    }

    /// <summary>
    /// tbl_ageing_snapshot - Historical snapshots for trend analysis
    /// Take snapshots monthly/quarterly for historical ageing reports
    /// </summary>
    [Table("tbl_ageing_snapshot")]
    public class TblAgeingSnapshot
    {
        [Key]
        [Column("snapshot_id")]
        public long SnapshotId { get; set; }

        [Column("company_id")]
        [StringLength(10)]
        [Required]
        public string? CompanyId { get; set; }

        [Column("customer_id")]
        [StringLength(20)]
        [Required]
        public string? CustomerId { get; set; }

        [Column("snapshot_date")]
        public DateTime? SnapshotDate { get; set; }

        // Ageing buckets at snapshot date
        [Column("total_current_0_30")]
        [Precision(18, 2)]
        public decimal TotalCurrent_0_30 { get; set; }

        [Column("total_overdue_31_60")]
        [Precision(18, 2)]
        public decimal TotalOverdue_31_60 { get; set; }

        [Column("total_overdue_61_90")]
        [Precision(18, 2)]
        public decimal TotalOverdue_61_90 { get; set; }

        [Column("total_overdue_90_plus")]
        [Precision(18, 2)]
        public decimal TotalOverdue_90Plus { get; set; }

        [Column("grand_total")]
        [Precision(18, 2)]
        public decimal GrandTotal { get; set; }

        [Column("created_by")]
        [StringLength(20)]
        public string? CreatedBy { get; set; }

        // Navigation properties
        [ForeignKey(nameof(CompanyId))]
        public virtual TblCompanyImproved? Company { get; set; }
    }

    /// <summary>
    /// tbl_customer_ledger_history - Archive of deleted/rotated ledger entries
    /// Stores a snapshot of ledger rows that were superseded or removed
    /// </summary>
    [Table("tbl_customer_ledger_history")]
    public class TblCustomerLedgerHistory
    {
        [Key]
        [Column("history_id")]
        public long HistoryId { get; set; }

        [Column("ledger_id")]
        public long? LedgerId { get; set; }

        [Column("company_id")]
        [StringLength(10)]
        public string? CompanyId { get; set; }

        [Column("customer_id")]
        [StringLength(20)]
        public string? CustomerId { get; set; }

        [Column("reference_type")]
        [StringLength(20)]
        public string? ReferenceType { get; set; }

        [Column("reference_number")]
        [StringLength(50)]
        public string? ReferenceNumber { get; set; }

        [Column("reference_date")]
        public DateTime? ReferenceDate { get; set; }

        [Column("debit_amount")]
        [Precision(18,2)]
        public decimal? DebitAmount { get; set; }

        [Column("credit_amount")]
        [Precision(18,2)]
        public decimal? CreditAmount { get; set; }

        [Column("outstanding_amount")]
        [Precision(18,2)]
        public decimal? OutstandingAmount { get; set; }

        [Column("original_due_date")]
        public DateTime? OriginalDueDate { get; set; }

        [Column("days_overdue")]
        public int? DaysOverdue { get; set; }

        [Column("ageing_bucket")]
        [StringLength(10)]
        public string? AgeingBucket { get; set; }

        [Column("description")]
        [StringLength(500)]
        public string? Description { get; set; }

        [Column("notes")]
        [StringLength(500)]
        public string? Notes { get; set; }

        [Column("create_date")]
        public DateTime? CreateDate { get; set; }

        [Column("deleted_date")]
        public DateTime? DeletedDate { get; set; }

        [Column("deleted_by")]
        [StringLength(20)]
        public string? DeletedBy { get; set; }
    }
}
