using store_app_apis.Modal;
using store_app_apis.Repos.Models;

namespace store_app_apis.Service
{
    public interface IRefreshHandler
    {
        /// <summary>
        /// Generate refresh token string
        /// </summary>
        Task<string> GenerateToken(string username);

        /// <summary>
        /// Generate unified JWT token with refresh token
        /// Used for: Password login, OTP login, Google OAuth login
        /// </summary>
        Task<TokenResponse> GenerateJwtToken(TblUser user);
    }
}
