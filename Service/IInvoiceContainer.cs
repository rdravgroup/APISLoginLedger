

using Microsoft.EntityFrameworkCore;
using store_app_apis.Container;
using store_app_apis.Modal;
using store_app_apis.Models;
using store_app_apis.Repos.Models;
using store_app_apis.Repos.Models.InvoiceListWithItems;
using store_app_apis.Service;
public interface IInvoiceContainer
{
    Task<Invoice_Header_DTO> GetInvoiceHeaderDetailsByNumber(string invoiceno, string? companyId, bool isSuperAdmin = false);
    Task<List<InvoiceFlatDto>> GetAllInvoicesWithCompanyCustomer(
        string? companyId, bool isSuperAdmin = false, DateTime? fromDate = null, DateTime? toDate = null);
    Task<List<SalesProductDTO>> GetSalesItemListByInvoiceNumber(string invoiceno, string? companyId, bool isSuperAdmin = false);
    Task<ResponseType> Save(InvoiceCreateDTO invoiceEntity, string? companyId, bool isSuperAdmin = false);
    Task<ResponseType> Remove(string invoiceno, string? companyId, bool isSuperAdmin = false);

    Task<bool> IsCompanySubscriptionActive(string? companyId);

}
