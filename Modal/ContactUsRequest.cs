using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal
{
    public class ContactUsRequest
    {
        [Required]
        [StringLength(50, ErrorMessage = "Full name must not exceed 50 characters")]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [StringLength(33, ErrorMessage = "Email must not exceed 33 characters")]
        public string Email { get; set; } = string.Empty;

        [Required]
        [StringLength(6)]
        public string CountryCode { get; set; } = string.Empty; // e.g. +91

        [Required]
        [StringLength(20)]
        public string PhoneNumber { get; set; } = string.Empty; // expect 10 digits

        public int? ServiceId { get; set; }

        [StringLength(2000)]
        public string? Message { get; set; }
    }
}
