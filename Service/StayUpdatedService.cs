using Microsoft.EntityFrameworkCore;
using store_app_apis.Modal;
using store_app_apis.Repos;
using store_app_apis.Repos.Models;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using System.Threading;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Net;

namespace store_app_apis.Service
{
    public class StayUpdatedService : IStayUpdatedService
    {
        private readonly StoreAppContext _db;
        private readonly IEmailService _emailService;
        private readonly IEmailTemplateService _templateService;
        private readonly ILogger<StayUpdatedService> _logger;

        public StayUpdatedService(StoreAppContext db, IEmailService emailService, IEmailTemplateService templateService, ILogger<StayUpdatedService> logger)
        {
            _db = db;
            _emailService = emailService;
            _templateService = templateService;
            _logger = logger;
        }

        public async Task SubscribeAsync(string email, string ip, string? firstName = null)
        {
            if (string.IsNullOrWhiteSpace(email))
                throw new ArgumentException("Email is required", nameof(email));

            var normalized = email.Trim().ToLowerInvariant();

            var exists = await _db.TblStayUpdateds.AnyAsync(s => s.Email.ToLower() == normalized);
            if (!exists)
            {
                var entity = new TblStayUpdated
                {
                    Email = normalized,
                    CreateIp = ip,
                    FirstName = string.IsNullOrWhiteSpace(firstName) ? null : firstName.Trim(),
                    CreateDate = DateTime.UtcNow
                };

                _db.TblStayUpdateds.Add(entity);
                await _db.SaveChangesAsync();

                // Send confirmation email
                try
                {
                    var displayName = !string.IsNullOrWhiteSpace(firstName) ? firstName : GetFriendlyNameFromEmail(email);
                    var subject = _templateService.GenerateSubscriptionEmailSubject();
                    var unsubscribeUrl = $"https://rnstore.runasp.net/api/stayupdated/unsubscribe?email={Uri.EscapeDataString(email)}";
                    var body = _templateService.GenerateSubscriptionEmailBody(displayName, ctaUrl: "https://codexclear.com", unsubscribeUrl: unsubscribeUrl, fallbackEmail: email);
                    var mail = new Modal.Mailrequest
                    {
                        ToEmail = email,
                        Subject = subject,
                        Body = body
                    };

                    await _emailService.SendEmail(mail);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to send confirmation email to {Email}", email);
                }
            }
            else
            {
                // Already subscribed - no action but log
                _logger.LogInformation("Email {Email} already subscribed", email);
            }
        }

        public async Task<bool> IsSubscribedAsync(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
                return false;
            var normalized = email.Trim().ToLowerInvariant();
            return await _db.TblStayUpdateds.AnyAsync(s => s.Email.ToLower() == normalized);
        }

        public async Task<IEnumerable<StayUpdatedDto>> GetAllAsync()
        {
            var list = await _db.TblStayUpdateds
                .AsNoTracking()
                .OrderByDescending(s => s.CreateDate)
                .Select(s => new StayUpdatedDto
                {
                    Email = s.Email,
                    FirstName = s.FirstName,
                    CreateDate = s.CreateDate,
                    CreateIp = s.CreateIp
                })
                .ToListAsync();

            return list;
        }

        public async Task SendBroadcastAsync(string subject, string body)
        {
            if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(body))
                throw new ArgumentException("Subject and body are required");

            var emails = await _db.TblStayUpdateds
                .AsNoTracking()
                .Select(s => s.Email)
                .Where(e => !string.IsNullOrWhiteSpace(e))
                .Distinct()
                .ToListAsync();

            // Create broadcast record (capture initial metadata)
            var broadcast = new TblBroadcast
            {
                Subject = subject.Length > 200 ? subject[..200] : subject,
                Body = body,
                CreatedDate = DateTime.UtcNow,
                TotalRecipients = emails.Count
            };

            _db.TblBroadcasts.Add(broadcast);
            await _db.SaveChangesAsync();

            var sw = Stopwatch.StartNew();
            var failures = new ConcurrentBag<(string Email, string Error)>();
            int success = 0;

            // Throttle parallel sends to avoid overwhelming SMTP server
            var throttler = new SemaphoreSlim(10);

