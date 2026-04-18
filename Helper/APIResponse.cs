namespace store_app_apis.Helper
{
    public class APIResponse
    {
        public int responseCode { get; set; }   
        public string Result { get; set; } = string.Empty;
        public string ErrorMessage { get; set; } = string.Empty;
        public object? Data { get; set; }    // Added to hold actual response data
    }
}
