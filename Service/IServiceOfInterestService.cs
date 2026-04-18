using store_app_apis.Modal;

namespace store_app_apis.Service
{
    public interface IServiceOfInterestService
    {
        Task<Helper.APIResponse> CreateServiceAsync(CreateServiceOfInterestRequest request, string createdBy, string createIp);
        Task<Helper.APIResponse> UpdateServiceAsync(UpdateServiceOfInterestRequest request, string updatedBy, string updateIp);
        Task<Helper.APIResponse> DeleteServiceAsync(int recId, string requestedBy, string requestIp);
        Task<Helper.APIResponse> ChangeStatusAsync(int recId, string newStatus, string requestedBy, string requestIp);
        Task<IEnumerable<ServiceOfInterestDto>> ListServicesAsync(bool includeInactive = false);
    }
}
