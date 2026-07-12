namespace store_app_apis.Modal
{
    public class CompanySubscriptionStatus
    {
        public string CompanyId { get; set; }
        public string Name { get; set; }
        // DB uses BIGINT for payment id; use nullable long to avoid cast errors
        public long? PaymentId { get; set; }
        // Subscription view may return null values for dates when payment records are incomplete
        public DateTime? AccessStartDate { get; set; }
        public DateTime? AccessExpiryDate { get; set; }
        public string SubscriptionStatus { get; set; }
    }
}
