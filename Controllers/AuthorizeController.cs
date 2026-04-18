using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using store_app_apis.Modal;
using store_app_apis.Repos;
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
        private readonly StoreAppContext context;
        private readonly JwtSettings jwtSettings;
        private readonly IRefreshHandler refresh;
        public AuthorizeController(StoreAppContext context, IOptions<JwtSettings> options, IRefreshHandler refresh)
        {
            this.context = context;
            this.jwtSettings = options.Value;
            this.refresh = refresh;
        }

        [HttpPost("GenerateToken")]
        public async Task<IActionResult> GenerateToken([FromBody] UserCred userCred)
        {
            // Find user by email instead of username
            var user = await this.context.TblUsers
                .FirstOrDefaultAsync(item => item.Email == userCred.Email);

            if (user != null)
            {
                // Check if account is locked
                if (user.Islocked == true)
                {
                    return Unauthorized(new { message = "Account is locked. Please contact support." });
                }

                // Verify password using bcrypt
                if (!BCrypt.Net.BCrypt.Verify(userCred.Password, user.Password))
                {
                    // Increment failed attempts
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

                // Reset failed attempts on successful login
                user.Failattempt = 0;
                await this.context.SaveChangesAsync();

                // Generate Token
                var tokenhandler = new JwtSecurityTokenHandler();
                var tokenkey = Encoding.ASCII.GetBytes(this.jwtSettings.securitykey);
                var tokendesc = new SecurityTokenDescriptor
                {
                    Subject = new ClaimsIdentity(new Claim[]
                    {
                        new Claim(ClaimTypes.Name, user.Email),   // use email as identity
                        new Claim(ClaimTypes.Role, user.Role ?? "User"),
                        new Claim("CompanyId", user.CompanyId ?? "")  // ✅ Add CompanyId for company-level filtering
                    }),
                    Expires = DateTime.UtcNow.AddMinutes(15),
                    SigningCredentials = new SigningCredentials(
                        new SymmetricSecurityKey(tokenkey),
                        SecurityAlgorithms.HmacSha256
                    )
                };
                var token = tokenhandler.CreateToken(tokendesc);
                var finaltoken = tokenhandler.WriteToken(token);

                return Ok(new TokenResponse()
                {
                    Token = finaltoken,
                    RefreshToken = await this.refresh.GenerateToken(userCred.Email),
                    UserRole = user.Role
                });
            }
            else
            {
                return Unauthorized(new { message = "Invalid email or password" });
            }
        }


        [HttpPost("GenerateRefreshToken")]
        public async Task<IActionResult> GenerateToken([FromBody] TokenResponse token)
        {
            try
            {
                if (token == null || string.IsNullOrWhiteSpace(token.Token) || string.IsNullOrWhiteSpace(token.RefreshToken))
                {
                    return Unauthorized(new { message = "Invalid token or refresh token" });
                }

                // Validate refresh token exists in database
                var _refreshtoken = await this.context.TblRefreshtokens
                    .FirstOrDefaultAsync(item => item.Refreshtoken == token.RefreshToken);
                
                if (_refreshtoken == null)
                {
                    return Unauthorized(new { message = "Invalid refresh token" });
                }

                // Validate JWT token - extract claims without strict lifetime validation
                var tokenhandler = new JwtSecurityTokenHandler();
                var tokenkey = Encoding.ASCII.GetBytes(this.jwtSettings.securitykey);
                SecurityToken securityToken;
                
                try
                {
                    // Validate token signature and structure (but not lifetime - token might be expired)
                    var principal = tokenhandler.ValidateToken(token.Token, new TokenValidationParameters()
                    {
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = new SymmetricSecurityKey(tokenkey),
                        ValidateIssuer = false,
                        ValidateAudience = false,
                        ValidateLifetime = false,  // ✅ Disable lifetime validation for refresh
                        ClockSkew = TimeSpan.Zero
                    }, out securityToken);

                    var _token = securityToken as JwtSecurityToken;
                    if (_token == null || !_token.Header.Alg.Equals(SecurityAlgorithms.HmacSha256))
                    {
                        return Unauthorized(new { message = "Invalid token algorithm" });
                    }

                    // Extract username/email from token claims
                    string? username = principal.Identity?.Name;
                    if (string.IsNullOrWhiteSpace(username))
                    {
                        return Unauthorized(new { message = "Invalid token claims" });
                    }

                    // Verify refresh token belongs to this user
                    var _existdata = await this.context.TblRefreshtokens.FirstOrDefaultAsync(
                        item => item.Userid == username && item.Refreshtoken == token.RefreshToken);
                    
                    if (_existdata == null)
                    {
                        return Unauthorized(new { message = "Refresh token does not match user" });
                    }

                    // Get user from database
                    var user = await this.context.TblUsers
                        .FirstOrDefaultAsync(u => u.Email == username || u.Username == username);
                    
                    if (user == null || user.Isactive == false)
                    {
                        return Unauthorized(new { message = "User not found or inactive" });
                    }

                    // Generate new JWT token using unified method
                    var newTokenResponse = await this.refresh.GenerateJwtToken(user);

                    return Ok(newTokenResponse);
                }
                catch (SecurityTokenException ex)
                {
                    return Unauthorized(new { message = $"Token validation failed: {ex.Message}" });
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[REFRESH-TOKEN] Error: {ex.Message}\nStackTrace: {ex.StackTrace}");
                return StatusCode(500, new { message = "Internal server error during token refresh" });
            }
        }
    }
}




