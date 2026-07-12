using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace store_app_apis.Repos.Models;

[Table("tbl_subscription_payment")]
public class TblSubscriptionPayment
{
    [Key][Column("PaymentId")][DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long PaymentId { get; set; }

    [Column("CompanyId")][Required][StringLength(20)]
    public string CompanyId { get; set; } = null!;

    [Column("UserId")][StringLength(100)]
    public string? UserId { get; set; }

    [Column("Gateway")][StringLength(30)]
    public string Gateway { get; set; } = "razorpay";

    [Column("GatewayOrderId")][StringLength(200)]
    public string? GatewayOrderId { get; set; }

    [Column("GatewayPaymentId")][StringLength(200)]
    public string? GatewayPaymentId { get; set; }

    [Column("GatewaySignature")][StringLength(500)]
    public string? GatewaySignature { get; set; }

    [Column("Amount", TypeName = "decimal(10,2)")]
    public decimal Amount { get; set; }

    [Column("Currency")][StringLength(5)]
    public string Currency { get; set; } = "INR";

    [Column("PlanName")][StringLength(50)]
    public string PlanName { get; set; } = "annual";

    [Column("PlanDurationDays")]
    public int PlanDurationDays { get; set; } = 365;

    [Column("PaymentStatus")][StringLength(20)]
    public string PaymentStatus { get; set; } = "pending";

    [Column("VerificationStatus")][StringLength(20)]
    public string VerificationStatus { get; set; } = "pending";

    [Column("FailureReason")][StringLength(500)]
    public string? FailureReason { get; set; }

    [Column("PaymentDate", TypeName="datetime")]
    public DateTime? PaymentDate { get; set; }

    [Column("AccessStartDate", TypeName="datetime")]
    public DateTime? AccessStartDate { get; set; }

    [Column("AccessExpiryDate", TypeName="datetime")]
    public DateTime? AccessExpiryDate { get; set; }

    [Column("ExpiryReminderSent")]
    public bool ExpiryReminderSent { get; set; } = false;

    [Column("ReminderSentDate", TypeName="datetime")]
    public DateTime? ReminderSentDate { get; set; }

    [Column("CreatedDate", TypeName="datetime")]
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    [Column("UpdatedDate", TypeName="datetime")]
    public DateTime? UpdatedDate { get; set; }

    [Column("CreateIp")][StringLength(45)]
    public string? CreateIp { get; set; }

    [Column("Notes")][StringLength(1000)]
    public string? Notes { get; set; }

    [ForeignKey("CompanyId")]
    public TblCompanyImproved? Company { get; set; }
}
