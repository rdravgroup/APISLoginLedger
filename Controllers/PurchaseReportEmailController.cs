using System.Net;
using System.Net.Mail;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using store_app_apis.Modal;
using store_app_apis.Repos;
using store_app_apis.Repos.Models;
using store_app_apis.Service;

namespace store_app_apis.Controllers;

[Route("api/Purchase/reports")]
[ApiController]
[Authorize]
[RequestSizeLimit(15 * 1024 * 1024)]
public class PurchaseReportEmailController : ControllerBase
{
    private const int MaxPdfSizeBytes = 10 * 1024 * 1024;
    private static readonly IReadOnlyDictionary<string, string> ReportTitles =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Purchase Register"] = "Purchase Register",
            ["Purchase Returns"] = "Purchase Returns",
            ["Vendor Outstanding"] = "Vendor Outstanding",
            ["Vendor Ledger"] = "Vendor Ledger",
            ["Stock Summary"] = "Stock Summary",
            ["Sales Summary"] = "Sales Summary",
            ["Sales Returns"] = "Sales Returns"
        };

    private readonly StoreAppContext _context;
    private readonly IEmailService _emailService;
    private readonly ILogger<PurchaseReportEmailController> _logger;

    public PurchaseReportEmailController(
        StoreAppContext context,
        IEmailService emailService,
        ILogger<PurchaseReportEmailController> logger)
    {
        _context = context;
        _emailService = emailService;
        _logger = logger;
    }

    [HttpPost("email")]
    public async Task<IActionResult> SendReportToCompanyEmail([FromBody] PurchaseReportEmailRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CompanyId) || request.CompanyId.Length > 20)
            return BadRequest(new { result = "fail", errorMessage = "A valid company is required." });

        if (!ReportTitles.TryGetValue(request.ReportName ?? string.Empty, out var reportTitle))
            return BadRequest(new { result = "fail", errorMessage = "The report type is not supported." });

        var role = (User.FindFirst("Role")?.Value ?? User.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty)
            .ToLowerInvariant().Replace("-", "_");
        var isSuperAdmin = role is "super_admin" or "superadmin" or "super_duper_admin" or "superduper";
        var tokenCompanyId = User.FindFirst("CompanyId")?.Value;
        if (!isSuperAdmin && !string.Equals(request.CompanyId, tokenCompanyId, StringComparison.OrdinalIgnoreCase))
            return Forbid();

        if (string.IsNullOrWhiteSpace(request.PdfBase64))
            return BadRequest(new { result = "fail", errorMessage = "The report PDF is missing." });

        byte[] pdfBytes;
        try
        {
            pdfBytes = Convert.FromBase64String(request.PdfBase64);
        }
        catch (FormatException)
        {
            return BadRequest(new { result = "fail", errorMessage = "The report PDF is invalid." });
        }

        if (pdfBytes.Length == 0 || pdfBytes.Length > MaxPdfSizeBytes
            || pdfBytes.Length < 5 || Encoding.ASCII.GetString(pdfBytes, 0, 5) != "%PDF-")
            return BadRequest(new { result = "fail", errorMessage = "The report PDF is invalid or exceeds the 10 MB limit." });

        TblCompanyImproved? company;
        try
        {
            company = await _context.TblCompaniesImproved
                .AsNoTracking()
                .FirstOrDefaultAsync(item => item.CompanyId == request.CompanyId);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Failed to load company {CompanyId} for purchase report email", request.CompanyId);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { result = "fail", errorMessage = "Unable to load the company email. Please try again later." });
        }

        if (company == null)
            return NotFound(new { result = "fail", errorMessage = "The selected company could not be found." });
        if (!MailAddress.TryCreate(company.EmailId, out _))
            return BadRequest(new { result = "fail", errorMessage = "The company does not have a valid registered email address." });

        try
        {
            var safeFileName = reportTitle.Replace(' ', '-') + ".pdf";
            await _emailService.SendEmail(new Mailrequest
            {
                ToEmail = company.EmailId,
                Subject = $"{reportTitle} report",
                Body = $"<p>Please find the attached {WebUtility.HtmlEncode(reportTitle)} report for "
                    + $"{WebUtility.HtmlEncode(company.Name)}.</p>",
                IsBodyHtml = true,
                Attachments =
                [
                    new EmailAttachment
                    {
                        FileName = safeFileName,
                        ContentType = "application/pdf",
                        Content = pdfBytes
                    }
                ]
            });

            return Ok(new { result = "pass", message = $"Report sent to the registered company email ({company.EmailId})." });
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Failed to email purchase report {ReportTitle} for company {CompanyId}", reportTitle, request.CompanyId);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { result = "fail", errorMessage = "Unable to send the report email. Please try again later." });
        }
    }

    public sealed class PurchaseReportEmailRequest
    {
        public string CompanyId { get; set; } = string.Empty;
        public string ReportName { get; set; } = string.Empty;
        public string PdfBase64 { get; set; } = string.Empty;
    }
}
