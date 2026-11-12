using Microsoft.EntityFrameworkCore;
using store_app_apis.Repos;
using store_app_apis.Repos.Models;

namespace store_app_apis.Helper;

public static class InvoicePdfFileNameHelper
{
    public static async Task<string> CreateAsync(
        StoreAppContext context,
        TblInvoiceHeader invoice,
        string? prefix = null)
    {
        var format = string.Equals(
            invoice.Company?.InvoicePdfFileNameFormat,
            "company_invoice_unique",
            StringComparison.OrdinalIgnoreCase)
            ? "company_invoice_unique"
            : "company_year_display";

        var companyId = Sanitize(invoice.CompanyId ?? "company");
        string invoiceParts;

        if (format == "company_year_display")
        {
            var displayNumber = invoice.DisplayInvNumber;
            if (string.IsNullOrWhiteSpace(displayNumber))
                displayNumber = invoice.InvoiceNumber;
            var safeDisplayNumber = Sanitize(displayNumber);
            var hasDuplicateDisplayNumber = await context.TblInvoicesHeaders
                .AsNoTracking()
                .AnyAsync(other =>
                    other.RecId != invoice.RecId
                    && other.CompanyId == invoice.CompanyId
                    && other.InvoiceYear == invoice.InvoiceYear
                    && (other.DisplayInvNumber == displayNumber
                        || (other.DisplayInvNumber == null && other.InvoiceNumber == displayNumber)));

            invoiceParts = $"{companyId}_{Sanitize(invoice.InvoiceYear)}_{safeDisplayNumber}";
            if (hasDuplicateDisplayNumber)
                invoiceParts += $"_{GetUniqueCode(invoice)}";
        }
        else
        {
            invoiceParts = $"{companyId}_{Sanitize(invoice.InvoiceNumber)}_{GetUniqueCode(invoice)}";
        }

        var safePrefix = string.IsNullOrWhiteSpace(prefix) ? string.Empty : $"{Sanitize(prefix)}_";
        return $"{safePrefix}{invoiceParts}.pdf";
    }

    private static string GetUniqueCode(TblInvoiceHeader invoice)
        => invoice.RecId > 0
            ? invoice.RecId.ToString("D6", System.Globalization.CultureInfo.InvariantCulture)
            : Sanitize(invoice.InvoiceNumber);

    private static string Sanitize(string value)
    {
        var escaped = Uri.EscapeDataString(value);
        return escaped
            .Replace(".", "%2E", StringComparison.Ordinal)
            .Replace("*", "%2A", StringComparison.Ordinal)
            .Replace("'", "%27", StringComparison.Ordinal)
            .Replace("(", "%28", StringComparison.Ordinal)
            .Replace(")", "%29", StringComparison.Ordinal)
            .Replace("!", "%21", StringComparison.Ordinal)
            .Replace("~", "%7E", StringComparison.Ordinal);
    }
}
