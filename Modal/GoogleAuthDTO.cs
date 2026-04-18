namespace store_app_apis.Modal
{
    /// <summary>
    /// DTO for Google OAuth authentication request
    /// </summary>
    public class GoogleAuthDTO
    {
        /// <summary>
        /// Google ID token received from frontend
        /// </summary>
        public string IdToken { get; set; } = string.Empty;
    }

    /// <summary>
    /// DTO for Google user information
    /// </summary>
    public class GoogleUserInfo
    {
        /// <summary>
        /// User's email address
        /// </summary>
        public string Email { get; set; } = string.Empty;
        
        /// <summary>
        /// User's full name
        /// </summary>
        public string Name { get; set; } = string.Empty;
        
        /// <summary>
        /// User's profile picture URL
        /// </summary>
        public string Picture { get; set; } = string.Empty;
        
        /// <summary>
        /// Google user ID
        /// </summary>
        public string GoogleId { get; set; } = string.Empty;
        
        /// <summary>
        /// User's given name
        /// </summary>
        public string GivenName { get; set; } = string.Empty;
        
        /// <summary>
        /// User's family name
        /// </summary>
        public string FamilyName { get; set; } = string.Empty;
        
        /// <summary>
        /// Verification status
        /// </summary>
        public bool VerifiedEmail { get; set; }
    }

    /// <summary>
    /// Response model for Google OAuth configuration
    /// </summary>
    public class GoogleAuthConfig
    {
        public string ClientId { get; set; } = string.Empty;
        public string ProjectId { get; set; } = string.Empty;
        public string AuthUri { get; set; } = string.Empty;
        public string TokenUri { get; set; } = string.Empty;
        public string AuthProviderX509CertUrl { get; set; } = string.Empty;
        public string[] JavaScriptOrigins { get; set; } = System.Array.Empty<string>();
    }
}
