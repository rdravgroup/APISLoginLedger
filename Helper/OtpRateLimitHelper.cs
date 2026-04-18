using store_app_apis.Repos;
using Microsoft.EntityFrameworkCore;

namespace store_app_apis.Helper
{
    /// <summary>
    /// OTP Rate Limiting and Security Helper
    /// Provides methods for OTP rate limiting, brute force protection, and security checks
    /// </summary>
    public static class OtpRateLimitHelper
    {
        /// <summary>
        /// Check if user has exceeded maximum OTP requests in the last hour
        /// </summary>
        public static async Task<(bool Exceeded, int AttemptCount, string Message)> CheckOtpRequestLimit(
            StoreAppContext context, string username, ILogger? logger)
        {
            try
            {
                var oneHourAgo = DateTime.UtcNow.AddHours(-1);
                
                // Count all OTP requests (used or not) in last hour
                var totalRequests = await context.TblOtpManagers
                    .Where(x => x.Username == username && 
                                x.Otptype == "login" &&
                                x.Createddate >= oneHourAgo)
                    .CountAsync();

                // Maximum 12 requests per hour = 1 every 5 minutes
                const int MAX_REQUESTS_PER_HOUR = 12;
                
                if (totalRequests >= MAX_REQUESTS_PER_HOUR)
                {
                    logger?.LogWarning($"[OTP-LIMIT] User {username} exceeded hour limit: {totalRequests} requests");
                    return (true, totalRequests, $"Too many OTP requests. Please try again after 1 hour.");
                }

                return (false, totalRequests, "");
            }
            catch (Exception ex)
            {
                logger?.LogError($"[OTP-LIMIT] Error checking request limit: {ex.Message}");
                return (false, 0, "");
            }
        }

        /// <summary>
        /// Check if user has exceeded maximum failed OTP verification attempts
        /// </summary>
        public static async Task<(bool Exceeded, int AttemptCount, string Message)> CheckFailedVerificationLimit(
            StoreAppContext context, string username, ILogger? logger)
        {
            try
            {
                var oneHourAgo = DateTime.UtcNow.AddHours(-1);
                
                // Count unused (failed) OTP records in last hour
                var failedAttempts = await context.TblOtpManagers
                    .Where(x => x.Username == username && 
                                x.Otptype == "login" && 
                                x.IsUsed == false &&  // Unused = failed verification
                                x.Expiration <= DateTime.UtcNow &&  // Expired = failed
                                x.Createddate >= oneHourAgo)
                    .CountAsync();

                const int MAX_FAILED_ATTEMPTS = 5;  // Max 5 failed attempts per hour
                
                if (failedAttempts >= MAX_FAILED_ATTEMPTS)
                {
                    logger?.LogWarning($"[OTP-VERIFY] User {username} exceeded verification limit: {failedAttempts} failed attempts");
                    return (true, failedAttempts, $"Too many failed OTP attempts. Please try again after 1 hour.");
                }

                return (false, failedAttempts, "");
            }
            catch (Exception ex)
            {
                logger?.LogError($"[OTP-VERIFY] Error checking verification limit: {ex.Message}");
                return (false, 0, "");
            }
        }

        /// <summary>
        /// Check if IP address has made too many OTP requests
        /// </summary>
        public static async Task<(bool Exceeded, int Attempts, string Message)> CheckIpBasedRateLimit(
            StoreAppContext context, string ipAddress, ILogger? logger)
        {
            try
            {
                var tenMinutesAgo = DateTime.UtcNow.AddMinutes(-10);
                
                // Check login logs from this IP in last 10 minutes
                var attemptsFromIp = await context.TblLoginLogs
                    .Where(x => x.LoginIpAddress == ipAddress &&
                                x.LoginTime >= tenMinutesAgo &&
                                x.AuthMethod == "OTP")
                    .CountAsync();

                const int MAX_PER_IP_10MIN = 10;  // Max 10 OTP attempts per IP every 10 minutes
                
                if (attemptsFromIp >= MAX_PER_IP_10MIN)
                {
                    logger?.LogWarning($"[OTP-IP-LIMIT] IP {ipAddress} exceeded rate limit: {attemptsFromIp} attempts");
                    return (true, attemptsFromIp, $"Too many OTP requests from this IP address. Please try again later.");
                }

                return (false, attemptsFromIp, "");
            }
            catch (Exception ex)
            {
                logger?.LogError($"[OTP-IP-LIMIT] Error checking IP rate limit: {ex.Message}");
                return (false, 0, "");
            }
        }

