using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace store_app_apis.Repos.Models
{
    /// <summary>
    /// EF Core entity for tbl_audit_log.
    /// Created by migration_tenant_hardening.sql
    /// </summary>
    [Table("tbl_audit_log")]
    public class TblAuditLog
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        [Column("AuditId")]
        public long AuditId { get; set; }

        /// <summary>CREATE | UPDATE | DELETE</summary>
        [Required, MaxLength(30)]
        [Column("Action")]
        public string Action { get; set; } = string.Empty;

        /// <summary>Invoice | Customer | Product</summary>
        [Required, MaxLength(50)]
        [Column("Entity")]
        public string Entity { get; set; } = string.Empty;

        [MaxLength(100)]
        [Column("EntityId")]
        public string? EntityId { get; set; }

        [MaxLength(100)]
        [Column("ActorUserId")]
        public string? ActorUserId { get; set; }

        [MaxLength(20)]
        [Column("ActorCompanyId")]
        public string? ActorCompanyId { get; set; }

        [MaxLength(20)]
        [Column("TargetCompanyId")]
        public string? TargetCompanyId { get; set; }

        /// <summary>1 when actor company differs from target company (super_admin cross-company action).</summary>
        [Column("IsCrossCompany")]
        public bool IsCrossCompany { get; set; }

        [Column("ActionTime")]
        public DateTime ActionTime { get; set; } = DateTime.UtcNow;

        [MaxLength(45)]
        [Column("IpAddress")]
        public string? IpAddress { get; set; }

        [Column("OldValues", TypeName = "nvarchar(max)")]
        public string? OldValues { get; set; }

        [Column("NewValues", TypeName = "nvarchar(max)")]
        public string? NewValues { get; set; }
    }
}
