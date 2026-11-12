using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace store_app_apis.Modal
{
    /// <summary>
    /// Enhanced User DTO for GetAll and GetByCode endpoints
    /// Includes user details along with company information and additional fields
    /// </summary>
    public class UserDetailedDTO
    {
        // ========== USER FIELDS ==========
        public string Username { get; set; } = null!;
        public string Name { get; set; } = null!;
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public string? Role { get; set; }
        public bool? Isactive { get; set; }
        public bool? Islocked { get; set; }
        public bool MustChangePassword { get; set; }
        public int? FailAttempt { get; set; }
        public string? Address { get; set; }
        
        // Dates and audit fields
        public DateTime? CreateDate { get; set; }
        public DateTime? UpdateDate { get; set; }
        public DateTime? LastLoginDate { get; set; }
        public DateTime? PasswordChangedDate { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        
        // IP and access info
        public string? CreateIp { get; set; }
        public string? UpdateIp { get; set; }
        public string? LastIpAddress { get; set; }
        
        // Auth info
        public string? AuthProvider { get; set; }
        public string? GoogleId { get; set; }

        // ========== COMPANY FIELDS ==========
        public string? CompanyId { get; set; }
        
        // Company Details (joined from tbl_company)
        public CompanyBasicInfo? Company { get; set; }
    }

    /// <summary>
    /// Basic company information to be included in user details
    /// </summary>
    public class CompanyBasicInfo
    {
        [JsonPropertyName("companyId")]
        public string? CompanyId { get; set; }

        [JsonPropertyName("companyName")]
        public string? Name { get; set; }

        [JsonPropertyName("address")]
        public string? AddressDetails { get; set; }

        [JsonPropertyName("gstNumber")]
        public string? GstNumber { get; set; }

        [JsonPropertyName("countryCode")]
        public string? CountryCode { get; set; }

        [JsonPropertyName("countryName")]
        public string? CountryName { get; set; }

        [JsonPropertyName("stateCode")]
        public string? StateCode { get; set; }

        [JsonPropertyName("stateName")]
        public string? StateName { get; set; }

        [JsonPropertyName("bankName")]
        public string? BankName { get; set; }

        [JsonPropertyName("accountNumber")]
        public string? AccountNumber { get; set; }

        [JsonPropertyName("ifsc")]
        public string? IFSC { get; set; }

        [JsonPropertyName("accountAddress")]
        public string? AccountAddress { get; set; }

        [JsonPropertyName("mobileNo")]
        public string? MobileNo { get; set; }

        [JsonPropertyName("alternateMobile")]
        public string? AlternateMobile { get; set; }

        [JsonPropertyName("emailId")]
        public string? EmailId { get; set; }

        [JsonPropertyName("status")]
        public string? Status { get; set; }

        [JsonPropertyName("createdDate")]
        public DateTime? CreateDate { get; set; }

        [JsonPropertyName("updatedDate")]
        public DateTime? UpdateDate { get; set; }
    }
}
