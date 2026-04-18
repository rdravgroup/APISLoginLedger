using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace store_app_apis.Modal
{
    /// <summary>
    /// Request model for mapping/assigning a company code to the authenticated user.
    /// This allows users to associate themselves with a specific company in the system.
    /// Accepts both 'CompanyCode' and 'CompanyId' property names for flexibility.
    /// </summary>
    public class MapCompanyCodeRequest
    {
        [Required(ErrorMessage = "Company code is required")]
        [StringLength(50, MinimumLength = 1, ErrorMessage = "Company code must be between 1 and 50 characters")]
        [JsonPropertyName("companyCode")]
        public string? CompanyCode { get; set; }
        
        // Alias property to accept 'companyId' from frontend
        [JsonPropertyName("companyId")]
        public string? CompanyId 
        { 
            get => CompanyCode;
            set => CompanyCode = value;
        }
        
        // Optional: when provided by a super_admin, map this target username instead of the caller
        [StringLength(100, ErrorMessage = "Username cannot exceed 100 characters")]
        [JsonPropertyName("username")]
        public string? Username { get; set; }
    }
}
