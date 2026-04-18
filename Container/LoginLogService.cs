using Microsoft.EntityFrameworkCore;
using store_app_apis.Repos;
using store_app_apis.Repos.Models;
using store_app_apis.Service;

namespace store_app_apis.Container
{
    /// <summary>
    /// Login Log Service Implementation
    /// Handles all login/logout event logging
    /// </summary>
    public class LoginLogService : ILoginLogService
    {
        private readonly StoreAppContext _context;
        private readonly ILogger<LoginLogService> _logger;

        public LoginLogService(StoreAppContext context, ILogger<LoginLogService> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Log a user login event
        /// </summary>
        public async Task<long?> LogLogin(string userId, string email, string companyId, string? userRole,
                                         string authMethod, string ipAddress, string? userAgent = null,
                                         string? deviceInfo = null, string? remarks = null)
        {
            try
            {
                _logger.LogInformation($"[LOGIN-LOG] Logging login for user: {email}, auth method: {authMethod}, IP: {ipAddress}");

                var loginLog = new TblLoginLog
                {
                    UserId = userId,
                    Email = email,
                    CompanyId = companyId,
                    UserRole = userRole,
                    AuthMethod = authMethod,
                    LoginTime = DateTime.UtcNow,
                    LoginIpAddress = ipAddress,
                    UserAgent = userAgent,
                    DeviceInfo = deviceInfo,
                    Status = "Active",
                    Remarks = remarks ?? $"Login via {authMethod}",
                    CreatedAt = DateTime.UtcNow
                };

                await _context.TblLoginLogs.AddAsync(loginLog);
                await _context.SaveChangesAsync();

                _logger.LogInformation($"[LOGIN-LOG] Login logged successfully with LogId: {loginLog.LogId}");
                return loginLog.LogId;
            }
            catch (Exception ex)
            {
                _logger.LogError($"[LOGIN-LOG] Error logging login: {ex.Message}\n{ex.StackTrace}");
                return null;
            }
        }

        /// <summary>
        /// Log a user logout event
        /// </summary>
        public async Task<bool> LogLogout(long logId, string? remarks = null)
        {
            try
            {
                _logger.LogInformation($"[LOGIN-LOG] Logging logout for LogId: {logId}");

                var loginLog = await _context.TblLoginLogs.FindAsync(logId);
                if (loginLog == null)
                {
                    _logger.LogWarning($"[LOGIN-LOG] Login log not found for LogId: {logId}");
                    return false;
                }

                loginLog.LogoutTime = DateTime.UtcNow;
                loginLog.Status = "LoggedOut";
                loginLog.SessionDuration = (int)(loginLog.LogoutTime.Value - loginLog.LoginTime).TotalSeconds;
                loginLog.Remarks = remarks ?? $"Logout after {loginLog.SessionDuration} seconds";

                _context.TblLoginLogs.Update(loginLog);
                await _context.SaveChangesAsync();

                _logger.LogInformation($"[LOGIN-LOG] Logout logged successfully. Session duration: {loginLog.SessionDuration} seconds");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError($"[LOGIN-LOG] Error logging logout: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
        }

        /// <summary>
        /// Get all login logs for a specific user
        /// </summary>
        public async Task<List<TblLoginLog>> GetUserLoginHistory(string email, int days = 30)
        {
            try
            {
                _logger.LogInformation($"[LOGIN-LOG] Fetching login history for: {email}, last {days} days");

                var startDate = DateTime.UtcNow.AddDays(-days);
                var logs = await _context.TblLoginLogs
                    .Where(l => l.Email == email && l.LoginTime >= startDate)
                    .OrderByDescending(l => l.LoginTime)
                    .ToListAsync();

                _logger.LogInformation($"[LOGIN-LOG] Found {logs.Count} login records for {email}");
                return logs;
            }
            catch (Exception ex)
            {
                _logger.LogError($"[LOGIN-LOG] Error fetching user login history: {ex.Message}");
                return new List<TblLoginLog>();
            }
        }

        /// <summary>
        /// Get all active sessions
        /// </summary>
        public async Task<List<TblLoginLog>> GetActiveSessions()
        {
            try
            {
                _logger.LogInformation($"[LOGIN-LOG] Fetching all active sessions");

                var activeSessions = await _context.TblLoginLogs
                    .Where(l => l.Status == "Active" && l.LogoutTime == null)
                    .OrderByDescending(l => l.LoginTime)
                    .ToListAsync();

                _logger.LogInformation($"[LOGIN-LOG] Found {activeSessions.Count} active sessions");
                return activeSessions;
            }
            catch (Exception ex)
            {
                _logger.LogError($"[LOGIN-LOG] Error fetching active sessions: {ex.Message}");
                return new List<TblLoginLog>();
            }
        }

        /// <summary>
        /// Get login logs for a specific company
        /// </summary>
        public async Task<List<TblLoginLog>> GetCompanyLoginHistory(string companyId, int days = 30)
        {
            try
            {
                _logger.LogInformation($"[LOGIN-LOG] Fetching login history for company: {companyId}, last {days} days");

                var startDate = DateTime.UtcNow.AddDays(-days);
                var logs = await _context.TblLoginLogs
                    .Where(l => l.CompanyId == companyId && l.LoginTime >= startDate)
                    .OrderByDescending(l => l.LoginTime)
                    .ToListAsync();

                _logger.LogInformation($"[LOGIN-LOG] Found {logs.Count} login records for company {companyId}");
                return logs;
            }
            catch (Exception ex)
            {
                _logger.LogError($"[LOGIN-LOG] Error fetching company login history: {ex.Message}");
                return new List<TblLoginLog>();
            }
        }

        /// <summary>
        /// Get login statistics
        /// </summary>
        public async Task<LoginStats> GetLoginStats(string? companyId = null, int days = 30)
        {
            try
            {
                _logger.LogInformation($"[LOGIN-LOG] Calculating login stats for last {days} days");

                var startDate = DateTime.UtcNow.AddDays(-days);
                IQueryable<TblLoginLog> query = _context.TblLoginLogs
                    .Where(l => l.LoginTime >= startDate);

                if (!string.IsNullOrWhiteSpace(companyId))
                {
                    query = query.Where(l => l.CompanyId == companyId);
                }

                var logs = await query.ToListAsync();

                var stats = new LoginStats
                {
                    TotalLogins = logs.Count,
                    UniqueUsers = logs.Select(l => l.Email).Distinct().Count(),
                    ActiveSessions = logs.Count(l => l.Status == "Active" && l.LogoutTime == null),
                    AverageSessionDuration = logs
                        .Where(l => l.SessionDuration.HasValue)
                        .Any() ? logs.Where(l => l.SessionDuration.HasValue).Average(l => l.SessionDuration.GetValueOrDefault()) / 60.0 : 0,
                    LoginsByAuthMethod = logs
                        .GroupBy(l => l.AuthMethod)
                        .ToDictionary(g => g.Key, g => g.Count()),
                    LoginsByCompany = logs
                        .GroupBy(l => l.CompanyId)
                        .ToDictionary(g => g.Key, g => g.Count())
                };

                _logger.LogInformation($"[LOGIN-LOG] Stats calculated: {stats.TotalLogins} logins, {stats.UniqueUsers} unique users, {stats.ActiveSessions} active sessions");
                return stats;
            }
            catch (Exception ex)
            {
                _logger.LogError($"[LOGIN-LOG] Error calculating login stats: {ex.Message}");
                return new LoginStats();
            }
        }

        /// <summary>
        /// Mark session as expired
        /// </summary>
        public async Task<bool> MarkSessionExpired(long logId, string? remarks = null)
        {
            try
            {
                _logger.LogInformation($"[LOGIN-LOG] Marking session as expired for LogId: {logId}");

                var loginLog = await _context.TblLoginLogs.FindAsync(logId);
                if (loginLog == null)
                {
                    _logger.LogWarning($"[LOGIN-LOG] Login log not found for LogId: {logId}");
                    return false;
                }

                loginLog.Status = "Expired";
                loginLog.Remarks = remarks ?? "Session expired";

                _context.TblLoginLogs.Update(loginLog);
                await _context.SaveChangesAsync();

                _logger.LogInformation($"[LOGIN-LOG] Session marked as expired");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError($"[LOGIN-LOG] Error marking session as expired: {ex.Message}");
                return false;
            }
        }
    }
}