            var sendTasks = emails.Select(async toEmail =>
            {
                await throttler.WaitAsync();
                try
                {
                    // Personalize broadcast message per recipient
                    var name = GetFriendlyNameFromEmail(toEmail);
                    var unsubscribeUrl = $"https://rnstore.runasp.net/api/stayupdated/unsubscribe?email={Uri.EscapeDataString(toEmail)}";
                    // Convert plain text body to simple HTML (preserve paragraphs and bullets)
                    var messageHtml = ConvertPlainTextToHtml(body);
                    var wrappedBody = _templateService.GenerateBroadcastEmailBody(
                        name,
                        "CodeXClear ERP 360 – Product Update",
                        messageHtml,
                        ctaText: "Try It Now",
                        ctaUrl: "https://codexclear.com",
                        unsubscribeUrl: unsubscribeUrl,
                        fallbackEmail: toEmail);

                    var mail = new Mailrequest
                    {
                        ToEmail = toEmail,
                        Subject = subject,
                        Body = wrappedBody,
                        IsBodyHtml = true
                    };

                    await _emailService.SendEmail(mail);
                    Interlocked.Increment(ref success);
                }
                catch (Exception ex)
                {
                    failures.Add((toEmail, ex.Message ?? ex.ToString()));
                    _logger.LogError(ex, "Failed to send broadcast email to {Email}", toEmail);
                }
                finally
                {
                    throttler.Release();
                }
            }).ToList();

            await Task.WhenAll(sendTasks);
            sw.Stop();

            var failureCount = emails.Count - success;
            var errorSummary = JsonSerializer.Serialize(failures.Take(50).Select(f => new { f.Email, f.Error }));

            // Update broadcast record with results
            var toUpdate = await _db.TblBroadcasts.FindAsync(broadcast.Rec_Id);
            if (toUpdate != null)
            {
                toUpdate.SuccessCount = success;
                toUpdate.FailureCount = failureCount;
                toUpdate.DurationMs = (int)sw.ElapsedMilliseconds;
                toUpdate.ErrorSummary = errorSummary;
                await _db.SaveChangesAsync();
            }

            _logger.LogInformation("Broadcast {BroadcastId} sent: subject={Subject} recipients={Total} success={Success} failures={Failures} durationMs={Duration}",
                broadcast.Rec_Id, subject, emails.Count, success, failureCount, (int)sw.ElapsedMilliseconds);
        }

        private static string GetFriendlyNameFromEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
                return "User";

            try
            {
                var local = email.Split('@')[0];
                // split on common separators and take first token
                var token = local.Split(new[] { '.', '_', '-' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? local;
                // remove digits
                token = new string(token.Where(c => !char.IsDigit(c)).ToArray());
                if (string.IsNullOrWhiteSpace(token))
                    return "User";
                // Capitalize first letter
                return char.ToUpperInvariant(token[0]) + (token.Length > 1 ? token.Substring(1) : string.Empty);
            }
            catch
            {
                return "User";
            }
        }

        private static string ConvertPlainTextToHtml(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return string.Empty;

            // Normalize line endings and split
            var lines = Regex.Split(text, "\r?\n").Select(l => l.Trim()).Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
            if (!lines.Any())
                return string.Empty;

            // Detect bullet-style lines (starting with '-' or '•')
            var hasBullets = lines.Any(l => l.StartsWith("-") || l.StartsWith("•"));

            var sb = new StringBuilder();

            if (hasBullets)
            {
                // paragraphs first (non-bullets)
                foreach (var p in lines.Where(l => !(l.StartsWith("-") || l.StartsWith("•"))))
                {
                    sb.Append("<p>").Append(WebUtility.HtmlEncode(p)).Append("</p>");
                }

                sb.Append("<ul>");
                foreach (var b in lines.Where(l => l.StartsWith("-") || l.StartsWith("•")))
                {
                    var item = b.TrimStart('-', '•', ' ');
                    sb.Append("<li>").Append(WebUtility.HtmlEncode(item)).Append("</li>");
                }
                sb.Append("</ul>");
            }
            else
            {
                foreach (var p in lines)
                {
                    sb.Append("<p>").Append(WebUtility.HtmlEncode(p)).Append("</p>");
                }
            }

            return sb.ToString();
        }

        public async Task<bool> UnsubscribeAsync(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
                return false;

            var normalized = email.Trim().ToLowerInvariant();
            var entity = await _db.TblStayUpdateds.FirstOrDefaultAsync(s => s.Email.ToLower() == normalized);
            if (entity == null)
                return false;

            _db.TblStayUpdateds.Remove(entity);
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<IEnumerable<BroadcastDto>> GetBroadcastsAsync()
        {
            var list = await _db.TblBroadcasts
                .AsNoTracking()
                .OrderByDescending(b => b.CreatedDate)
                .Select(b => new BroadcastDto
                {
                    Id = b.Rec_Id,
                    Subject = b.Subject,
                    CreatedDate = b.CreatedDate,
                    TotalRecipients = b.TotalRecipients,
                    SuccessCount = b.SuccessCount,
                    FailureCount = b.FailureCount,
                    DurationMs = b.DurationMs
                })
                .ToListAsync();

            return list;
        }
    }
}
