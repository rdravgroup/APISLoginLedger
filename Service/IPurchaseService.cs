using store_app_apis.Helper;
using store_app_apis.Modal;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace store_app_apis.Service
{
    public interface IPurchaseService
    {
        // Vendor
        Task<APIResponse> GetVendors(string companyId, string? filter, bool activeOnly);
        Task<APIResponse> GetVendorById(string vendorId, string companyId);
        Task<APIResponse> CreateVendor(VendorDto dto, string createdBy, string ip);
        Task<APIResponse> UpdateVendor(VendorDto dto, string updatedBy, string ip);
        Task<APIResponse> DeleteVendor(string vendorId, string companyId);
        Task<APIResponse> GetVendorLedger(string vendorId, string companyId);

        // Purchase Order
        Task<APIResponse> GetPurchaseOrders(string companyId, string? vendorId, string? status);
        Task<APIResponse> GetPurchaseOrderById(string poNumber, string companyId);
        Task<APIResponse> CreatePurchaseOrder(PurchaseOrderDto dto, string createdBy, string ip);
        Task<APIResponse> UpdatePurchaseOrder(PurchaseOrderDto dto, string updatedBy, string ip);
        Task<APIResponse> CancelPurchaseOrder(string poNumber, string companyId, string updatedBy);

        // Purchase Invoice
        Task<APIResponse> GetPurchaseInvoices(string companyId, string? vendorId, string? status);
        Task<APIResponse> GetPurchaseInvoiceById(string piNumber, string companyId);
        Task<APIResponse> CreatePurchaseInvoice(PurchaseInvoiceDto dto, string createdBy, string ip);
        Task<APIResponse> UpdatePurchaseInvoice(PurchaseInvoiceDto dto, string updatedBy, string ip);
        Task<APIResponse> CancelPurchaseInvoice(string piNumber, string companyId, string updatedBy);

        // Purchase Payment
        Task<APIResponse> GetPurchasePayments(string companyId, string? vendorId);
        Task<APIResponse> CreatePurchasePayment(PurchasePaymentDto dto, string createdBy, string ip);
        Task<APIResponse> AllocateAdvancePayment(long paymentId, string companyId, PurchasePaymentAllocationRequest request, string createdBy, string ip);
        Task<APIResponse> DeletePurchasePayment(long paymentId, string companyId);

        // Vendor Refund
        Task<APIResponse> GetPurchaseRefunds(string companyId, string? vendorId);
        Task<APIResponse> CreatePurchaseRefund(PurchaseRefundDto dto, string createdBy, string ip);
        Task<APIResponse> GetPurchaseCashBankLedger(string companyId, string? paymentMode, string? bankName);

        // Purchase Return
        Task<APIResponse> GetPurchaseReturns(string companyId, string? vendorId);
        Task<APIResponse> CreatePurchaseReturn(PurchaseReturnDto dto, string createdBy, string ip);
        Task<APIResponse> ApprovePurchaseReturn(string returnNo, string companyId, string approvedBy, string ip);
        Task<APIResponse> DeletePendingPurchaseReturn(string returnNo, string companyId, string deletedBy, string ip);
        Task<APIResponse> CancelApprovedPurchaseReturn(string returnNo, string companyId, string cancelledBy, string ip);

        // Reports
        Task<APIResponse> GetPurchaseRegister(string companyId, DateTime from, DateTime to);
        Task<APIResponse> GetVendorOutstanding(string companyId);
        Task<APIResponse> GetPurchaseStockSummary(string companyId);
    }
}
