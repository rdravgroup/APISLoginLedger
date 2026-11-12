namespace store_app_apis.Modal
{
    public class TokenResponse
    {
        public string Token { get; set; } = string.Empty;
        public string RefreshToken { get; set; } = string.Empty;
        public string UserRole { get; set; } = string.Empty;
        public string? Username { get; set; }
        public string? Email { get; set; }
        public string? CompanyId { get; set; }
        public bool RequiresPasswordChange { get; set; }

    }
}


