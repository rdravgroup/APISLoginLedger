using store_app_apis.Modal;

namespace store_app_apis.Service
{
    public interface IContactUsService
    {
        Task<Helper.APIResponse> CreateContactAsync(ContactUsRequest request, string createIp);
        Task<IEnumerable<ContactUsDto>> ListContactsAsync();
        Task<Helper.APIResponse> ReplyContactAsync(int recId, string replyMessage, string repliedBy, string replyIp);
    }
}
