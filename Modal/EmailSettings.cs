namespace store_app_apis.Modal
{
    public class EmailSettings
    {
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string Host { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public int Port { get; set; }

        //public string SmtpServer { get; set; }
        //public int SmtpPort { get; set; }
        //public string SmtpUser { get; set; }
        //public string SmtpPass { get; set; }
        //public string FromEmail { get; set; }
        //public string FromName { get; set; }
        //public bool EnableSsl { get; set; }
        //public bool UseDefaultCredentials { get; set; }
        //public bool IsBodyHtml { get; set; }
    }
}
