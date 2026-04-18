using System.ComponentModel.DataAnnotations;

namespace store_app_apis.Modal
{
    /// <summary>
    /// User Profile Update Request
    /// ⚠️ Note: Email CANNOT be changed - it's the login identifier
    /// Only Name, Phone, and Address can be updated
    /// Username field is optional - if not provided, updates the current user's profile
    /// </summary>
    public class UserProfileUpdateRequest
    {
        /// <summary>
        /// Optional: Target username to update. If not provided, updates current user.
        /// Only higher-level roles can update other users' profiles.
        /// </summary>
        [StringLength(50)]
        public string? Username { get; set; }

        /// <summary>
        /// Optional: If provided, will attempt to change the target user's username to this value.
        /// Only allowed when updating your own profile or when the requester has sufficient role.
        /// </summary>
        [StringLength(50)]
        public string? NewUsername { get; set; }

        [StringLength(100)]
        public string? Name { get; set; }

        [Phone(ErrorMessage = "Invalid phone number")]
        [StringLength(20)]
        public string? Phone { get; set; }

        [StringLength(250)]
        public string? Address { get; set; }
    }
}
