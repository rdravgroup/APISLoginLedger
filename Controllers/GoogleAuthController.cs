using Google.Apis.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using store_app_apis.Helper;
using store_app_apis.Modal;
using store_app_apis.Service;

namespace store_app_apis.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class GoogleAuthController : ControllerBase
    {
        private readonly IUserService _userService;
        private readonly IRefreshHandler _refreshHandler;
        private readonly ILoginLogService _loginLogService;
        private readonly IConfiguration _configuration;
        private readonly ILogger<GoogleAuthController> _logger;

        public GoogleAuthController(IUserService userService, IRefreshHandler refreshHandler, ILoginLogService loginLogService, IConfiguration configuration, ILogger<GoogleAuthController> logger)
        {
            _userService = userService;
            _refreshHandler = refreshHandler;
            _loginLogService = loginLogService;
            _configuration = configuration;
            _logger = logger;
        }

        /// <summary>
        /// Authenticate user with Google OAuth 2.0
        /// </summary>
        /// <param name="request">Google Auth DTO containing ID token</param>
        /// <returns>Token response or error</returns>
        [HttpPost("authenticate")]
        public async Task<IActionResult> GoogleAuthenticate([FromBody] GoogleAuthDTO request)
        {
            try
            {
                if (string.IsNullOrEmpty(request?.IdToken))
                {
                    return BadRequest(new APIResponse
                    {
                        Result = "fail",
                        ErrorMessage = "Google ID token is required"
                    });
                }

                var clientId = _configuration["GoogleAuth:ClientId"];
                
                if (string.IsNullOrEmpty(clientId))
                {
                    _logger.LogError("Google OAuth ClientId not configured");
                    return StatusCode(500, new APIResponse
                    {
                        Result = "fail",
                        ErrorMessage = "Server configuration error"
                    });
                }
                
                // Verify Google token
                var payload = await GoogleJsonWebSignature.ValidateAsync(request.IdToken, new GoogleJsonWebSignature.ValidationSettings
                {
                    Audience = new[] { clientId }
                });

                if (payload == null)
                {
                    _logger.LogWarning("Invalid Google token received");
                    return BadRequest(new APIResponse
                    {
                        Result = "fail",
                        ErrorMessage = "Invalid Google token"
                    });
                }

                _logger.LogInformation("Google token validated for user: {Email}", payload.Email);

                // Check if user exists
                var existingUser = await _userService.GetUserByEmail(payload.Email);
                
                if (existingUser != null)
                {
                    // User exists - login
                    _logger.LogInformation("Existing user login: {Email}", payload.Email);
                    var tokenResponse = await _refreshHandler.GenerateJwtToken(existingUser);
                    var ipAddress = LoginLogHelper.GetClientIpAddress(HttpContext);
                    var userAgent = LoginLogHelper.GetUserAgent(HttpContext);
                    await _loginLogService.LogLogin(
                        userId: existingUser.Username ?? existingUser.Email,
                        email: existingUser.Email,
                        companyId: existingUser.CompanyId ?? string.Empty,
                        userRole: existingUser.Role,
                        authMethod: "Google",
                        ipAddress: ipAddress,
                        userAgent: userAgent,
                        deviceInfo: LoginLogHelper.GetDeviceInfo(userAgent),
                        remarks: "Successful Google login");
                    return Ok(tokenResponse);
                }
                else
                {
                    // User doesn't exist - register
                    _logger.LogInformation("Registering new Google OAuth user: {Email}", payload.Email);
                    
                    var newUser = new UserRegister
                    {
                        Email = payload.Email,
                        //Name = payload.Name,
                        //Password = Guid.NewGuid().ToString(), // Random password for OAuth users
                        //Phone = "",
                        Role = "user"
                    };

                    var registerResult = await _userService.UserInitialRegistration(
                        new Modal.UserInitialRegister { Email = payload.Email }
                    );

                    if (registerResult?.Result == "pass")
                    {
                        _logger.LogInformation("New Google OAuth user registered successfully: {Email}", payload.Email);
                        // Retrieve the registered user
                        var user = await _userService.GetUserByEmail(payload.Email);
                        if (user != null)
                        {
                            var tokenResponse = await _refreshHandler.GenerateJwtToken(user);
                            var ipAddress = LoginLogHelper.GetClientIpAddress(HttpContext);
                            var userAgent = LoginLogHelper.GetUserAgent(HttpContext);
                            await _loginLogService.LogLogin(
                                userId: user.Username ?? user.Email,
                                email: user.Email,
                                companyId: user.CompanyId ?? string.Empty,
                                userRole: user.Role,
                                authMethod: "Google",
                                ipAddress: ipAddress,
                                userAgent: userAgent,
                                deviceInfo: LoginLogHelper.GetDeviceInfo(userAgent),
                                remarks: "Successful Google registration login");
                            return Ok(tokenResponse);
                        }
                    }

                    _logger.LogError("Failed to register new Google OAuth user: {Email}", payload.Email);
                    return BadRequest(new APIResponse
                    {
                        Result = "fail",
                        ErrorMessage = "Registration failed"
                    });
                }
            }
            catch (InvalidJwtException ex)
            {
                _logger.LogError(ex, "JWT validation failed: {Message}", ex.Message);
                return BadRequest(new APIResponse
                {
                    Result = "fail",
                    ErrorMessage = "Invalid Google token format"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Google OAuth authentication failed: {Message}", ex.Message);
                return StatusCode(500, new APIResponse
                {
                    Result = "fail",
                    ErrorMessage = "Authentication service unavailable"
                });
            }
        }

        /// <summary>
        /// Get Google OAuth configuration for frontend
        /// </summary>
        /// <returns>Google OAuth configuration</returns>
        [HttpGet("config")]
        public IActionResult GetGoogleAuthConfig()
        {
            try
            {
                var config = new
                {
                    ClientId = _configuration["GoogleAuth:ClientId"],
                    ProjectId = _configuration["GoogleAuth:ProjectId"],
                    AuthUri = _configuration["GoogleAuth:AuthUri"],
                    TokenUri = _configuration["GoogleAuth:TokenUri"],
                    AuthProviderX509CertUrl = _configuration["GoogleAuth:AuthProviderX509CertUrl"],
                    JavaScriptOrigins = _configuration.GetSection("GoogleAuth:JavaScriptOrigins").Get<string[]>()
                };

                return Ok(config);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to get Google OAuth config: {Message}", ex.Message);
                return StatusCode(500, new APIResponse
                {
                    Result = "fail",
                    ErrorMessage = "Failed to get OAuth configuration"
                });
            }
        }
    }
}
