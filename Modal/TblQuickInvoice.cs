using System;
using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal
{
    public class TblQuickInvoice
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(50)]
        public string QuickInvoiceNumber { get; set; } = string.Empty; // e.g. QINV00000001

        public DateTime InvoiceDate { get; set; }

        [MaxLength(250)]
        public string? CustomerName { get; set; }

        // Store line items as JSON for simplicity
        public string? ItemsJson { get; set; }

        public decimal GrandTotal { get; set; }

        public DateTime CreatedAt { get; set; }
        [MaxLength(50)]
        public string? CompanyId { get; set; }
    }
}
