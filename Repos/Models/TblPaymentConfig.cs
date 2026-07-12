using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace store_app_apis.Repos.Models;

[Table("tbl_payment_config")]
public class TblPaymentConfig
{
    [Key][Column("Id")][DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("ConfigKey")][Required][StringLength(100)]
    public string ConfigKey { get; set; } = null!;

    [Column("ConfigValue")][Required][StringLength(500)]
    public string ConfigValue { get; set; } = null!;

    [Column("DisplayLabel")][StringLength(200)]
    public string? DisplayLabel { get; set; }

    [Column("DataType")][StringLength(20)]
    public string DataType { get; set; } = "string";

    [Column("IsActive")]
    public bool IsActive { get; set; } = true;

    [Column("Description")][StringLength(500)]
    public string? Description { get; set; }

    [Column("CreatedDate", TypeName="datetime")]
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    [Column("UpdatedDate", TypeName="datetime")]
    public DateTime? UpdatedDate { get; set; }

    [Column("UpdatedBy")][StringLength(100)]
    public string? UpdatedBy { get; set; }
}
