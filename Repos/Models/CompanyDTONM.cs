using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace store_app_apis.Repos.Models
{
    public class CompanyDTONM
    {
        [Key]
        [Column("CompanyId")]
        public string CompanyId { get; set; }

        [Column("Name")]
        public string Name { get; set; }

        [Column("address_details")]
        public string? AddressDetails { get; set; }  // ✅ Nullable

        [Column("gst_number")]
        public string? GstNumber { get; set; }  // ✅ Nullable

        [Column("country_code")]
        public string? CountryCode { get; set; }  // ✅ Nullable

        [Column("country_name")]
        public string? CountryName { get; set; }  // ✅ Nullable

        [Column("state_code")]
        public string? StateCode { get; set; }  // ✅ Nullable

        [Column("state_name")]
        public string? StateName { get; set; }  // ✅ Nullable

        [Column("account_number")]
        public string? AccountNumber { get; set; }  // ✅ Nullable

        [Column("ifsc")]
        public string? Ifsc { get; set; }  // ✅ Nullable

        [Column("account_address")]
        public string? AccountAddress { get; set; }  // ✅ Nullable

        [Column("email_id")]
        public string? EmailId { get; set; }  // ✅ Nullable

        [Column("mobile_no")]
        public string? MobileNo { get; set; }  // ✅ Nullable

        [Column("bank_name")]
        public string? BankName { get; set; }  // ✅ Nullable

        [Column("altername_mobile")]
        public string? AlternateMobile { get; set; }  // ✅ Nullable

        [Column("UniqueKeyID")]
        public string? UniqueKeyID { get; set; }  // ✅ Nullable

        [Column("Status")]
        public string? Status { get; set; }  // ✅ Nullable

        [Column("created_date")]
        public DateTime CreatedDate { get; set; }

        [Column("updated_date")]
        public DateTime? UpdatedDate { get; set; }  // ✅ Nullable

        [Column("created_by")]
        public string? CreatedBy { get; set; }  // ✅ Nullable

        [Column("updated_by")]
        public string? UpdatedBy { get; set; }  // ✅ Nullable

        [Column("created_ip")]
        public string? CreatedIp { get; set; }  // ✅ Nullable

        [Column("updated_ip")]
        public string? UpdatedIp { get; set; }  // ✅ Nullable
    }
}