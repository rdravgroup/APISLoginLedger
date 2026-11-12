using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using store_app_apis.Container;
using store_app_apis.Modal;
using store_app_apis.Repos;
using store_app_apis.Repos.Models;
using store_app_apis.Service;
using store_app_apis.Helper;
using System.Security.Claims;

namespace store_app_apis.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class InvoiceDeliveryController : ControllerBase
    {
        private readonly Repos.StoreAppContext _context;
        private readonly IEmailService _emailService;
        private readonly EscPosReceiptService _escPosReceiptService;
        private readonly ILogger<InvoiceDeliveryController> _logger;

        public InvoiceDeliveryController(
            Repos.StoreAppContext context,
            IEmailService emailService,
            EscPosReceiptService escPosReceiptService,
            ILogger<InvoiceDeliveryController> logger)
        {
            _context = context;
            _emailService = emailService;
            _escPosReceiptService = escPosReceiptService;
            _logger = logger;
        }

        [HttpGet("{InvoiceNo}/receipt-pdf")]
        public async Task<IActionResult> GenerateReceiptPdf(string InvoiceNo)
        {
            if (string.IsNullOrWhiteSpace(InvoiceNo))
                return BadRequest("Invoice number is required");

            var invoice = await LoadInvoice(InvoiceNo);
            if (invoice == null)
                return NotFound();

            var pdfBytes = new InvoiceReceiptDocument(invoice).GeneratePdf();
            var fileName = await InvoicePdfFileNameHelper.CreateAsync(_context, invoice, "receipt");
            return File(pdfBytes, "application/pdf", fileName);
        }
        
        [HttpGet("{InvoiceNo}/pos-print")]
        public async Task<IActionResult> GeneratePosReceipt(string InvoiceNo)
        {
            if (string.IsNullOrWhiteSpace(InvoiceNo))
                return BadRequest("Invoice number is required");

            var invoice = await LoadInvoice(InvoiceNo);
            if (invoice == null)
                return NotFound();

            var receiptBytes = _escPosReceiptService.BuildReceipt(invoice);
            var fileName = $"{InvoiceNo}_pos_receipt.bin";
            return File(receiptBytes, "application/octet-stream", fileName);
        }

        [HttpGet("{InvoiceNo}/pos-preview-pdf")]
        public async Task<IActionResult> GeneratePosReceiptPreview(string InvoiceNo)
        {
            if (string.IsNullOrWhiteSpace(InvoiceNo))
                return BadRequest("Invoice number is required");

            var invoice = await LoadInvoice(InvoiceNo);
            if (invoice == null)
                return NotFound();

            var pdfBytes = new PosReceiptPreviewDocument(invoice, _escPosReceiptService).GeneratePdf();
            var fileName = await InvoicePdfFileNameHelper.CreateAsync(_context, invoice, "pos_preview");
            return File(pdfBytes, "application/pdf", fileName);
        }

        [HttpPost("{InvoiceNo}/send-email")]
        public async Task<IActionResult> SendInvoiceEmail(string InvoiceNo, [FromBody] InvoiceDeliveryEmailRequest? request)
        {
            if (string.IsNullOrWhiteSpace(InvoiceNo))
                return BadRequest("Invoice number is required");

            var invoice = await LoadInvoice(InvoiceNo);
            if (invoice == null)
                return NotFound();

            var customerEmail = !string.IsNullOrWhiteSpace(request?.ToEmail)
                ? request.ToEmail
                : GetCustomerEmail(invoice);

            if (string.IsNullOrWhiteSpace(customerEmail))
                return BadRequest("Customer email is not available for this invoice.");

            var pdfBytes = new PosReceiptPreviewDocument(invoice, _escPosReceiptService).GeneratePdf();

            var emailRequest = new Mailrequest
            {
                ToEmail = customerEmail,
                Subject = string.IsNullOrWhiteSpace(request?.Subject) ? $"Invoice {InvoiceNo}" : request.Subject,
                Body = BuildEmailBody(invoice),
                IsBodyHtml = true,
                Attachments = new List<EmailAttachment>
                {
                    new EmailAttachment
                    {
                        FileName = await InvoicePdfFileNameHelper.CreateAsync(_context, invoice),
                        ContentType = "application/pdf",
                        Content = pdfBytes
                    }
                }
            };

            await _emailService.SendEmail(emailRequest);
            return Ok(new { result = "pass", message = $"Invoice {InvoiceNo} has been sent to {customerEmail}." });
        }

        [HttpPost("{InvoiceNo}/send-whatsapp")]
        public async Task<IActionResult> SendInvoiceWhatsApp(string InvoiceNo, [FromBody] InvoiceDeliveryWhatsAppRequest? request)
        {
            if (string.IsNullOrWhiteSpace(InvoiceNo))
                return BadRequest("Invoice number is required");

            var invoice = await LoadInvoice(InvoiceNo);
            if (invoice == null)
                return NotFound();

            var customerPhone = !string.IsNullOrWhiteSpace(request?.PhoneNumber)
                ? request.PhoneNumber
                : GetCustomerMobile(invoice);

            if (string.IsNullOrWhiteSpace(customerPhone))
                return BadRequest("Customer mobile number is not available for this invoice.");

            var normalizedPhone = NormalizeWhatsAppPhone(customerPhone);
            var message = BuildWhatsAppMessage(invoice);
            var shareUrl = $"https://api.whatsapp.com/send?phone={normalizedPhone}&text={Uri.EscapeDataString(message)}";
            var fallbackShareUrl = $"https://wa.me/{normalizedPhone}?text={Uri.EscapeDataString(message)}";

            return Ok(new { result = "pass", shareUrl, whatsappUrl = shareUrl, fallbackShareUrl, message });
        }

        private async Task<TblInvoiceHeader?> LoadInvoice(string invoiceNumber)
        {
            var (isSuper, _, tokenCompanyId) = GetRoleInfo();
            var query = _context.TblInvoicesHeaders
                .AsNoTracking()
                .Include(i => i.Company)
                .Include(i => i.Customer)
                .Include(i => i.SalesItems)
                    .ThenInclude(i => i.Product)
                .Where(i => i.InvoiceNumber == invoiceNumber && !i.IsInactive);

            if (!isSuper && !string.IsNullOrWhiteSpace(tokenCompanyId))
                query = query.Where(i => i.CompanyId == tokenCompanyId);

            var invoice = await query.FirstOrDefaultAsync();

            if (invoice == null)
                return null;

            invoice.Declarations = await _context.TblCompanyDeclarations
                .AsNoTracking()
                .Where(declaration => declaration.CompanyId == invoice.CompanyId
                    && (declaration.Active == null || declaration.Active == "Y"))
                .OrderBy(declaration => declaration.Rec_Id)
                .ToListAsync();

            return invoice;
        }

        private static string? GetCustomerEmail(TblInvoiceHeader invoice)
        {
            return invoice.Customer?.Email;
        }

        private static string? GetCustomerMobile(TblInvoiceHeader invoice)
        {
            return invoice.Customer?.MobileNo
                ?? invoice.Customer?.Phone
                ?? invoice.Customer?.AlternateMobile;
        }

        private string BuildEmailBody(TblInvoiceHeader invoice)
        {
            var company = invoice.Company;
            var companyName = company?.Name ?? "Business";
            var companyAddress = company?.AddressDetails ?? "";
            var companyPhone = company?.MobileNo ?? company?.AlternateMobile ?? "";
            var receipt = System.Net.WebUtility.HtmlEncode(_escPosReceiptService.BuildReceiptText(invoice));

            return $@"<html><body style='font-family:Arial,sans-serif;line-height:1.6;color:#1f2937;'>
                <div style='max-width:640px;margin:0 auto;padding:24px;'>
                    <h2 style='margin:0 0 8px;text-align:center;'>{companyName}</h2>
                    <p style='margin:0;text-align:center;'>{companyAddress}</p>
                    <p style='margin:0;text-align:center;'>Phone: {companyPhone}</p>
                    <pre style='margin:16px auto 0;padding:16px;border:1px solid #d1d5db;max-width:fit-content;overflow:auto;font:12px/1.45 Consolas,monospace;white-space:pre;'>{receipt}</pre>
                </div>
            </body></html>";
        }

        private string BuildWhatsAppMessage(TblInvoiceHeader invoice)
        {
            return _escPosReceiptService.BuildReceiptText(invoice);
        }

        private (bool IsSuper, bool IsSuperDuper, string? TokenCompanyId) GetRoleInfo()
        {
            var tokenCompanyId = User.FindFirst("CompanyId")?.Value;
            var role = (User.FindFirst(ClaimTypes.Role)?.Value ?? "")
                .ToLowerInvariant()
                .Replace("-", "_");
            var isSuperDuper = role == "super_duper_admin" || role == "superduper";
            var isSuper = isSuperDuper || role == "super_admin" || role == "superadmin";
            return (isSuper, isSuperDuper, tokenCompanyId);
        }

        private static string NormalizeWhatsAppPhone(string phoneNumber)
        {
            var digits = new string((phoneNumber ?? string.Empty).Where(char.IsDigit).ToArray());
            if (string.IsNullOrWhiteSpace(digits))
                throw new ArgumentException("Phone number is invalid", nameof(phoneNumber));

            if (digits.StartsWith("0"))
                digits = digits.Substring(1);

            return digits.StartsWith("91") ? digits : $"91{digits}";
        }

        public class InvoiceDeliveryEmailRequest
        {
            public string ToEmail { get; set; } = string.Empty;
            public string Subject { get; set; } = string.Empty;
        }

        public class InvoiceDeliveryWhatsAppRequest
        {
            public string PhoneNumber { get; set; } = string.Empty;
        }
    }
}
