using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace store_app_apis.Repos.Models
{
    [Table("tbl_contact_us")]
    public class TblContactUs
    {
        [Key]
        [Column("Rec_Id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Rec_Id { get; set; }

        [Column("FullName")]
        [StringLength(50)]
        public string? FullName { get; set; }

        [Column("Email")]
        [StringLength(33)]
        [Unicode(false)]
        public string? Email { get; set; }

        [Column("CountryCode")]
        [StringLength(6)]
        [Unicode(false)]
        public string? CountryCode { get; set; }

        [Column("PhoneNumber")]
        [StringLength(20)]
        [Unicode(false)]
        public string? PhoneNumber { get; set; }

        [Column("ServiceId")]
        public int? ServiceId { get; set; }

        [Column("Message")]
        [StringLength(2000)]
        public string? Message { get; set; }

        [Column("Replied")]
        [StringLength(5)]
        [Unicode(false)]
        public string? Replied { get; set; } = "N";

        [Column("ReplyMessage")]
        [StringLength(2000)]
        public string? ReplyMessage { get; set; }

        [Column("ReplyDate", TypeName = "datetime")]
        public DateTime? ReplyDate { get; set; }

        [Column("create_date", TypeName = "datetime")]
        public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

        [Column("create_ip")]
        [StringLength(20)]
        public string? CreateIp { get; set; }
    }
}
