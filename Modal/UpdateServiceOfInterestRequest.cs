using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal
{
    public class UpdateServiceOfInterestRequest
    {
        [Required]
        public int RecId { get; set; }

        [Required]
        [StringLength(200)]
        public string Name { get; set; } = string.Empty;

        [StringLength(1000)]
        public string? Description { get; set; }

        [StringLength(5)]
        public string? Active { get; set; }
    }
}
