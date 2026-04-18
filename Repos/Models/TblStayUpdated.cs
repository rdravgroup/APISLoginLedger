using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace store_app_apis.Repos.Models
{
    public class TblStayUpdated
    {
        [JsonIgnore]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        [Column("Rec_Id")]
        public int Rec_Id { get; set; }

        [Required]
        [Column("email")]
        public string Email { get; set; } = string.Empty;

        [Column("create_date")]
        public DateTime? CreateDate { get; set; }

        [Column("create_ip")]
        public string? CreateIp { get; set; }

        [Column("first_name")]
        public string? FirstName { get; set; }
    }
}
