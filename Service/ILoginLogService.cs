using store_app_apis.Repos.Models;

namespace store_app_apis.Service
{
    /// <summary>
    /// Interface for Login Log Service
    /// Handles login/logout event logging and session tracking
    /// </summary>
    public interface ILoginLogService
    {
        /// <summary>
        /// Log a user login event
        /// </summary>
        Task<long?> LogLogin(string userId, string email, string companyId, string? userRole, 
                            string authMethod, string ipAddress, string? userAgent = null, 
                            string? deviceInfo = null, string? remarks = null);

        /// <summary>
        /// Log a user logout event
        /// </summary>
        Task<bool> LogLogout(long logId, string? remarks = null);

        /// <summary>
        /// Get all login logs for a specific user
        /// </summary>
        Task<List<TblLoginLog>> GetUserLoginHistory(string email, int days = 30);

        /// <summary>
        /// Get all active sessions
        /// </summary>
        Task<List<TblLoginLog>> GetActiveSessions();

        /// <summary>
        /// Get login logs for a specific company
        /// </summary>
        Task<List<TblLoginLog>> GetCompanyLoginHistory(string companyId, int days = 30);

        /// <summary>
        /// Get login stats
        /// </summary>
        Task<LoginStats> GetLoginStats(string? companyId = null, int days = 30);

        /// <summary>
        /// Mark session as expired
        /// </summary>
        Task<bool> MarkSessionExpired(long logId, string? remarks = null);
    }

    /// <summary>
    /// Login statistics DTO
    /// </summary>
    public class LoginStats
    {
        public int TotalLogins { get; set; }
        public int UniqueUsers { get; set; }
        public int ActiveSessions { get; set; }
        public double AverageSessionDuration { get; set; }  // In minutes
        public Dictionary<string, int> LoginsByAuthMethod { get; set; } = new();
        public Dictionary<string, int> LoginsByCompany { get; set; } = new();
    }
}
