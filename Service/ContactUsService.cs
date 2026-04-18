using Microsoft.EntityFrameworkCore;
using store_app_apis.Modal;
using store_app_apis.Repos;
using store_app_apis.Repos.Models;

namespace store_app_apis.Service
{
    public class ContactUsService : IContactUsService
    {
        private readonly StoreAppContext _db;
        private readonly IEmailService _emailService;
        private readonly ILogger<ContactUsService> _logger;

        public ContactUsService(StoreAppContext db, IEmailService emailService, ILogger<ContactUsService> logger)
        {
            _db = db;
            _emailService = emailService;
            _logger = logger;
        }

        public async Task<Helper.APIResponse> CreateContactAsync(ContactUsRequest request, string createIp)
        {
            try
            {
                // basic validations
                var email = (request.Email ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(email)) return new Helper.APIResponse { Result = "fail", ErrorMessage = "Email is required" };
                if (email.Contains(',')) return new Helper.APIResponse { Result = "fail", ErrorMessage = "Email contains invalid characters" };
                if (email.Length > 33) return new Helper.APIResponse { Result = "fail", ErrorMessage = "Email must not exceed 33 characters" };
                try { var _ = new System.Net.Mail.MailAddress(email); } catch { return new Helper.APIResponse { Result = "fail", ErrorMessage = "Invalid email format" }; }

                var phone = (request.PhoneNumber ?? string.Empty).Trim();
                var digits = new string(phone.Where(char.IsDigit).ToArray());
                if (digits.Length != 10) return new Helper.APIResponse { Result = "fail", ErrorMessage = "Phone number must have 10 digits" };

                if (!string.IsNullOrWhiteSpace(request.FullName) && request.FullName.Length > 50)
                    return new Helper.APIResponse { Result = "fail", ErrorMessage = "Full name must not exceed 50 characters" };

                var contact = new TblContactUs
                {
                    FullName = request.FullName?.Trim(),
                    Email = email,
                    CountryCode = request.CountryCode?.Trim(),
                    PhoneNumber = digits,
                    ServiceId = request.ServiceId,
                    Message = request.Message,
                    CreateIp = createIp
                };

                _db.TblContactUs.Add(contact);
                await _db.SaveChangesAsync();

                return new Helper.APIResponse { Result = "pass", Data = new { RecId = contact.Rec_Id } };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating contact us entry");
                return new Helper.APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<IEnumerable<ContactUsDto>> ListContactsAsync()
        {
            var q = from c in _db.TblContactUs.AsNoTracking()
                    join s in _db.TblServiceOfInterests.AsNoTracking()
                        on c.ServiceId equals s.Rec_Id into svcJoin
                    from svc in svcJoin.DefaultIfEmpty()
                    orderby c.CreatedDate descending
                    select new ContactUsDto
                    {
                        RecId = c.Rec_Id,
                        FullName = c.FullName,
                        Email = c.Email,
                        CountryCode = c.CountryCode,
                        PhoneNumber = c.PhoneNumber,
                        ServiceId = c.ServiceId,
                        ServiceName = svc != null ? svc.Name : null,
                        Message = c.Message,
                        Replied = c.Replied,
                        ReplyMessage = c.ReplyMessage,
                        ReplyDate = c.ReplyDate,
                        CreatedDate = c.CreatedDate
                    };

            return await q.ToListAsync();
        }

        public async Task<Helper.APIResponse> ReplyContactAsync(int recId, string replyMessage, string repliedBy, string replyIp)
        {
            try
            {
                var entity = await _db.TblContactUs.FindAsync(recId);
                if (entity == null) return new Helper.APIResponse { Result = "fail", ErrorMessage = "Contact not found" };

                // send email reply
                var subject = $"Reply to your inquiry";
                var body = $"<p>Dear {System.Net.WebUtility.HtmlEncode(entity.FullName ?? entity.Email)},</p><p>{System.Net.WebUtility.HtmlEncode(replyMessage)}</p><p>Regards,<br/>Support Team</p>";

                var mail = new Modal.Mailrequest { ToEmail = entity.Email ?? string.Empty, Subject = subject, Body = body };
                await _emailService.SendEmail(mail);

                entity.Replied = "Y";
                entity.ReplyMessage = replyMessage;
                entity.ReplyDate = DateTime.UtcNow;
                await _db.SaveChangesAsync();

                return new Helper.APIResponse { Result = "pass" };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error replying to contact us entry");
                return new Helper.APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }
    }
}
