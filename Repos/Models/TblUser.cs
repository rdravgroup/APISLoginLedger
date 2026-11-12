using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

[Table("tbl_user")]
public partial class TblUser
{
    [Column("address")]
    [StringLength(250)]
    [Unicode(false)]
    public string? Address { get; set; }

    [Column("username")]
    [StringLength(50)]
    [Unicode(false)]
    public string? Username { get; set; }   // keep as a normal column, not PK

    [Column("name")]
    [StringLength(250)]
    [Unicode(false)]
    public string Name { get; set; } = null!;

    [Key]   // <-- make Email the primary key
    [Column("email")]
    [StringLength(100)]
    [Unicode(false)]
    public string Email { get; set; } = null!;

    [Column("phone")]
    [StringLength(20)]
    [Unicode(false)]
    public string? Phone { get; set; }

    [Column("companyid")]
    [StringLength(50)]
    [Unicode(false)]
    public string? CompanyId { get; set; }

    [Column("password")]
    [StringLength(255)]   // match DB schema (varchar(255))
    [Unicode(false)]
    public string? Password { get; set; }

    [Column("isactive")]
    public bool? Isactive { get; set; }

    [Column("role")]
    [StringLength(50)]
    [Unicode(false)]
    public string? Role { get; set; }

    [Column("islocked")]
    public bool? Islocked { get; set; }

    [Column("failattempt")]
    public int? Failattempt { get; set; }

    [Column("google_id")]
    [StringLength(100)]
    [Unicode(false)]
    public string? GoogleId { get; set; }

    [Column("PasswordHash")]
    public string? PasswordHash { get; set; }

    [Column("AuthProvider")]
    [StringLength(50)]
    [Unicode(false)]
    public string? AuthProvider { get; set; }

    [Column("CreatedAt")]
    public DateTime? CreatedAt { get; set; }

    [Column("UpdatedAt")]
    public DateTime? UpdatedAt { get; set; }

    [Column("must_change_password")]
    public bool MustChangePassword { get; set; }
    [Column("pin_hash")]
    [StringLength(255)]
    [Unicode(false)]
    public string? PinHash { get; set; }

    [Column("pin_salt")]
    [StringLength(255)]
    [Unicode(false)]
    public string? PinSalt { get; set; }

    [Column("pin_updated_at")]
    public DateTime? PinUpdatedAt { get; set; }
}
