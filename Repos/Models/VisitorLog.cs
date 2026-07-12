using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace store_app_apis.Repos.Models
{
    [Table("VisitorLogs")]
    public class VisitorLog
    {
        [Key]
        [Column("Id")]
        public long Id { get; set; }

        [Required]
        [Column("SessionId")]
        [StringLength(64)]
        public string SessionId { get; set; } = string.Empty;

        [Column("IsNewSession")]
        public bool IsNewSession { get; set; }

        [Column("PageUrl")]
        [StringLength(256)]
        public string? PageUrl { get; set; }

        [Column("Referrer")]
        [StringLength(512)]
        public string? Referrer { get; set; }

        [Column("UserAgent")]
        [StringLength(512)]
        public string? UserAgent { get; set; }

        [Column("IpAddress")]
        [StringLength(64)]
        public string? IpAddress { get; set; }

        [Column("VisitedAt", TypeName = "datetime2")]
        public DateTime VisitedAt { get; set; } = DateTime.UtcNow;

        [Column("IsBot")]
        public bool IsBot { get; set; }
    }
}
