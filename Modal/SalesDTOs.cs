// api/Modal/SalesDTOs.cs
// DTOs for Sales Approval, Locking, Returns, and Reports.

using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace store_app_apis.Modal
{
    // ─── Approve Invoice ─────────────────────────────────────────────────────
    public class ApproveInvoiceRequest
    {
        [Required]
        public string InvoiceNumber { get; set; } = null!;

        /// <summary>Optional: company scoping for super_admin.</summary>
        public string? CompanyId { get; set; }
    }

    // ─── Lock Invoice ────────────────────────────────────────────────────────
    public class LockInvoiceRequest
    {
        [Required]
        public string InvoiceNumber { get; set; } = null!;

        [Required, MaxLength(500)]
        public string Reason { get; set; } = null!;

        public string? CompanyId { get; set; }
    }

    // ─── Sales Return ────────────────────────────────────────────────────────
    public class SalesReturnCreateRequest
    {
        [Required]
        public string InvoiceNumber { get; set; } = null!;

        public string? CompanyId { get; set; }

        [Required, MaxLength(20)]
        /// <summary>"credit" = create credit note entry only. "refund" = credit note + create payment record.</summary>
        public string ReturnType { get; set; } = "credit";

        [MaxLength(500)]
        public string? Reason { get; set; }

        [MaxLength(500)]
        public string? Remark { get; set; }

        public DateTime? RefundDate { get; set; }

        [MaxLength(30)]
        public string? PaymentMode { get; set; }

        [MaxLength(100)]
        public string? BankName { get; set; }

        [MaxLength(100)]
        public string? BankRef { get; set; }

        [MaxLength(50)]
        public string? ChequeNo { get; set; }

        public DateTime? ChequeDate { get; set; }

        [Required, MinLength(1)]
        public List<SalesReturnItemRequest> Items { get; set; } = new();
    }

    public class SalesReturnableItemResponse
    {
        public string ProductId { get; set; } = null!;
        public string? ProductName { get; set; }
        public decimal SoldQuantity { get; set; }
        public decimal PreviouslyReturnedQuantity { get; set; }
        public decimal ReturnableQuantity { get; set; }
        public decimal Rate { get; set; }
        public decimal GstRate { get; set; }
    }

    public class SalesReturnItemRequest
    {
        [Required]
        public string ProductId { get; set; } = null!;

        public string? ProductName { get; set; }

        [Range(0.001, double.MaxValue)]
        public decimal Quantity { get; set; }

        [Range(0, double.MaxValue)]
        public decimal Rate { get; set; }

        [Range(0, 100)]
        public decimal GstRate { get; set; }
    }

    // ─── Sales Return Response ───────────────────────────────────────────────
    public class SalesReturnResponse
    {
        public string ReturnNo { get; set; } = null!;
        public string? CreditNoteNo { get; set; }
        public string ReturnType { get; set; } = null!;
        public decimal GrandTotal { get; set; }
        public string InvoiceNumber { get; set; } = null!;
        public DateTime ReturnDate { get; set; }
        public DateTime? RefundDate { get; set; }
        public string? PaymentMode { get; set; }
        public string? Message { get; set; }
    }

    // ─── Reports ─────────────────────────────────────────────────────────────
    public class SalesReportQuery
    {
        public string? CompanyId { get; set; }
        public string? CustomerId { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }

        /// <summary>"summary" | "detail" | "returns"</summary>
        public string ReportType { get; set; } = "summary";

        public bool ExportCsv { get; set; } = false;
    }

    public class SalesReportRow
    {
        public string InvoiceNumber { get; set; } = null!;
        public string? DisplayInvNumber { get; set; }
        public DateTime InvoiceDate { get; set; }
        public string? CompanyId { get; set; }
        public string? CompanyName { get; set; }
        public string CustomerId { get; set; } = null!;
        public string? CustomerName { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal TotalReturns { get; set; }
        public decimal NetAmount { get; set; }
        public bool IsApproved { get; set; }
        public bool IsLocked { get; set; }
        public string? ApprovedBy { get; set; }
        public DateTime? ApprovedDate { get; set; }
    }

    public class SalesReturnReportRow
    {
        public string ReturnNo { get; set; } = null!;
        public string InvoiceNumber { get; set; } = null!;
        public string? DisplayInvNumber { get; set; }
        public DateTime ReturnDate { get; set; }
        public string? CustomerName { get; set; }
        public string ReturnType { get; set; } = null!;
        public decimal GrandTotal { get; set; }
        public string? CreditNoteNo { get; set; }
        public string? Reason { get; set; }
        public DateTime? RefundDate { get; set; }
        public string? PaymentMode { get; set; }
    }

    public class InvoiceSummaryDTO
    {
        public string InvoiceNumber { get; set; } = null!;
        public string? DisplayInvNumber { get; set; }
        public DateTime InvoiceDate { get; set; }
        public string? CompanyId { get; set; }
        public string? CompanyName { get; set; }
        public string CustomerId { get; set; } = null!;
        public string? CustomerName { get; set; }
        public decimal? TotalAmount { get; set; }
        public decimal TotalReturns { get; set; }
        public bool IsApproved { get; set; }
        public bool IsLocked { get; set; }
        public string? ApprovedBy { get; set; }
        public DateTime? ApprovedDate { get; set; }
        public string? LockReason { get; set; }
    }
}
