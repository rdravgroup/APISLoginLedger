using System;
namespace store_app_apis.Modal
{
    public class PaymentGatewayDto
    {
        public int RecId { get; set; }
        public string? GatewayName { get; set; }
        public string? DisplayName { get; set; }
        public bool IsEnabled { get; set; }
    }

    public class UpdatePaymentGatewayRequest
    {
        public bool IsEnabled { get; set; }
    }
}
