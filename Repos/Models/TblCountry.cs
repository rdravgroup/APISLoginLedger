using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace store_app_apis.Repos.Models
{
    [Table("tbl_country")]
    public class TblCountry
    {
        [Key]
        [Column("country_code")]
        [MaxLength(3)]
        public string CountryCode { get; set; }

        [Column("country_name")]
        [MaxLength(100)]
        public string CountryName { get; set; }

        [Column("is_active")]
        public bool IsActive { get; set; }
    }
}
