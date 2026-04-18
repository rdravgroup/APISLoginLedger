using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace store_app_apis.Repos.Models
{
    [Table("tbl_state")]
    public class TblState
    {
        [Key]
        [Column("state_code")]
        [MaxLength(3)]
        public string StateCode { get; set; }

        [Column("state_name")]
        [MaxLength(100)]
        public string StateName { get; set; }

        [Column("country_code")]
        [MaxLength(3)]
        public string CountryCode { get; set; }

        [Column("is_active")]
        public bool IsActive { get; set; }
    }
}
