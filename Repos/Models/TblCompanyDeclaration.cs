using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace store_app_apis.Repos.Models;

[Table("tbl_company_declaration")]
public class TblCompanyDeclaration
{
    [Key]
    [Column("Rec_Id")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Rec_Id { get; set; }

    [Column("CompanyId")]
    [StringLength(20)]
    [Unicode(false)]
    public string CompanyId { get; set; } = string.Empty;

    [Column("Declaration")]
    [StringLength(500)]
    public string? Declaration { get; set; }

    [Column("Active")]
    [StringLength(5)]
    [Unicode(false)]
    public string? Active { get; set; }

    [Column("create_date", TypeName = "datetime")]
    public DateTime? CreatedDate { get; set; }

    [Column("update_date", TypeName = "datetime")]
    public DateTime? UpdatedDate { get; set; }

    [Column("create_ip")]
    [StringLength(20)]
    public string? CreateIp { get; set; }

    [Column("update_ip")]
    [StringLength(20)]
    public string? UpdateIp { get; set; }
}
