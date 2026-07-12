using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace store_app_apis.Repos.Models
{
    [Table("tbl_payment_gateway")]
    public class TblPaymentGateway
    {
        [Key]
        [Column("Rec_Id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Rec_Id { get; set; }

        [Column("GatewayName")]
        [Required]
        [StringLength(50)]
        public string GatewayName { get; set; } = null!;

        [Column("DisplayName")]
        [StringLength(100)]
        public string? DisplayName { get; set; }

        [Column("IsEnabled")]
        public bool IsEnabled { get; set; } = true;

        [Column("ConfigJson")]
        [StringLength(2000)]
        public string? ConfigJson { get; set; }

        [Column("CreatedDate", TypeName = "datetime")]
        public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

        [Column("UpdatedDate", TypeName = "datetime")]
        public DateTime? UpdatedDate { get; set; }
    }
}
