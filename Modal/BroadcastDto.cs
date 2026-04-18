namespace store_app_apis.Modal
{
    public class BroadcastDto
    {
        public int Id { get; set; }
        public string Subject { get; set; } = string.Empty;
        public DateTime? CreatedDate { get; set; }
        public int? TotalRecipients { get; set; }
        public int? SuccessCount { get; set; }
        public int? FailureCount { get; set; }
        public int? DurationMs { get; set; }
    }
}
