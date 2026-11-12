// api/Repos/Models/TblSalesReturn.cs
// EF Core entities for tbl_sales_return and tbl_sales_return_item.
// Added as part of the Sales Return / Credit Note feature.

using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace store_app_apis.Repos.Models
{
    [Table("tbl_sales_return")]
    public class TblSalesReturn
    {
        [Key]
        [Column("return_no")]
        [MaxLength(30)]
        public string ReturnNo { get; set; } = null!;

        [Column("company_id")]
        [MaxLength(20)]
        public string CompanyId { get; set; } = null!;

        [Column("customer_id")]
        [MaxLength(20)]
        public string CustomerId { get; set; } = null!;

        [Column("invoice_number")]
        [MaxLength(20)]
        public string InvoiceNumber { get; set; } = null!;

        [Column("return_date")]
        public DateTime ReturnDate { get; set; }

        /// <summary>"credit" = credit note only; "refund" = also auto-create credit payment record.</summary>
        [Column("return_type")]
        [MaxLength(20)]
        public string ReturnType { get; set; } = "credit";

        [Column("reason")]
        [MaxLength(500)]
        public string? Reason { get; set; }

        [Column("status")]
        [MaxLength(20)]
        public string Status { get; set; } = "approved";

        [Column("subtotal")]
        [Precision(18, 2)]
        public decimal Subtotal { get; set; }

        [Column("total_gst_amount")]
        [Precision(18, 2)]
        public decimal TotalGstAmount { get; set; }

        [Column("grand_total")]
        [Precision(18, 2)]
        public decimal GrandTotal { get; set; }

        [Column("credit_note_no")]
        [MaxLength(30)]
        public string? CreditNoteNo { get; set; }

        [Column("remark")]
        [MaxLength(500)]
        public string? Remark { get; set; }

        [Column("create_by")]
        [MaxLength(100)]
        public string? CreateBy { get; set; }

        [Column("create_date")]
        public DateTime CreateDate { get; set; } = DateTime.UtcNow;

        [Column("create_ip")]
        [MaxLength(45)]
        public string? CreateIp { get; set; }

        [Column("refund_date")]
        public DateTime? RefundDate { get; set; }

        [Column("payment_mode")]
        [MaxLength(30)]
        public string? PaymentMode { get; set; }

        [Column("bank_name")]
        [MaxLength(100)]
        public string? BankName { get; set; }

        [Column("bank_ref")]
        [MaxLength(100)]
        public string? BankRef { get; set; }

        [Column("cheque_no")]
        [MaxLength(50)]
        public string? ChequeNo { get; set; }

        [Column("cheque_date")]
        public DateTime? ChequeDate { get; set; }

        public ICollection<TblSalesReturnItem> Items { get; set; } = new List<TblSalesReturnItem>();
    }

    [Table("tbl_sales_return_item")]
    public class TblSalesReturnItem
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        [Column("rec_id")]
        public long RecId { get; set; }

        [Column("return_no")]
        [MaxLength(30)]
        public string ReturnNo { get; set; } = null!;

        [Column("product_id")]
        [MaxLength(50)]
        public string ProductId { get; set; } = null!;

        [Column("product_name")]
        [MaxLength(300)]
        public string? ProductName { get; set; }

        [Column("quantity")]
        [Precision(18, 3)]
        public decimal Quantity { get; set; }

        [Column("rate")]
        [Precision(18, 4)]
        public decimal Rate { get; set; }

        [Column("taxable_amount")]
        [Precision(18, 2)]
        public decimal TaxableAmount { get; set; }

        [Column("gst_rate")]
        [Precision(5, 2)]
        public decimal GstRate { get; set; }

        [Column("gst_amount")]
        [Precision(18, 2)]
        public decimal GstAmount { get; set; }

        [Column("total_amount")]
        [Precision(18, 2)]
        public decimal TotalAmount { get; set; }

        [ForeignKey(nameof(ReturnNo))]
        public TblSalesReturn? SalesReturn { get; set; }
    }
}
