// api/Repos/Models/TblInvoiceHeader.cs
// CHANGED: Added is_approved, approved_by, approved_date,
//          is_locked, locked_by, locked_date, lock_reason, total_returns columns.
// All other properties are unchanged from original.

using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace store_app_apis.Repos.Models;

[Table("tbl_Invoice")]
[PrimaryKey(nameof(InvoiceNumber))]
public partial class TblInvoiceHeader
{
    [Column("invoice_year")]
    [MaxLength(4)]
    public string InvoiceYear { get; set; } = null!;

    [Column("invoice_number")]
    [MaxLength(20)]
    public string InvoiceNumber { get; set; } = null!;

    [Column("display_inv_number")]
    [MaxLength(20)]
    public string? DisplayInvNumber { get; set; }

    [Column("invoice_date")]
    public DateTime InvoiceDate { get; set; }

    [Column("company_id")]
    [MaxLength(10)]
    public string? CompanyId { get; set; }

    [Column("customer_id")]
    [MaxLength(50)]
    public string CustomerId { get; set; } = null!;

    [Column("destination")]
    [MaxLength(500)]
    public string? Destination { get; set; }

    [Column("dispatched_through")]
    [MaxLength(200)]
    public string? DispatchedThrough { get; set; }

    [Column("delivery_note")]
    [MaxLength(200)]
    public string DeliveryNote { get; set; } = null!;

    [Column("create_date")]
    public DateTime? CreateDate { get; set; }

    [Column("update_date")]
    public DateTime? UpdateDate { get; set; }

    [Column("create_ip")]
    [MaxLength(20)]
    public string? CreateIp { get; set; }

    [Column("update_ip")]
    [MaxLength(20)]
    public string? UpdateIp { get; set; }

    [Column("remark")]
    [MaxLength(200)]
    public string? Remark { get; set; }

    [Column("update_by")]
    [MaxLength(20)]
    public string? UpdateBy { get; set; }

    [Column("create_by")]
    [MaxLength(20)]
    public string? CreateBy { get; set; }

    [Column("totalamount")]
    [Precision(18, 2)]
    public decimal? TotalAmount { get; set; }
    [Column("discount_amount")]
    [Precision(18, 2)]
    public decimal? DiscountAmount { get; set; }
    [Column("itemwise_discount_amount")]
    [Precision(18, 2)]
    public decimal? ItemwiseDiscountAmount { get; set; }
    [Column("invoicewise_discount_amount")]
    [Precision(18, 2)]
    public decimal? InvoicewiseDiscountAmount { get; set; }
    [Column("overall_discount_value")]
    [Precision(18, 2)]
    public decimal? OverallDiscountValue { get; set; }
    [Column("overall_discount_type")]
    [MaxLength(20)]
    public string? OverallDiscountType { get; set; }
    [Column("cgst_amount")]
    [Precision(18, 2)]
    public decimal? CgstAmount { get; set; }

    [Column("sgst_amount")]
    [Precision(18, 2)]
    public decimal? SgstAmount { get; set; }

    [Column("igst_amount")]
    [Precision(18, 2)]
    public decimal? IgstAmount { get; set; }

    [Column("total_gst_amount")]
    [Precision(18, 2)]
    public decimal? TotalGstAmount { get; set; }

    [Column("gst_calculation_type")]
    [MaxLength(20)]
    public string? GstCalculationType { get; set; }

    [Column("is_inter_state_supply")]
    public bool IsInterStateSupply { get; set; } = false;

    [Column("Rec_Id")]
    public int RecId { get; set; }

    [Column("ledger_id")]
    public long? LedgerId { get; set; }

    [Column("is_inactive")]
    public bool IsInactive { get; set; } = false;

    // ── NEW: Approval ────────────────────────────────────────────────────
    [Column("is_approved")]
    public bool IsApproved { get; set; } = false;

    [Column("approved_by")]
    [MaxLength(100)]
    public string? ApprovedBy { get; set; }

    [Column("approved_date")]
    public DateTime? ApprovedDate { get; set; }

    // ── NEW: Locking ─────────────────────────────────────────────────────
    [Column("is_locked")]
    public bool IsLocked { get; set; } = false;

    [Column("locked_by")]
    [MaxLength(100)]
    public string? LockedBy { get; set; }

    [Column("locked_date")]
    public DateTime? LockedDate { get; set; }

    [Column("lock_reason")]
    [MaxLength(500)]
    public string? LockReason { get; set; }

    // ── NEW: Returns tracking ────────────────────────────────────────────
    [Column("total_returns")]
    [Precision(18, 2)]
    public decimal TotalReturns { get; set; } = 0;

    // ── NotMapped runtime fields (unchanged) ─────────────────────────────
    [NotMapped]
    [Precision(18, 2)]
    public decimal OutstandingDue { get; set; } = 0;

    [NotMapped]
    [Precision(18, 2)]
    public decimal AdvancePayment { get; set; } = 0;

    // ── Navigation properties (unchanged) ────────────────────────────────
    public TblCompanyImproved? Company { get; set; }

    [ForeignKey(nameof(CustomerId))]
    public TblCustomer? Customer { get; set; }

    [InverseProperty(nameof(TblSalesProductinfo.InvoiceHeader))]
    public ICollection<TblSalesProductinfo> SalesItems { get; set; } = new List<TblSalesProductinfo>();

    [NotMapped]
    public ICollection<TblCompanyDeclaration> Declarations { get; set; } = new List<TblCompanyDeclaration>();
}


