using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using store_app_apis.Repos.Models;

[Table("tbl_sales_productinfo")]
[PrimaryKey(nameof(InvoiceYear), nameof(InvoiceNumber), nameof(ProductId))] // Composite primary key
public class TblSalesProductinfo
{
    [Column("invoice_year")]
    [Unicode(false)]
    [StringLength(4)]
    public string InvoiceYear { get; set; } = null!;

    [Column("invoice_number")]
    [Unicode(false)]
    [StringLength(20)]
    public string InvoiceNumber { get; set; } = null!;

    [Column("product_id")]
    [Unicode(false)]
    [StringLength(50)]
    public string ProductId { get; set; } = null!;

    [Column("quantity")]
    [Precision(18, 3)]
    public decimal? Quantity { get; set; }

    [Column("rate_with_tax")]
    [Precision(18, 3)]
    public decimal? RateWithTax { get; set; }
    [Column("rate_without_tax")]
    [Precision(18, 3)]
    public decimal? RateWithoutTax { get; set; }

    [Column("amount")]
    [Precision(18, 3)]
    public decimal? Amount { get; set; }
    [Column("item_discount_value")]
    [Precision(18, 2)]
    public decimal? ItemDiscountValue { get; set; }
    [Column("item_discount_type")]
    [StringLength(20)]
    public string? ItemDiscountType { get; set; }
[Column("taxable_amount")]
    [Precision(18, 3)]
    public decimal? TaxableAmount { get; set; }

    [Column("gst_rate")]
    [Precision(5, 2)]
    public decimal? GstRate { get; set; }

    [Column("cgst_rate")]
    [Precision(5, 2)]
    public decimal? CgstRate { get; set; }

    [Column("sgst_rate")]
    [Precision(5, 2)]
    public decimal? SgstRate { get; set; }

    [Column("igst_rate")]
    [Precision(5, 2)]
    public decimal? IgstRate { get; set; }

    [Column("cgst_amount")]
    [Precision(18, 2)]
    public decimal? CgstAmount { get; set; }

    [Column("sgst_amount")]
    [Precision(18, 2)]
    public decimal? SgstAmount { get; set; }

    [Column("igst_amount")]
    [Precision(18, 2)]
    public decimal? IgstAmount { get; set; }

    [Column("create_date")]
    public DateTime? CreateDate { get; set; }

    [Column("update_date")]
    public DateTime? UpdateDate { get; set; }

    [Column("create_ip")]
    [StringLength(20)]
    public string? CreateIp { get; set; }

    [Column("update_ip")]
    [StringLength(20)]
    public string? UpdateIp { get; set; }

    [Column("create_by")]
    [Unicode(false)]
    [StringLength(20)]
    public string? CreateBy { get; set; }

    [Column("update_by")]
    [Unicode(false)]
    [StringLength(20)]
    public string? UpdateBy { get; set; }

    [Column("Rec_ID")]
    public int RecId { get; set; }

    [Column("is_inactive")]
    public bool IsInactive { get; set; } = false; // Soft delete flag: true = marked as inactive/deleted by user

    // ✅ Navigation property with foreign key (InvoiceNumber)
    [ForeignKey(nameof(InvoiceNumber))]
    public TblInvoiceHeader InvoiceHeader { get; set; } = null!;

    // 📦 Navigation property to get product details from master table
    [ForeignKey(nameof(ProductId))]
    public TblProduct? Product { get; set; }
}



