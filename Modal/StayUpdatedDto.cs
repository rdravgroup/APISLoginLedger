namespace store_app_apis.Modal
{
    public class StayUpdatedDto
    {
        public string Email { get; set; } = string.Empty;
        public string? FirstName { get; set; }
        public DateTime? CreateDate { get; set; }
        public string? CreateIp { get; set; }
    }
}
