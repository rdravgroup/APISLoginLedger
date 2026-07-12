using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace store_app_apis.Repos.Models;

[Table("tbl_voucher")]
public class TblVoucher
{
    [Key][Column("VoucherId")][DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long VoucherId { get; set; }

    [Column("VoucherCode")][Required][StringLength(50)]
    public string VoucherCode { get; set; } = null!;

    /// <summary>activation | discount | free_trial</summary>
    [Column("VoucherType")][StringLength(20)]
    public string VoucherType { get; set; } = "activation";

    /// <summary>percent | flat | free_days</summary>
    [Column("DiscountType")][StringLength(20)]
    public string DiscountType { get; set; } = "percent";

    [Column("DiscountValue", TypeName="decimal(10,2)")]
    public decimal DiscountValue { get; set; } = 0;

    [Column("FreeDays")]
    public int FreeDays { get; set; } = 0;

    /// <summary>annual|monthly|trial|null=all plans</summary>
    [Column("PlanRestriction")][StringLength(20)]
    public string? PlanRestriction { get; set; }

    [Column("MaxUses")]
    public int MaxUses { get; set; } = 1;   // 0 = unlimited

    [Column("UsedCount")]
    public int UsedCount { get; set; } = 0;

    [Column("IsActive")]
    public bool IsActive { get; set; } = true;

    [Column("IsEnabled")]
    public bool IsEnabled { get; set; } = true;

    [Column("ExpiryDate", TypeName="datetime")]
    public DateTime? ExpiryDate { get; set; }

    [Column("Description")][StringLength(500)]
    public string? Description { get; set; }

    [Column("Notes")][StringLength(1000)]
    public string? Notes { get; set; }

    [Column("CreatedDate", TypeName="datetime")]
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    [Column("CreatedBy")][StringLength(100)]
    public string? CreatedBy { get; set; }

    [Column("UpdatedDate", TypeName="datetime")]
    public DateTime? UpdatedDate { get; set; }

    [Column("UpdatedBy")][StringLength(100)]
    public string? UpdatedBy { get; set; }

    // Navigation
    public ICollection<TblVoucherUsage> Usages { get; set; } = new List<TblVoucherUsage>();
}
