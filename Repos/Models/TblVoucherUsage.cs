using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace store_app_apis.Repos.Models;

[Table("tbl_voucher_usage")]
public class TblVoucherUsage
{
    [Key][Column("UsageId")][DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long UsageId { get; set; }

    [Column("VoucherId")][Required]
    public long VoucherId { get; set; }

    [Column("VoucherCode")][Required][StringLength(50)]
    public string VoucherCode { get; set; } = null!;

    [Column("CompanyId")][Required][StringLength(20)]
    public string CompanyId { get; set; } = null!;

    [Column("UsedByUsername")][StringLength(100)]
    public string? UsedByUsername { get; set; }

    [Column("UsedDate", TypeName="datetime")]
    public DateTime UsedDate { get; set; } = DateTime.UtcNow;

    [Column("DiscountApplied", TypeName="decimal(10,2)")]
    public decimal DiscountApplied { get; set; } = 0;

    [Column("OriginalAmount", TypeName="decimal(10,2)")]
    public decimal OriginalAmount { get; set; } = 0;

    [Column("FinalAmount", TypeName="decimal(10,2)")]
    public decimal FinalAmount { get; set; } = 0;

    [Column("FreeDaysGranted")]
    public int FreeDaysGranted { get; set; } = 0;

    [Column("PaymentId")]
    public long? PaymentId { get; set; }

    /// <summary>voucher | online | voucher+online</summary>
    [Column("ActivationMode")][StringLength(20)]
    public string ActivationMode { get; set; } = "voucher";

    [Column("AccessStartDate", TypeName="datetime")]
    public DateTime? AccessStartDate { get; set; }

    [Column("AccessExpiryDate", TypeName="datetime")]
    public DateTime? AccessExpiryDate { get; set; }

    [Column("IpAddress")][StringLength(45)]
    public string? IpAddress { get; set; }

    [Column("Notes")][StringLength(500)]
    public string? Notes { get; set; }

    [Column("IsCancelled")]
    public bool IsCancelled { get; set; } = false;

    [Column("IsActive")]
    public bool IsActive { get; set; } = true;

    // Navigation
    [ForeignKey("VoucherId")] public TblVoucher? Voucher { get; set; }
    [ForeignKey("CompanyId")] public TblCompanyImproved? Company { get; set; }
}
