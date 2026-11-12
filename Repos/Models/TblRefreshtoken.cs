using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace store_app_apis.Repos.Models;

[Table("tbl_refreshtoken")]
public partial class TblRefreshtoken
{
    [Key]
    [Column("id")]
    public long Id { get; set; }

    [Column("userid")]
    [StringLength(100)]
    [Unicode(false)]
    public string Userid { get; set; } = null!;

    [Column("tokenid")]
    [StringLength(64)]
    [Unicode(false)]
    public string? Tokenid { get; set; }

    [Column("refreshtoken")]
    [Unicode(false)]
    public string? Refreshtoken { get; set; }

    [Column("token_hash")]
    [StringLength(128)]
    [Unicode(false)]
    public string? TokenHash { get; set; }

    [Column("device_id")]
    [StringLength(64)]
    [Unicode(false)]
    public string? DeviceId { get; set; }

    [Column("device_info")]
    [StringLength(500)]
    [Unicode(false)]
    public string? DeviceInfo { get; set; }

    [Column("created_at")]
    public DateTime? CreatedAt { get; set; }

    [Column("expires_at")]
    public DateTime? ExpiresAt { get; set; }

    [Column("revoked_at")]
    public DateTime? RevokedAt { get; set; }

    [Column("is_revoked")]
    public bool? IsRevoked { get; set; }

    [Column("created_ip")]
    [StringLength(64)]
    [Unicode(false)]
    public string? CreatedIp { get; set; }
}
