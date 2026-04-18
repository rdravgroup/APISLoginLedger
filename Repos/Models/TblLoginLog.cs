using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace store_app_apis.Repos.Models
{
    [Table("tbl_login_log")]
    public partial class TblLoginLog
    {
        [Key]
        [Column("LogId")]
        public long LogId { get; set; }

        [Column("UserId")]
        [StringLength(100)]
        [Unicode(false)]
        public string UserId { get; set; } = null!;

        [Column("Email")]
        [StringLength(255)]
        [Unicode(false)]
        public string Email { get; set; } = null!;

        [Column("CompanyId")]
        [StringLength(50)]
        [Unicode(false)]
        public string CompanyId { get; set; } = null!;

        [Column("UserRole")]
        [StringLength(50)]
        [Unicode(false)]
        public string? UserRole { get; set; }

        [Column("AuthMethod")]
        [StringLength(50)]
        [Unicode(false)]
        public string AuthMethod { get; set; } = null!;  // Password, OTP, Google

        [Column("LoginTime")]
        public DateTime LoginTime { get; set; }

        [Column("LogoutTime")]
        public DateTime? LogoutTime { get; set; }

        [Column("SessionDuration")]
        public int? SessionDuration { get; set; }  // Duration in seconds

        [Column("LoginIpAddress")]
        [StringLength(45)]
        [Unicode(false)]
        public string LoginIpAddress { get; set; } = null!;

        [Column("UserAgent")]
        [StringLength(500)]
        [Unicode(false)]
        public string? UserAgent { get; set; }

        [Column("Status")]
        [StringLength(20)]
        [Unicode(false)]
        public string Status { get; set; } = "Active";  // Active, LoggedOut, Expired, Forced

        [Column("DeviceInfo")]
        [StringLength(255)]
        [Unicode(false)]
        public string? DeviceInfo { get; set; }

        [Column("Remarks")]
        [StringLength(500)]
        [Unicode(false)]
        public string? Remarks { get; set; }

        [Column("CreatedAt")]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