        /// <summary>
        /// Get remaining time until user can request new OTP
        /// </summary>
        public static async Task<int> GetRemainingWaitSeconds(
            StoreAppContext context, string username, ILogger logger)
        {
            try
            {
                var recentOtp = await context.TblOtpManagers
                    .Where(x => x.Username == username && x.Otptype == "login")
                    .OrderByDescending(x => x.Createddate)
                    .FirstOrDefaultAsync();

                if (recentOtp == null || recentOtp.Expiration <= DateTime.UtcNow)
                    return 0;

                var remainingSeconds = (int)(recentOtp.Expiration - DateTime.UtcNow).TotalSeconds;
                return Math.Max(0, remainingSeconds);
            }
            catch (Exception ex)
            {
                logger?.LogError($"[OTP-WAIT] Error calculating wait time: {ex.Message}");
                return 0;
            }
        }

        /// <summary>
        /// Clean up expired and used OTP records
        /// Should be called periodically or on schedule
        /// </summary>
        public static async Task<int> CleanupExpiredOtps(
            StoreAppContext context, ILogger logger)
        {
            try
            {
                logger?.LogInformation($"[OTP-CLEANUP] Starting cleanup of expired OTPs");
                
                var expiredOtps = await context.TblOtpManagers
                    .Where(x => x.Expiration <= DateTime.UtcNow.AddDays(-1))  // Delete OTPs older than 1 day
                    .ToListAsync();

                if (expiredOtps.Count > 0)
                {
                    logger?.LogInformation($"[OTP-CLEANUP] Removing {expiredOtps.Count} expired OTP records");
                    context.TblOtpManagers.RemoveRange(expiredOtps);
                    await context.SaveChangesAsync();
                }

                return expiredOtps.Count;
            }
            catch (Exception ex)
            {
                logger?.LogError($"[OTP-CLEANUP] Error during cleanup: {ex.Message}");
                return 0;
            }
        }

        /// <summary>
        /// Get OTP security status for a user
        /// </summary>
        public static async Task<OtpSecurityStatus> GetOtpSecurityStatus(
            StoreAppContext context, string username, string ipAddress, ILogger logger)
        {
            var (requestExceeded, requestCount, _) = await CheckOtpRequestLimit(context, username, logger);
            var (verifyExceeded, verifyCount, _) = await CheckFailedVerificationLimit(context, username, logger);
            var (ipExceeded, ipCount, _) = await CheckIpBasedRateLimit(context, ipAddress, logger);
            var remainingWait = await GetRemainingWaitSeconds(context, username, logger);

            return new OtpSecurityStatus
            {
                Username = username,
                IpAddress = ipAddress,
                IsRateLimited = requestExceeded || verifyExceeded || ipExceeded,
                RequestsLastHour = requestCount,
                FailedAttemptsLastHour = verifyCount,
                AttemptsFromIpLast10Min = ipCount,
                RemainingWaitSeconds = remainingWait,
                IsBlocked = verifyExceeded || ipExceeded,
                BlockReason = verifyExceeded ? "Too many failed verification attempts" : 
                             ipExceeded ? "Too many attempts from this IP" : ""
            };
        }
    }

    /// <summary>
    /// OTP Security Status DTO
    /// </summary>
    public class OtpSecurityStatus
    {
        public string? Username { get; set; }
        public string? IpAddress { get; set; }
        public bool IsRateLimited { get; set; }
        public int RequestsLastHour { get; set; }
        public int FailedAttemptsLastHour { get; set; }
        public int AttemptsFromIpLast10Min { get; set; }
        public int RemainingWaitSeconds { get; set; }
        public bool IsBlocked { get; set; }
        public string? BlockReason { get; set; }
    }
}
