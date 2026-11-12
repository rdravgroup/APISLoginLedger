using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using store_app_apis.Modal;
using store_app_apis.Repos.Models;
using store_app_apis.Service;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace store_app_apis.Container
{
    public class RefreshHandler : IRefreshHandler
    {
        private readonly Repos.StoreAppContext context;
        private readonly JwtSettings jwtSettings;
        private readonly ILogger<RefreshHandler>? logger;

        public RefreshHandler(Repos.StoreAppContext context, IOptions<JwtSettings> options, ILogger<RefreshHandler>? logger = null)
        {
            this.context = context;
            this.jwtSettings = options.Value;
            this.logger = logger;
        }

        public async Task<string> GenerateToken(string userid, string? deviceId = null, string? deviceInfo = null, string? ipAddress = null, int expiryDays = 30)
        {
            var randomnumber = RandomNumberGenerator.GetBytes(64);
            var refreshToken = Convert.ToBase64String(randomnumber);
            var tokenHash = HashToken(refreshToken);
            var effectiveDeviceId = string.IsNullOrWhiteSpace(deviceId) ? "legacy" : deviceId;

            var activeTokens = await this.context.TblRefreshtokens
                .Where(item => item.Userid == userid
                    && item.DeviceId == effectiveDeviceId
                    && item.Tokenid != null
                    && !item.Tokenid.StartsWith("SESSION:")
                    && item.IsRevoked != true)
                .ToListAsync();

            foreach (var activeToken in activeTokens)
            {
                activeToken.IsRevoked = true;
                activeToken.RevokedAt = DateTime.UtcNow;
            }

            await this.context.TblRefreshtokens.AddAsync(new TblRefreshtoken
            {
                Userid = userid,
                Tokenid = Guid.NewGuid().ToString("N"),
                Refreshtoken = refreshToken,
                TokenHash = tokenHash,
                DeviceId = effectiveDeviceId,
                DeviceInfo = deviceInfo,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddDays(expiryDays),
                IsRevoked = false,
                CreatedIp = ipAddress
            });

            await this.context.SaveChangesAsync();
            return refreshToken;
        }

        public async Task<TokenResponse> GenerateJwtToken(TblUser user, string? sessionId = null)
        {
            logger?.LogInformation($"[JWT-GENERATION] Generating JWT token for user: {user.Email}");

            if (user == null)
            {
                throw new ArgumentNullException(nameof(user), "User cannot be null");
            }

            if (string.IsNullOrWhiteSpace(user.Email))
            {
                throw new InvalidOperationException("User email is required for token generation");
            }

            sessionId ??= await StartSingleDeviceSession(user);

            var tokenhandler = new JwtSecurityTokenHandler();
            var tokenkey = Encoding.ASCII.GetBytes(this.jwtSettings.securitykey);
            var tokendesc = new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity(new Claim[]
                {
                    new Claim(ClaimTypes.Name, user.Email),
                    new Claim(ClaimTypes.Role, user.Role ?? "User"),
                    new Claim("CompanyId", user.CompanyId ?? ""),
                    new Claim("UserId", user.Username ?? ""),
                    new Claim("SessionId", sessionId)
                }),
                Expires = DateTime.UtcNow.AddMinutes(15),
                SigningCredentials = new SigningCredentials(
                    new SymmetricSecurityKey(tokenkey),
                    SecurityAlgorithms.HmacSha256
                )
            };

            var token = tokenhandler.CreateToken(tokendesc);
            var finaltoken = tokenhandler.WriteToken(token);
            var refreshToken = await GenerateToken(user.Email);

            return new TokenResponse()
            {
                Token = finaltoken,
                RefreshToken = refreshToken,
                UserRole = user.Role ?? string.Empty,
                Username = user.Username ?? user.Email,
                Email = user.Email,
                CompanyId = user.CompanyId,
                RequiresPasswordChange = user.MustChangePassword
            };
        }

        public async Task<string> StartSingleDeviceSession(TblUser user)
        {
            var sessionId = Guid.NewGuid().ToString("N");
            var activeSessions = await context.TblRefreshtokens
                .Where(item => item.Userid == user.Email && item.IsRevoked != true)
                .ToListAsync();

            foreach (var session in activeSessions)
            {
                session.IsRevoked = true;
                session.RevokedAt = DateTime.UtcNow;
            }

            await context.TblRefreshtokens.AddAsync(new TblRefreshtoken
            {
                Userid = user.Email,
                Tokenid = $"SESSION:{sessionId}",
                DeviceId = "single-device-session",
                DeviceInfo = "JWT session marker",
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddDays(30),
                IsRevoked = false
            });
            await context.SaveChangesAsync();
            return sessionId;
        }

        public Task<string?> GetActiveSessionId(string username)
        {
            return context.TblRefreshtokens
                .Where(item => item.Userid == username
                    && item.Tokenid != null
                    && item.Tokenid.StartsWith("SESSION:")
                    && item.IsRevoked != true
                    && item.ExpiresAt > DateTime.UtcNow)
                .OrderByDescending(item => item.CreatedAt)
                .Select(item => item.Tokenid!.Substring("SESSION:".Length))
                .FirstOrDefaultAsync();
        }

        public static string HashToken(string token)
        {
            using var sha = SHA256.Create();
            return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(token)));
        }
    }
}
