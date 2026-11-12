using Microsoft.Extensions.Options;
using store_app_apis.Modal;
using store_app_apis.Service;
using MimeKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Serilog;

namespace store_app_apis.Container
{
    public class EmailService : IEmailService
    {
        private readonly EmailSettings _emailSettings;

        public EmailService(IOptions<EmailSettings> emailSettings)
        {
            _emailSettings = emailSettings.Value;
        }

        public async Task SendEmail(Mailrequest mailrequest)
        {
            try
            {
                var email = new MimeMessage();
                email.Sender = MailboxAddress.Parse(_emailSettings.Email);
                email.From.Add(new MailboxAddress(_emailSettings.DisplayName ?? "Billing ERP", _emailSettings.Email));
                email.To.Add(MailboxAddress.Parse(mailrequest.ToEmail));
                email.Subject = mailrequest.Subject;

                var builder = new BodyBuilder();
                if (mailrequest.IsBodyHtml)
                    builder.HtmlBody = mailrequest.Body;
                else
                    builder.TextBody = mailrequest.Body;

                if (mailrequest.Attachments != null)
                {
                    foreach (var attachment in mailrequest.Attachments.Where(a => a != null && a.Content != null && a.Content.Length > 0))
                    {
                        var mimePart = new MimePart(attachment.ContentType)
                        {
                            Content = new MimeContent(new MemoryStream(attachment.Content), ContentEncoding.Default),
                            ContentDisposition = new ContentDisposition(ContentDisposition.Attachment),
                            ContentTransferEncoding = ContentEncoding.Base64,
                            FileName = attachment.FileName
                        };
                        builder.Attachments.Add(mimePart);
                    }
                }

                email.Body = builder.ToMessageBody();

                using var smtp = new SmtpClient();
                smtp.Connect(_emailSettings.Host, _emailSettings.Port, SecureSocketOptions.StartTls);
                smtp.Authenticate(_emailSettings.Email, _emailSettings.Password);
                await smtp.SendAsync(email);
                smtp.Disconnect(true);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Error sending email to {ToEmail}", mailrequest.ToEmail);
                throw;
            }
        }
    }
}
