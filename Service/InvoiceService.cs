using QuestPDF.Fluent;
using store_app_apis.Container;

namespace store_app_apis.Service
{
    public class InvoiceService
    {
        private readonly InvoiceRepository _invoiceRepository;

        public InvoiceService(InvoiceRepository invoiceRepository)
        {
            _invoiceRepository = invoiceRepository;
        }

        /// <summary>
        /// Generates the invoice PDF.
        /// Non-super-admin callers: throws UnauthorizedAccessException if the invoice
        /// does not belong to their companyId.
        /// Super-admin: skips ownership check (can access any company's invoice).
        /// Returns null when the invoice does not exist.
        /// </summary>
        public async Task<byte[]?> GenerateInvoicePdf(
            string invoiceNumber,
            string? callerCompanyId,
            bool isSuperAdmin)
        {
            var currentYear = DateTime.UtcNow.Year.ToString();
            var invoice = await _invoiceRepository.GetInvoiceAsync(currentYear, invoiceNumber);
            if (invoice == null) return null;

            // Enforce company ownership for non-super-admin callers
            if (!isSuperAdmin)
            {
                if (string.IsNullOrWhiteSpace(callerCompanyId)
                    || !string.Equals(invoice.CompanyId, callerCompanyId, StringComparison.OrdinalIgnoreCase))
                {
                    throw new UnauthorizedAccessException(
                        $"Invoice {invoiceNumber} does not belong to company {callerCompanyId}.");
                }
            }

            var document = new InvoiceDocument(invoice);
            return document.GeneratePdf();
        }

        /// <summary>
        /// Generates the statement of account PDF.
        /// Same ownership enforcement as GenerateInvoicePdf.
        /// </summary>
        public async Task<byte[]?> GenerateStatementAccountPdf(
            string invoiceNumber,
            string? callerCompanyId,
            bool isSuperAdmin)
        {
            var currentYear = DateTime.UtcNow.Year.ToString();
            var invoice = await _invoiceRepository.GetInvoiceAsync(currentYear, invoiceNumber);
            if (invoice == null) return null;

            if (!isSuperAdmin)
            {
                if (string.IsNullOrWhiteSpace(callerCompanyId)
                    || !string.Equals(invoice.CompanyId, callerCompanyId, StringComparison.OrdinalIgnoreCase))
                {
                    throw new UnauthorizedAccessException(
                        $"Invoice {invoiceNumber} does not belong to company {callerCompanyId}.");
                }
            }

            var document = new InvoiceStatementAccDocument(invoice);
            return document.GeneratePdf();
        }
    }
}
