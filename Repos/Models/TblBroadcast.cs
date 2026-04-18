using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace store_app_apis.Repos.Models
{
    public class TblBroadcast
    {
        [JsonIgnore]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        [Column("Rec_Id")]
        public int Rec_Id { get; set; }

        [Column("subject")]
        public string Subject { get; set; } = string.Empty;

        [Column("body")]
        public string? Body { get; set; }

        [Column("created_date")]
        public DateTime? CreatedDate { get; set; }

        [Column("created_by")]
        public string? CreatedBy { get; set; }

        [Column("total_recipients")]
        public int? TotalRecipients { get; set; }

        [Column("success_count")]
        public int? SuccessCount { get; set; }

        [Column("failure_count")]
        public int? FailureCount { get; set; }

        [Column("duration_ms")]
        public int? DurationMs { get; set; }

        [Column("error_summary")]
        public string? ErrorSummary { get; set; }
    }
}
