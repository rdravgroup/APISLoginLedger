using store_app_apis.Helper;
using store_app_apis.Modal;
using store_app_apis.Repos.Models;

namespace store_app_apis.Service
{
    public interface ICustomerService
    {
        Task<List<CustomerDTO>> Getall(string? companyId, bool isSuperAdmin = false);
        Task<CustomerDTO> GetByUniqueKeyID(string UKID, string? companyId, bool isSuperAdmin = false);
        Task<APIResponse> Remove(string UKID, string? companyId, bool isSuperAdmin = false);
        Task<APIResponse> Create(CustomerDTO data, string? companyId);
        Task<APIResponse> EnsureCashCustomer(string companyId);
        Task<APIResponse> Update(CustomerDTO data, string UKID, string? companyId, bool isSuperAdmin = false);
    }
}
