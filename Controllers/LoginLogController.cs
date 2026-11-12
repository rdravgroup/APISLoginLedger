using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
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

        [HttpGet("myhistory")]
        public async Task<IActionResult> GetMyLoginHistory([FromQuery] int days = 30)
        {
            try
            {
                var email = User.FindFirst(ClaimTypes.Email)?.Value;
                if (string.IsNullOrWhiteSpace(email))
                    return Unauthorized(new { Result = "fail", ErrorMessage = "User not authenticated" });

                var history = await _loginLogService.GetUserLoginHistory(email, NormalizeDays(days));
                return Ok(new { Result = "pass", Data = history, Count = history.Count });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to retrieve current user's login history");
                return StatusCode(500, new { Result = "fail", ErrorMessage = "Failed to retrieve login history" });
            }
        }

        [Authorize(Roles = "admin,super_admin")]
        [HttpGet("company")]
        public async Task<IActionResult> GetCompanyLoginHistory([FromQuery] int days = 30, [FromQuery] string? companyId = null)
        {
            try
            {
                var tokenCompanyId = User.FindFirst("CompanyId")?.Value;
                var role = User.FindFirst(ClaimTypes.Role)?.Value?.ToLowerInvariant().Replace("-", "_");
                var canSelectCompany = role is "super_admin" or "superadmin";
                var effectiveCompanyId = canSelectCompany && !string.IsNullOrWhiteSpace(companyId) ? companyId : tokenCompanyId;
                if (string.IsNullOrWhiteSpace(effectiveCompanyId))
                    return BadRequest(new { Result = "fail", ErrorMessage = "Company ID not found in token" });

                var history = await _loginLogService.GetCompanyLoginHistory(effectiveCompanyId, NormalizeDays(days));
                return Ok(new { Result = "pass", Data = history, Count = history.Count });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to retrieve company login history");
                return StatusCode(500, new { Result = "fail", ErrorMessage = "Failed to retrieve company login history" });
            }
        }

        [Authorize(Roles = "super_admin")]
        [HttpGet("active-sessions")]
        public async Task<IActionResult> GetActiveSessions()
        {
            try
            {
                var sessions = await _loginLogService.GetActiveSessions();
                return Ok(new { Result = "pass", Data = sessions, Count = sessions.Count });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to retrieve active sessions");
                return StatusCode(500, new { Result = "fail", ErrorMessage = "Failed to retrieve active sessions" });
            }
        }

        [Authorize(Roles = "super_admin")]
        [HttpGet("stats")]
        public async Task<IActionResult> GetLoginStats([FromQuery] int days = 30)
        {
            try
            {
                var stats = await _loginLogService.GetLoginStats(null, NormalizeDays(days));
                return Ok(new { Result = "pass", Data = stats });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to calculate login statistics");
                return StatusCode(500, new { Result = "fail", ErrorMessage = "Failed to calculate login statistics" });
            }
        }

        [Authorize(Roles = "admin,super_admin")]
        [HttpGet("company-stats")]
        public async Task<IActionResult> GetCompanyLoginStats([FromQuery] int days = 30, [FromQuery] string? companyId = null)
        {
            try
            {
                var tokenCompanyId = User.FindFirst("CompanyId")?.Value;
                var role = User.FindFirst(ClaimTypes.Role)?.Value?.ToLowerInvariant().Replace("-", "_");
                var canSelectCompany = role is "super_admin" or "superadmin";
                var effectiveCompanyId = canSelectCompany && !string.IsNullOrWhiteSpace(companyId) ? companyId : tokenCompanyId;
                if (string.IsNullOrWhiteSpace(effectiveCompanyId))
                    return BadRequest(new { Result = "fail", ErrorMessage = "Company ID not found in token" });

                var stats = await _loginLogService.GetLoginStats(effectiveCompanyId, NormalizeDays(days));
                return Ok(new { Result = "pass", Data = stats });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to calculate company login statistics");
                return StatusCode(500, new { Result = "fail", ErrorMessage = "Failed to calculate company login statistics" });
            }
        }

        private static int NormalizeDays(int days) => Math.Clamp(days, 1, 365);
    }
}
