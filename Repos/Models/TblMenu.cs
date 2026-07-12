// api/Repos/Models/TblMenu.cs
// CHANGED: Added Parentcode, Menuicon, Displayorder — columns already exist in DB.
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace store_app_apis.Repos.Models;

[Table("tbl_menu")]
public partial class TblMenu
{
    [Key][Column("code")][MaxLength(50)]
    public string Code { get; set; } = null!;

    [Column("name")][MaxLength(200)]
    public string Name { get; set; } = null!;

    [Column("status")]
    public bool? Status { get; set; }

    [Column("create_date")]
    public DateTime? CreateDate { get; set; }

    [Column("update_date")]
    public DateTime? UpdateDate { get; set; }

    [Column("create_ip")][MaxLength(20)]
    public string? CreateIp { get; set; }

    [Column("update_ip")][MaxLength(20)]
    public string? UpdateIp { get; set; }

    // NEW — already in DB, now mapped
    [Column("menuicon")][MaxLength(100)]
    public string? MenuIcon { get; set; }

    [Column("displayorder")]
    public int? DisplayOrder { get; set; }

    [Column("parentcode")][MaxLength(50)]
    public string? Parentcode { get; set; }
}
