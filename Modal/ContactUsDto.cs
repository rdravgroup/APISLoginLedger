using System;

namespace store_app_apis.Modal
{
    public class ContactUsDto
    {
        public int RecId { get; set; }
        public string? FullName { get; set; }
        public string? Email { get; set; }
        public string? CountryCode { get; set; }
        public string? PhoneNumber { get; set; }
        public int? ServiceId { get; set; }
        public string? ServiceName { get; set; }
        public string? Message { get; set; }
        public string? Replied { get; set; }
        public string? ReplyMessage { get; set; }
        public DateTime? ReplyDate { get; set; }
        public DateTime CreatedDate { get; set; }
    }
}
