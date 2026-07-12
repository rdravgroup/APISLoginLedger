namespace store_app_apis.Modal
{
    public class AiChatUserContext
    {
        public string? TokenCompanyId { get; set; }
        public string? RequestedCompanyId { get; set; }
        public string UserId { get; set; } = "system";
        public string IpAddress { get; set; } = "0.0.0.0";
        public string Role { get; set; } = string.Empty;
        public bool IsSuperAdmin { get; set; }
        public bool IsSuperDuperAdmin { get; set; }

        public bool CanWrite => !IsSuperDuperAdmin;

        public string? EffectiveCompanyIdForRead => IsSuperAdmin
            ? (!string.IsNullOrWhiteSpace(RequestedCompanyId) ? RequestedCompanyId : null)
            : TokenCompanyId;

        public string? EffectiveCompanyIdForWrite => IsSuperAdmin
            ? RequestedCompanyId
            : TokenCompanyId;
    }
}
