using store_app_apis.Modal;
using store_app_apis.Repos.Models;

namespace store_app_apis.Service
{
    public interface IRefreshHandler
    {
        /// <summary>
        /// Generate refresh token string
        /// </summary>
        Task<string> GenerateToken(string username, string? deviceId = null, string? deviceInfo = null, string? ipAddress = null, int expiryDays = 30);

        /// <summary>
        /// Generate unified JWT token with refresh token
        /// Used for: Password login, OTP login, Google OAuth login
        /// </summary>
        Task<TokenResponse> GenerateJwtToken(TblUser user, string? sessionId = null);
        Task<string> StartSingleDeviceSession(TblUser user);
        Task<string?> GetActiveSessionId(string username);
    }
}

