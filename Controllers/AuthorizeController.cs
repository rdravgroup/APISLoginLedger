using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using store_app_apis.Container;
using store_app_apis.Helper;
using store_app_apis.Modal;
using store_app_apis.Repos;
using store_app_apis.Repos.Models;
using store_app_apis.Service;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using BCrypt.Net;

namespace store_app_apis.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthorizeController : ControllerBase
    {
        private const string RefreshCookieName = "cc_refresh_token";
        private const string DeviceCookieName = "cc_device_id";
        private readonly StoreAppContext context;
        private readonly JwtSettings jwtSettings;
        private readonly IRefreshHandler refresh;
        private readonly ILoginLogService loginLogService;
        private readonly ILogger<AuthorizeController> logger;

        public sealed class PasswordLoginRequest
        {
            public string? Email { get; set; }
            public string? Username { get; set; }
            public string? Identifier { get; set; }
            public string? Password { get; set; }
        }

        public AuthorizeController(StoreAppContext context, IOptions<JwtSettings> options, IRefreshHandler refresh, ILoginLogService loginLogService, ILogger<AuthorizeController> logger)
        {
            this.context = context;
            this.jwtSettings = options.Value;
            this.refresh = refresh;
            this.loginLogService = loginLogService;
            this.logger = logger;
        }

        [HttpPost("loginwithpassword")]
        public async Task<IActionResult> LoginWithPassword([FromBody] PasswordLoginRequest userCred)
        {
            return await GenerateToken(userCred);
        }

        [HttpPost("GenerateToken")]
        public async Task<IActionResult> GenerateToken([FromBody] PasswordLoginRequest userCred)
        {
            if (userCred == null)
            {
                return Unauthorized(new { message = "Invalid login request" });
            }

            var loginIdentifier = !string.IsNullOrWhiteSpace(userCred.Email)
                ? userCred.Email
                : !string.IsNullOrWhiteSpace(userCred.Username)
                    ? userCred.Username
                    : userCred.Identifier;

            if (string.IsNullOrWhiteSpace(loginIdentifier) || string.IsNullOrWhiteSpace(userCred.Password))
            {
                return Unauthorized(new { message = "Email/username and password are required" });
            }

            var user = await this.context.TblUsers.FirstOrDefaultAsync(item => item.Email == loginIdentifier || item.Username == loginIdentifier);
            if (user == null)
            {
                return Unauthorized(new { message = "Invalid email or password" });
            }

            if (user.Islocked == true)
            {
                return Unauthorized(new { message = "Account is locked. Please contact support." });
            }

            if (!BCrypt.Net.BCrypt.Verify(userCred.Password, user.Password))
            {
                user.Failattempt++;
                if (user.Failattempt >= 5)
                {
                    user.Islocked = true;
                    await this.context.SaveChangesAsync();
                    return Unauthorized(new { message = "Account locked after 5 failed attempts." });
                }
                await this.context.SaveChangesAsync();
                return Unauthorized(new { message = "Invalid credentials" });
            }

            user.Failattempt = 0;
            await this.context.SaveChangesAsync();

            var tokenResponse = await this.refresh.GenerateJwtToken(user);
            var ipAddress = LoginLogHelper.GetClientIpAddress(HttpContext);
            var userAgent = LoginLogHelper.GetUserAgent(HttpContext);
            await this.loginLogService.LogLogin(
                userId: user.Username ?? user.Email,
                email: user.Email,
                companyId: user.CompanyId ?? string.Empty,
                userRole: user.Role,
                authMethod: "Password",
                ipAddress: ipAddress,
                userAgent: userAgent,
                deviceInfo: LoginLogHelper.GetDeviceInfo(userAgent),
                remarks: "Successful password login");

            return Ok(tokenResponse);
        }

        [HttpPost("GenerateRefreshToken")]
        public async Task<IActionResult> GenerateRefreshToken([FromBody] TokenResponse token)
        {
            try
            {
                if (token == null || string.IsNullOrWhiteSpace(token.Token) || string.IsNullOrWhiteSpace(token.RefreshToken))
                {
                    return Unauthorized(new { message = "Invalid token or refresh token" });
                }

                var tokenHash = RefreshHandler.HashToken(token.RefreshToken);
                var refreshTokenRow = await this.context.TblRefreshtokens
                    .FirstOrDefaultAsync(item => (item.TokenHash == tokenHash || item.Refreshtoken == token.RefreshToken) && item.IsRevoked != true);

                if (refreshTokenRow == null || refreshTokenRow.ExpiresAt <= DateTime.UtcNow)
                {
                    return Unauthorized(new { message = "Invalid refresh token" });
                }

                var tokenhandler = new JwtSecurityTokenHandler();
                var tokenkey = Encoding.ASCII.GetBytes(this.jwtSettings.securitykey);
                var principal = tokenhandler.ValidateToken(token.Token, new TokenValidationParameters()
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(tokenkey),
                    ValidateIssuer = false,
                    ValidateAudience = false,
                    ValidateLifetime = false,
                    ClockSkew = TimeSpan.Zero
                }, out var securityToken);

                if (securityToken is not JwtSecurityToken jwtToken || !jwtToken.Header.Alg.Equals(SecurityAlgorithms.HmacSha256))
                {
                    return Unauthorized(new { message = "Invalid token algorithm" });
                }

                var username = principal.Identity?.Name;
                if (string.IsNullOrWhiteSpace(username) || refreshTokenRow.Userid != username)
                {
                    return Unauthorized(new { message = "Refresh token does not match user" });
                }

                    var sessionId = principal.FindFirst("SessionId")?.Value;
                    if (string.IsNullOrWhiteSpace(sessionId) || !await HasActiveSession(username, sessionId))
                    {
                        return Unauthorized(new { code = "SINGLE_DEVICE_SESSION_REPLACED", message = "This session was replaced by a login on another device." });
                    }

                var user = await this.context.TblUsers.FirstOrDefaultAsync(u => u.Email == username || u.Username == username);
                if (user == null || user.Isactive == false)
                {
                    return Unauthorized(new { message = "User not found or inactive" });
                }

                return Ok(await this.refresh.GenerateJwtToken(user, sessionId));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[REFRESH-TOKEN] Error: {ex.Message}\nStackTrace: {ex.StackTrace}");
                return StatusCode(500, new { message = "Internal server error during token refresh" });
            }
        }

        public sealed class ClientAuthDiagnosticRequest
        {
            public int Status { get; set; }
            public string? RequestPath { get; set; }
            public string? CurrentRoute { get; set; }
            public string? ResponseCode { get; set; }
            public bool HadBearerToken { get; set; }
            public string? RedirectDecision { get; set; }
        }

        [AllowAnonymous]
        [EnableRateLimiting("apiLimiter")]
        [HttpPost("client-auth-diagnostic")]
        public IActionResult LogClientAuthDiagnostic([FromBody] ClientAuthDiagnosticRequest? diagnostic)
        {
            if (diagnostic?.Status != StatusCodes.Status401Unauthorized)
                return BadRequest(new { message = "Only 401 diagnostics are accepted" });

            var allowedDecisions = new HashSet<string>(StringComparer.Ordinal)
            {
                "preserve-auth-route-for-caller",
                "login-session-replaced",
                "ignore-stale-401",
                "login"
            };
            var redirectDecision = allowedDecisions.Contains(diagnostic.RedirectDecision ?? string.Empty)
                ? diagnostic.RedirectDecision
                : "unknown";
            var responseCode = string.Equals(diagnostic.ResponseCode, "SINGLE_DEVICE_SESSION_REPLACED", StringComparison.Ordinal)
                ? diagnostic.ResponseCode
                : "none";

            this.logger.LogWarning(
                "[AUTH-CLIENT-401] requestPath={RequestPath} currentRoute={CurrentRoute} hadBearerToken={HadBearerToken} responseCode={ResponseCode} redirectDecision={RedirectDecision} traceId={TraceId}",
                SanitizeDiagnosticPath(diagnostic.RequestPath),
                SanitizeDiagnosticPath(diagnostic.CurrentRoute),
                diagnostic.HadBearerToken,
                responseCode,
                redirectDecision,
                HttpContext.TraceIdentifier);

            return NoContent();
        }

        private static string SanitizeDiagnosticPath(string? path)
        {
            if (string.IsNullOrWhiteSpace(path) || !path.StartsWith('/')) return "unknown";
            return new string(path.Take(180)
                .Where(character => char.IsLetterOrDigit(character) || "/-_.:[]".Contains(character))
                .ToArray());
        }

        [Authorize]
        [HttpPost("logout")]
        public async Task<IActionResult> Logout([FromBody] LogoutRequest? request = null)
        {
            var reason = request?.Reason ?? "manual";
            var username = User.FindFirst(ClaimTypes.Name)?.Value ?? "unknown";
            var sessionId = User.FindFirst("SessionId")?.Value;
            this.logger.LogInformation("[AUTH-LOGOUT] username={Username} reason={Reason} session={SessionId}", username, reason, sessionId ?? "n/a");

            var refreshToken = Request.Cookies[RefreshCookieName];
            var deviceId = Request.Cookies[DeviceCookieName];
            if (!string.IsNullOrWhiteSpace(refreshToken))
            {
                var tokenHash = RefreshHandler.HashToken(refreshToken);
                var tokens = await this.context.TblRefreshtokens
                    .Where(t => (t.TokenHash == tokenHash || t.Refreshtoken == refreshToken) && (string.IsNullOrWhiteSpace(deviceId) || t.DeviceId == deviceId))
                    .ToListAsync();

                foreach (var token in tokens)
                {
                    token.IsRevoked = true;
                    token.RevokedAt = DateTime.UtcNow;
                }

                await this.context.SaveChangesAsync();
            }

            if (!string.IsNullOrWhiteSpace(sessionId) && !string.IsNullOrWhiteSpace(username))
            {
                var marker = await this.context.TblRefreshtokens.FirstOrDefaultAsync(item =>
                    item.Userid == username && item.Tokenid == $"SESSION:{sessionId}" && item.IsRevoked != true);
                if (marker != null)
                {
                    marker.IsRevoked = true;
                    marker.RevokedAt = DateTime.UtcNow;
                    await this.context.SaveChangesAsync();
                }
            }

            ClearAuthCookies();
            return Ok(new { Result = "pass", Message = "Logged out successfully", Reason = reason });
        }

        private Task<bool> HasActiveSession(string username, string sessionId)
        {
            return this.context.TblRefreshtokens.AnyAsync(item =>
                item.Userid == username
                && item.Tokenid == $"SESSION:{sessionId}"
                && item.IsRevoked != true
                && item.ExpiresAt > DateTime.UtcNow);
        }

        private void ClearAuthCookies()
        {
            Response.Cookies.Delete(RefreshCookieName, BuildCookieOptions(DateTimeOffset.UtcNow.AddDays(-1)));
            Response.Cookies.Delete(DeviceCookieName, BuildCookieOptions(DateTimeOffset.UtcNow.AddDays(-1)));
        }

        private CookieOptions BuildCookieOptions(DateTimeOffset expires)
        {
            return new CookieOptions
            {
                HttpOnly = true,
                Secure = Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                Expires = expires,
                Path = "/"
            };
        }

    }

    public class LogoutRequest
    {
        public string? Reason { get; set; }
        public string? Source { get; set; }
    }
}


