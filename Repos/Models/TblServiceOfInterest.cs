using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace store_app_apis.Repos.Models
{
    [Table("tbl_service_of_interest")]
    public class TblServiceOfInterest
    {
        [Key]
        [Column("Rec_Id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Rec_Id { get; set; }

        [Column("Name")]
        [StringLength(200)]
        public string? Name { get; set; }

        [Column("Description")]
        [StringLength(1000)]
        public string? Description { get; set; }

        [Column("Active")]
        [StringLength(5)]
        [Unicode(false)]
        public string? Active { get; set; } = "Y";

        [Column("create_date", TypeName = "datetime")]
        public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

        [Column("update_date", TypeName = "datetime")]
        public DateTime? UpdatedDate { get; set; }

        [Column("create_ip")]
        [StringLength(20)]
        public string? CreateIp { get; set; }

        [Column("update_ip")]
        [StringLength(20)]
        public string? UpdateIp { get; set; }
    }
}
