using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace store_app_apis.Repos.Models
{
    [Table("tbl_payment_history")]
    public class TblPaymentHistory
    {
        [Key]
        [Column("Rec_Id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Rec_Id { get; set; }

        [Column("PaymentId")]
        public long? PaymentId { get; set; }

        [Column("GatewayName")][StringLength(50)]
        public string? GatewayName { get; set; }

        [Column("GatewayPaymentId")][StringLength(200)]
        public string? GatewayPaymentId { get; set; }

        [Column("GatewayOrderId")][StringLength(200)]
        public string? GatewayOrderId { get; set; }

        [Column("Status")][StringLength(50)]
        public string? Status { get; set; }

        [Column("Details")][StringLength(2000)]
        public string? Details { get; set; }

        [Column("CheckedAt", TypeName = "datetime")]
        public DateTime CheckedAt { get; set; } = DateTime.UtcNow;

        [Column("CreatedDate", TypeName = "datetime")]
        public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    }
}
