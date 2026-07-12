using store_app_apis.Modal;

namespace store_app_apis.Service
{
    public interface IAiChatService
    {
        Task<AiChatResponse> GetResponseAsync(AiChatRequest request, AiChatUserContext userContext, CancellationToken cancellationToken = default);
    }
}
