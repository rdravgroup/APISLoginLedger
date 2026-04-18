using store_app_apis.Modal;

namespace store_app_apis.Service
{
    public interface IStayUpdatedService
    {
        Task SubscribeAsync(string email, string ip, string? firstName = null);
        Task<bool> IsSubscribedAsync(string email);
        Task<bool> UnsubscribeAsync(string email);
        Task<IEnumerable<StayUpdatedDto>> GetAllAsync();
        Task SendBroadcastAsync(string subject, string body);
        Task<IEnumerable<BroadcastDto>> GetBroadcastsAsync();
    }
}
