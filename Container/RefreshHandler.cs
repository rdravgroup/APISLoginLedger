using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using store_app_apis.Modal;
using store_app_apis.Repos;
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

        public async Task<string> GenerateToken(string userid)
        {
            var randomnumber = new byte[32];
            using (var randomnumbergenerator = RandomNumberGenerator.Create())
            {
                randomnumbergenerator.GetBytes(randomnumber);
                string refreshtoken = Convert.ToBase64String(randomnumber);
                var Existtoken = this.context.TblRefreshtokens.FirstOrDefaultAsync(item => item.Userid == userid).Result;
                if (Existtoken != null)
                {
                    Existtoken.Refreshtoken = refreshtoken;
                    await this.context.SaveChangesAsync();
                }
                else
                {
                  await this.context.TblRefreshtokens.AddAsync(new TblRefreshtoken
                  {
                      Userid = userid,
                      Tokenid = new Random().Next().ToString(),
                      Refreshtoken = refreshtoken
                  });
                }
                await this.context.SaveChangesAsync();
                return refreshtoken;

            }
        }

        /// <summary>
        /// Unified JWT Token generation method
        /// Used for: Password login, OTP login, Google OAuth login
        /// </summary>
        public async Task<TokenResponse> GenerateJwtToken(TblUser user)
        {
            logger?.LogInformation($"[JWT-GENERATION] Generating JWT token for user: {user.Email}");
            
            try
            {
                // Validate user
                if (user == null)
                {
                    throw new ArgumentNullException(nameof(user), "User cannot be null");
                }

                if (string.IsNullOrWhiteSpace(user.Email))
                {
                    throw new InvalidOperationException("User email is required for token generation");
                }

                // Generate JWT Token
                var tokenhandler = new JwtSecurityTokenHandler();
                var tokenkey = Encoding.ASCII.GetBytes(this.jwtSettings.securitykey);
                var tokendesc = new SecurityTokenDescriptor
                {
                    Subject = new ClaimsIdentity(new Claim[]
                    {
                        new Claim(ClaimTypes.Name, user.Email),   // Use email as identity
                        new Claim(ClaimTypes.Role, user.Role ?? "User"),
                        new Claim("CompanyId", user.CompanyId ?? ""),  // Add CompanyId for company-level filtering
                        new Claim("UserId", user.Username ?? "")       // Add UserId for reference
                    }),
                    Expires = DateTime.UtcNow.AddMinutes(15),  // Short-lived JWT token
                    SigningCredentials = new SigningCredentials(
                        new SymmetricSecurityKey(tokenkey),
                        SecurityAlgorithms.HmacSha256
                    )
                };

                var token = tokenhandler.CreateToken(tokendesc);
                var finaltoken = tokenhandler.WriteToken(token);

                // Generate refresh token
                var refreshToken = await this.GenerateToken(user.Email);

                logger?.LogInformation($"[JWT-GENERATION] Token generated successfully for user: {user.Email}");

                return new TokenResponse()
                {
                    Token = finaltoken,
                    RefreshToken = refreshToken,
                    UserRole = user.Role
                };
            }
            catch (Exception ex)
            {
                logger?.LogError($"[JWT-GENERATION] Error generating token: {ex.Message}");
                throw;
            }
        }
    }
}
