namespace store_app_apis.Modal
{
    public class AiChatResponse
    {
        public string Message { get; set; } = string.Empty;
        public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
    }
}
