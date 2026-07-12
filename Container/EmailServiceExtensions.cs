using store_app_apis.Modal;
using store_app_apis.Service;
namespace store_app_apis.Container;

/// <summary>
/// Gives PaymentService a simple SendEmailAsync(to, subject, body) call
/// without changing the existing IEmailService interface.
/// </summary>
public static class EmailServiceExtensions
{
    public static Task SendEmailAsync(this IEmailService svc, string to, string subject, string body)
        => svc.SendEmail(new Mailrequest { ToEmail = to, Subject = subject, Body = body });
}
