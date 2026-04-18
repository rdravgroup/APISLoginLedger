using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using store_app_apis.Helper;
using store_app_apis.Service;
using System.Security.Claims;

namespace store_app_apis.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class LoginLogController : ControllerBase
    {
        private readonly ILoginLogService _loginLogService;
        private readonly ILogger<LoginLogController> _logger;

        public LoginLogController(ILoginLogService loginLogService, ILogger<LoginLogController> logger)
        {
            _loginLogService = loginLogService;
            _logger = logger;
        }

        /// <summary>
        /// Get current user's login history
        /// GET: api/loginlog/myhistory?days=30
        /// Any authenticated user can view their own login history
        /// </summary>
        [HttpGet("myhistory")]
        public async Task<IActionResult> GetMyLoginHistory([FromQuery] int days = 30)
        {
            try
            {
                var email = User.FindFirst(ClaimTypes.Email)?.Value;
                if (string.IsNullOrWhiteSpace(email))
                {
                    return Unauthorized(new { Result = "fail", ErrorMessage = "User not authenticated" });
                }

                _logger.LogInformation($"[LOGIN-LOG-CTRL] Fetching login history for user: {email}");
                var history = await _loginLogService.GetUserLoginHistory(email, days);

                return Ok(new
                {
                    Result = "pass",
                    Data = history,
                    Count = history.Count
                });
            }
            catch (Exception ex)
            {
                _logger.LogError($"[LOGIN-LOG-CTRL] Error fetching login history: {ex.Message}");
                return StatusCode(500, new { Result = "fail", ErrorMessage = "Failed to retrieve login history" });
            }
        }

        /// <summary>
        /// Get company login history (Admin only)
        /// GET: api/loginlog/company?days=30
        /// Only admin/super_admin can view company login history
        /// </summary>
        [Authorize(Roles = "admin,super_admin")]
        [HttpGet("company")]
        public async Task<IActionResult> GetCompanyLoginHistory([FromQuery] int days = 30)
        {
            try
            {
                var companyId = User.FindFirst("CompanyId")?.Value;
                if (string.IsNullOrWhiteSpace(companyId))
                {
                    return BadRequest(new { Result = "fail", ErrorMessage = "Company ID not found in token" });
                }

                _logger.LogInformation($"[LOGIN-LOG-CTRL] Fetching login history for company: {companyId}");
                var history = await _loginLogService.GetCompanyLoginHistory(companyId, days);

                return Ok(new
                {
                    Result = "pass",
                    Data = history,
                    Count = history.Count
                });
            }
            catch (Exception ex)
            {
                _logger.LogError($"[LOGIN-LOG-CTRL] Error fetching company login history: {ex.Message}");
                return StatusCode(500, new { Result = "fail", ErrorMessage = "Failed to retrieve company login history" });
            }
        }

        /// <summary>
        /// Get all active sessions (Super Admin only)
        /// GET: api/loginlog/active-sessions
        /// Only super_admin can view all active sessions
        /// </summary>
        [Authorize(Roles = "super_admin")]
        [HttpGet("active-sessions")]
        public async Task<IActionResult> GetActiveSessions()
        {
            try
            {
                _logger.LogInformation($"[LOGIN-LOG-CTRL] Fetching all active sessions");
                var sessions = await _loginLogService.GetActiveSessions();

                return Ok(new
                {
                    Result = "pass",
                    Data = sessions,
                    Count = sessions.Count
                });
            }
            catch (Exception ex)
            {
                _logger.LogError($"[LOGIN-LOG-CTRL] Error fetching active sessions: {ex.Message}");
                return StatusCode(500, new { Result = "fail", ErrorMessage = "Failed to retrieve active sessions" });
            }
        }

        /// <summary>
        /// Get login statistics (Super Admin only)
        /// GET: api/loginlog/stats?days=30
        /// Only super_admin can view login statistics
        /// </summary>
        [Authorize(Roles = "super_admin")]
        [HttpGet("stats")]
        public async Task<IActionResult> GetLoginStats([FromQuery] int days = 30)
        {
            try
            {
                _logger.LogInformation($"[LOGIN-LOG-CTRL] Calculating login stats for last {days} days");
                var stats = await _loginLogService.GetLoginStats(null, days);

                return Ok(new
                {
                    Result = "pass",
                    Data = stats
                });
            }
            catch (Exception ex)
            {
                _logger.LogError($"[LOGIN-LOG-CTRL] Error calculating login stats: {ex.Message}");
                return StatusCode(500, new { Result = "fail", ErrorMessage = "Failed to calculate login stats" });
            }
        }

        /// <summary>
        /// Get company login statistics (Admin only)
        /// GET: api/loginlog/company-stats?days=30
        /// Only admin/super_admin can view company login statistics
        /// </summary>
        [Authorize(Roles = "admin,super_admin")]
        [HttpGet("company-stats")]
        public async Task<IActionResult> GetCompanyLoginStats([FromQuery] int days = 30)
        {
            try
            {
                var companyId = User.FindFirst("CompanyId")?.Value;
                if (string.IsNullOrWhiteSpace(companyId))
                {
                    return BadRequest(new { Result = "fail", ErrorMessage = "Company ID not found in token" });
                }

                _logger.LogInformation($"[LOGIN-LOG-CTRL] Calculating login stats for company: {companyId}");
                var stats = await _loginLogService.GetLoginStats(companyId, days);

                return Ok(new
                {
                    Result = "pass",
                    Data = stats
                });
            }
            catch (Exception ex)
            {
                _logger.LogError($"[LOGIN-LOG-CTRL] Error calculating company login stats: {ex.Message}");
                return StatusCode(500, new { Result = "fail", ErrorMessage = "Failed to calculate company login stats" });
            }
        }
    }
}
