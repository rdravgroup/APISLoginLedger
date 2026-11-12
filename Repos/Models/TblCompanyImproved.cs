using Microsoft.EntityFrameworkCore;
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace store_app_apis.Repos.Models;

/// <summary>
/// Company Management Model
/// Stores company information with complete audit trail
/// Status-based soft delete (no hard deletion)
/// Maps to existing tbl_company table
/// </summary>
[Table("tbl_company")]
public class TblCompanyImproved
{
    // Identity column (auto-generated but not PK)
    [Column("Rec_Id")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Rec_Id { get; set; }

    [Key]
    [Column("CompanyId")]
    [StringLength(20)]
    [Unicode(false)]
    public string CompanyId { get; set; } = string.Empty;   // ✅ Required

    [Column("Name")]
    [StringLength(200)]
    [Required(ErrorMessage = "Company name is required")]
    public string Name { get; set; } = string.Empty;        // ✅ Required

    [Column("Status")]
    [StringLength(10)]
    [Unicode(false)]
    [Required(ErrorMessage = "Status is required")]
    public string Status { get; set; } = "active";          // ✅ Required

    // Contact Information
    [Column("email_id")]
    [StringLength(200)]
    [Required(ErrorMessage = "Email is required")]
    [EmailAddress(ErrorMessage = "Invalid email format")]
    public string EmailId { get; set; } = string.Empty;     // ✅ Required

    [Column("mobile_no")]
    [StringLength(20)]
    [Unicode(false)]
    [Required(ErrorMessage = "Mobile number is required")]
    public string MobileNo { get; set; } = string.Empty;    // ✅ Required

    [Column("altername_mobile")]
    [StringLength(20)]
    [Unicode(false)]
    public string? AlternateMobile { get; set; }            // ✅ Optional

    // Address Details
    [Column("address_details")]
    [StringLength(500)]
    [Required(ErrorMessage = "Address is required")]
    public string AddressDetails { get; set; } = string.Empty; // ✅ Required

    [Column("country_code")]
    [StringLength(3)]
    [Unicode(false)]
    [Required(ErrorMessage = "Country code is required")]
    public string CountryCode { get; set; } = string.Empty; // ✅ Required

    [Column("country_name")]
    [StringLength(100)]
    [Required(ErrorMessage = "Country name is required")]
    public string CountryName { get; set; } = string.Empty; // ✅ Required

    [Column("state_code")]
    [StringLength(3)]
    [Unicode(false)]
    [Required(ErrorMessage = "State code is required")]
    public string StateCode { get; set; } = string.Empty;   // ✅ Required

    [Column("state_name")]
    [StringLength(100)]
    [Required(ErrorMessage = "State name is required")]
    public string StateName { get; set; } = string.Empty;   // ✅ Required

    // Tax & Compliance
    [Column("gst_number")]
    [StringLength(200)]
    [Unicode(false)]
    [Required(ErrorMessage = "GST number is required")]
    public string GstNumber { get; set; } = string.Empty;   // ✅ Required

    // Bank Details
    [Column("bank_name")]
    [StringLength(100)]
    public string? BankName { get; set; }                   // ✅ Optional

    [Column("account_number")]
    [StringLength(100)]
    [Unicode(false)]
    public string? AccountNumber { get; set; }              // ✅ Optional

    [Column("ifsc")]
    [StringLength(100)]
    [Unicode(false)]
    public string? Ifsc { get; set; }                       // ✅ Optional

    [Column("account_address")]
    [StringLength(200)]
    public string? AccountAddress { get; set; }             // ✅ Optional
    [Column("sales_invoice_rate_mode")]
    [StringLength(20)]
    [Unicode(false)]
    public string SalesInvoiceRateMode { get; set; } = "without_tax";

    [Column("default_product_category_code")]
    [StringLength(50)]
    [Unicode(false)]
    public string? DefaultProductCategoryCode { get; set; }

    [Column("invoice_display_number_mode")]
    [StringLength(10)]
    [Unicode(false)]
    public string InvoiceDisplayNumberMode { get; set; } = "manual";

    [Column("invoice_display_number_prefix")]
    [StringLength(10)]
    [Unicode(false)]
    public string? InvoiceDisplayNumberPrefix { get; set; }

    [Column("discount_mode")]
    [StringLength(20)]
    [Unicode(false)]
    public string DiscountMode { get; set; } = "none";

    [Column("discount_type")]
    [StringLength(20)]
    [Unicode(false)]
    public string DiscountType { get; set; } = "percentage";

    [Column("discount_value")]
    [Precision(18, 2)]
    public decimal DiscountValue { get; set; } = 0m;

    [Column("currency_number_format")]
    [StringLength(10)]
    [Unicode(false)]
    public string CurrencyNumberFormat { get; set; } = "en-IN";

    [Column("invoice_pdf_file_name_format")]
    [StringLength(30)]
    [Unicode(false)]
    public string InvoicePdfFileNameFormat { get; set; } = "company_year_display";

    [Column("show_action_preview")] public bool ShowActionPreview { get; set; } = true;
    [Column("show_action_pdf")] public bool ShowActionPdf { get; set; } = true;
    [Column("show_action_pos_print")] public bool ShowActionPosPrint { get; set; } = true;
    [Column("show_action_pos_preview")] public bool ShowActionPosPreview { get; set; } = true;
    [Column("show_action_email")] public bool ShowActionEmail { get; set; } = true;
    [Column("show_action_whatsapp")] public bool ShowActionWhatsApp { get; set; } = true;
    [Column("show_action_statement")] public bool ShowActionStatement { get; set; } = true;

    // Audit Trail
    [Column("create_date", TypeName = "datetime")]
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    [Column("update_date", TypeName = "datetime")]
    public DateTime? UpdatedDate { get; set; }              // ✅ Optional

    [Column("create_ip")]
    [StringLength(20)]
    public string? CreateIp { get; set; }                   // ✅ Optional

    [Column("update_ip")]
    [StringLength(20)]
    public string? UpdateIp { get; set; }                   // ✅ Optional

    // Computed Column (persisted in database)
    [Column("UniqueKeyID")]
    [StringLength(30)]
    [DatabaseGenerated(DatabaseGeneratedOption.Computed)]
    public string? UniqueKeyID { get; private set; }        // ✅ Optional
}
