using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using store_app_apis.Modal;
using store_app_apis.Service;
using store_app_apis.Helper;
using System.Data;
using System.Diagnostics;

namespace store_app_apis.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class UserController : ControllerBase
    {
        private readonly IUserService userService;
        private readonly ILoginLogService loginLogService;

            public UserController(IUserService service, ILoginLogService loginLogService)
        {
            this.userService = service;
            this.loginLogService = loginLogService;
        }

        [Authorize]
        [HttpPost("updateprofile")]
        public async Task<IActionResult> UpdateProfile([FromBody] UserProfileUpdateRequest req)
        {
            // Extract current user from JWT token claims
            var currentUsername = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
            if (string.IsNullOrEmpty(currentUsername))
            {
                return Unauthorized(new { Result = "fail", ErrorMessage = "User not authenticated" });
            }

            // If target username is not specified, update current user's profile
            string targetUsername = string.IsNullOrEmpty(req.Username) ? currentUsername : req.Username;

            // Pass NewUsername to allow changing username when allowed
            var data = await this.userService.UpdateProfile(currentUsername, targetUsername, req.Name, req.Phone, req.Address, req.NewUsername);
            return Ok(data);
        }

        [HttpPost("initialregistration")]
        public async Task<IActionResult> InitialRegistration(Modal.UserInitialRegister userRegister)
        {
            var data = await this.userService.UserInitialRegistration(userRegister);
            return Ok(data);
        }

        [HttpPost("requestloginotp")]
        [EnableRateLimiting("otpLimiter")]  // ✅ Apply strict OTP rate limiter
        public async Task<IActionResult> RequestLoginOtp(Modal.LoginOtpRequest req)
        {
            // ✅ Extract client IP for IP-based rate limiting
            var ipAddress = LoginLogHelper.GetClientIpAddress(HttpContext);
            var data = await this.userService.RequestLoginOtp(req.Email, ipAddress);
            return Ok(data);
        }

        [HttpPost("verifyloginotp")]
        public async Task<IActionResult> VerifyLoginOtp(Modal.LoginOtpVerify req)
        {
            var token = await this.userService.VerifyLoginOtp(req.Email, req.otptext);
            if (token == null)
            {
                return Unauthorized(new { Result = "fail", ErrorMessage = "Invalid OTP or email" });
            }

            var user = await this.userService.GetUserByEmail(req.Email);
            if (user != null)
            {
                var ipAddress = LoginLogHelper.GetClientIpAddress(HttpContext);
                var userAgent = LoginLogHelper.GetUserAgent(HttpContext);
                await this.loginLogService.LogLogin(
                    userId: user.Username ?? user.Email,
                    email: user.Email,
                    companyId: user.CompanyId ?? string.Empty,
                    userRole: user.Role,
                    authMethod: "OTP",
                    ipAddress: ipAddress,
                    userAgent: userAgent,
                    deviceInfo: LoginLogHelper.GetDeviceInfo(userAgent),
                    remarks: "Successful OTP login");
            }

            return Ok(token);
        }

        [HttpPost("confirmregisteration")]
        public async Task<IActionResult> confirmregisteration([FromBody] Modal.LoginOtpVerify req)
        {
            // Using LoginOtpVerify model which has email and otptext
            var data = await this.userService.ConfirmRegister(req.Email, req.otptext);
            return Ok(data);
        }

        [Authorize(Roles = "super_admin")]
        [HttpPost("updaterole")]
        public async Task<IActionResult> updaterole(UpdateRole _data)
        {
            // Validate input
            if (_data?.username == null || _data?.role == null)
            {
                return BadRequest(new { Result = "fail", ErrorMessage = "Username and role are required" });
            }

            // Extract username from JWT token claims
            var requestedByUsername = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
            if (string.IsNullOrEmpty(requestedByUsername))
            {
                return Unauthorized(new { Result = "fail", ErrorMessage = "User not authenticated" });
            }

            var data = await this.userService.UpdateRole(requestedByUsername, _data.username, _data.role);
            return Ok(data);
        }
 
        [Authorize(Roles = "super_admin")]
        [HttpGet("GetAll")]
        public async Task<IActionResult> GetAll()
        {
            // Extract current user from JWT token claims for role-based filtering
            var currentUsername = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
            
            if (string.IsNullOrEmpty(currentUsername))
            {
                return Unauthorized(new { Result = "fail", ErrorMessage = "User not authenticated" });
            }

            var data = await this.userService.Getall(currentUsername);
            if (data == null)
            {
                return NotFound();
            }
            return Ok(data);
        }

        /// <summary>
        /// Enhanced endpoint: Get all users with company details and additional user information
        /// Includes company address, GST, banking info, and user audit fields
        /// </summary>
        [Authorize(Roles = "super_admin")]
        [HttpGet("GetAllDetailed")]
        public async Task<IActionResult> GetAllDetailed()
        {
            // Extract current user from JWT token claims for role-based filtering
            var currentUsername = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
            
            if (string.IsNullOrEmpty(currentUsername))
            {
                return Unauthorized(new { Result = "fail", ErrorMessage = "User not authenticated" });
            }

            var data = await this.userService.GetallDetailed(currentUsername);
            if (data == null)
            {
                return NotFound();
            }
            return Ok(data);
        }

        [Authorize(Roles = "super_admin")]
        [HttpGet("GetAssignableRoles")]
        public async Task<IActionResult> GetAssignableRoles()
        {
            var username = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
            return Ok(await userService.GetAssignableRoles(username ?? string.Empty));
        }

        [Authorize(Roles = "super_admin")]
        [HttpPut("update-managed-user")]
        public async Task<IActionResult> UpdateManagedUser([FromBody] UpdateManagedUserRequest request)
        {
            var username = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
            var result = await userService.UpdateManagedUser(username ?? string.Empty, request);
            return result.Result == "pass" ? Ok(result) : BadRequest(result);
        }

        [Authorize(Roles = "super_admin")]
        [HttpPost("create-managed-user")]
        public async Task<IActionResult> CreateManagedUser([FromBody] CreateManagedUserRequest request)
        {
            var requester = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
            if (string.IsNullOrWhiteSpace(requester)) return Unauthorized();
            var origin = Request.Headers.Origin.ToString();
            var applicationUrl = origin.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? $"{origin.TrimEnd('/')}/login"
                : "https://login.codexclear.com/login";
            var result = await userService.CreateManagedUser(requester, request, LoginLogHelper.GetClientIpAddress(HttpContext), applicationUrl);
            return result.Result == "pass" ? Ok(result) : BadRequest(result);
        }
         
        [HttpGet("Getbycode")]
        public async Task<IActionResult> Getbycode(string code)
        {
            var data = await this.userService.Getbycode(code);
            if (data == null)
            {
                return NotFound();
            }
            return Ok(data);
        }

        /// <summary>
        /// Enhanced endpoint: Get user by username or email with company details
        /// Returns detailed user information including company address, GST, banking info, and audit fields
        /// </summary>
        [HttpGet("GetbycodeDetailed")]
        public async Task<IActionResult> GetbycodeDetailed(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                return BadRequest(new { Result = "fail", ErrorMessage = "User code (username or email) is required" });
            }

            var data = await this.userService.GetbycodeDetailed(code);
            if (data == null)
            {
                return NotFound(new { Result = "fail", ErrorMessage = $"User '{code}' not found" });
            }
            return Ok(data);
        }


        [Authorize(Roles = "admin,super_admin")]
        [HttpPost("updatestatus")]
        public async Task<IActionResult> updatestatus(Updatestatus _data)
        {
            var data = await this.userService.UpdateStatus(_data.username, _data.status);
            return Ok(data);
        }

        // ==================== COMPANY MAPPING ENDPOINTS ====================

        /// <summary>
        /// Endpoint: POST /api/user/mapcompcode
        /// Allow authenticated users to map/set their company code in the user table.
        /// This enables users to associate themselves with a company and subsequently create
        /// products, customers, invoices, and quick invoices within that company context.
        /// Authorization: Authenticated users only (any role)
        /// </summary>
        [Authorize]
        [HttpPost("mapcompcode")]
        public async Task<IActionResult> MapCompCode([FromBody] MapCompanyCodeRequest req)
        {
            try
            {
                // Extract current user from JWT token
                var currentUsername = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
                var currentRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
                if (string.IsNullOrEmpty(currentUsername))
                {
                    return Unauthorized(new { Result = "fail", ErrorMessage = "User not authenticated" });
                }

                // Validate input - check both CompanyCode and CompanyId (alias)
                var companyCode = req?.CompanyCode ?? req?.CompanyId;
                if (string.IsNullOrWhiteSpace(companyCode))
                {
                    return BadRequest(new { Result = "fail", ErrorMessage = "Company code (companyId) is required" });
                }
                
                // Determine target username: if provided and caller is super_admin, use it; otherwise map current user
                string targetUsername = currentUsername;
                if (!string.IsNullOrWhiteSpace(req?.Username) && !string.Equals(req.Username, currentUsername, StringComparison.OrdinalIgnoreCase))
                {
                    if (string.Equals(currentRole, "super_admin", StringComparison.OrdinalIgnoreCase))
                    {
                        targetUsername = req.Username;
                    }
                    else
                    {
                        return Forbid();
                    }
                }

                // Call service to map company code
                var result = await this.userService.MapCompanyCode(currentUsername, targetUsername, companyCode);
                if (result != null && result.Result == "pass")
                {
                    return Ok(result);
                }
                else
                {
                    return StatusCode(400, result);
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Result = "fail", ErrorMessage = $"Internal error: {ex.Message}" });
            }
        }

        // ==================== NEW PASSWORD MANAGEMENT ENDPOINTS ====================

        /// <summary>
        /// Create password for authenticated user (after OTP login)
        /// User must be authenticated via JWT token
        /// Endpoint: POST /api/user/createpassword
        /// </summary>
        [Authorize]
        [HttpPost("createpassword")]
        public async Task<IActionResult> CreatePassword([FromBody] CreatePasswordRequest req)
        {
            try
            {
                // Extract username from JWT token claims
                var username = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
                if (string.IsNullOrEmpty(username))
                {
                    // Log unauthorized access
                    System.Diagnostics.Debug.WriteLine($"[CreatePassword] Unauthorized access attempt.");
                    return Unauthorized(new { Result = "fail", ErrorMessage = "User not authenticated" });
                }

                if (string.IsNullOrWhiteSpace(req?.NewPassword))
                {
                    System.Diagnostics.Debug.WriteLine($"[CreatePassword] Password is required.");
                    return BadRequest(new { Result = "fail", ErrorMessage = "Password is required" });
                }

                if (string.IsNullOrWhiteSpace(req?.ConfirmPassword))
                {
                    System.Diagnostics.Debug.WriteLine($"[CreatePassword] Confirm password is required.");
                    return BadRequest(new { Result = "fail", ErrorMessage = "Confirm password is required" });
                }

                if (req.NewPassword != req.ConfirmPassword)
                {
                    System.Diagnostics.Debug.WriteLine($"[CreatePassword] Passwords do not match.");
                    return BadRequest(new { Result = "fail", ErrorMessage = "Passwords do not match" });
                }

                var result = await this.userService.CreatePassword(username, req.NewPassword);
                if (result.Result == "pass")
                {
                    System.Diagnostics.Debug.WriteLine($"[CreatePassword] Password created successfully for user: {username}");
                    // 201 Created is more RESTful for resource creation, but 200 OK is also acceptable
                    return StatusCode(201, new { Result = "pass", Message = "Password created successfully" });
                }
                else if (result.ErrorMessage != null && result.ErrorMessage.Contains("already set"))
                {
                    System.Diagnostics.Debug.WriteLine($"[CreatePassword] Password already set for user: {username}");
                    return Conflict(new { Result = "fail", ErrorMessage = result.ErrorMessage });
                }
                else if (result.ErrorMessage != null && result.ErrorMessage.Contains("User not found"))
                {
                    System.Diagnostics.Debug.WriteLine($"[CreatePassword] User not found: {username}");
                    return NotFound(new { Result = "fail", ErrorMessage = result.ErrorMessage });
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine($"[CreatePassword] Failed: {result.ErrorMessage}");
                    return BadRequest(new { Result = "fail", ErrorMessage = result.ErrorMessage ?? "Failed to create password" });
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[CreatePassword] Exception: {ex.Message}");
                return StatusCode(500, new { Result = "fail", ErrorMessage = "Internal server error: " + ex.Message });
            }
        }

        /// <summary>
        /// Request OTP for forgot password (user provides email)
        /// Public endpoint - no authentication required
        /// Endpoint: POST /api/user/requestforgotpasswordotp
        /// </summary>
        [HttpPost("requestforgotpasswordotp")]
        public async Task<IActionResult> RequestForgotPasswordOtp([FromBody] ForgotPasswordRequest req)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(req?.Email))
                {
                    return BadRequest(new { Result = "fail", ErrorMessage = "Email is required" });
                }

                var result = await this.userService.RequestForgotPasswordOtp(req.Email);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return BadRequest(new { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        /// <summary>
        /// Reset password using OTP sent to email
        /// Public endpoint - OTP verification provides access
        /// Endpoint: POST /api/user/resetpasswordwithotp
        /// Accepts either email or username to identify the user
        /// </summary>
        [HttpPost("resetpasswordwithotp")]
        public async Task<IActionResult> ResetPasswordWithOtp([FromBody] ResetPasswordWithOtpRequest req)
        {
            try
            {
                // Extract email or username - client must send at least one
                string identifier = string.IsNullOrWhiteSpace(req.Email) ? req.Username : req.Email;
                
                if (req == null || string.IsNullOrWhiteSpace(identifier) || 
                    string.IsNullOrWhiteSpace(req.Otp) || string.IsNullOrWhiteSpace(req.NewPassword))
                {
                    return BadRequest(new { Result = "fail", ErrorMessage = "Email or username, OTP, and password are required" });
                }

                // Validate password confirmation
                if (!string.IsNullOrWhiteSpace(req.ConfirmPassword) && req.NewPassword != req.ConfirmPassword)
                {
                    return BadRequest(new { Result = "fail", ErrorMessage = "Passwords do not match" });
                }

                var result = await this.userService.ResetPasswordWithOtp(identifier, req.Otp, req.NewPassword);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return BadRequest(new { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        /// <summary>
        /// Reset password using old password (authenticated user)
        /// User must be authenticated and provide old password
        /// Request body should contain email (not username) and passwords
        /// Endpoint: POST /api/user/resetpasswordwitholdpassword
        /// Accepts either email or username to identify the user
        /// </summary>
        [Authorize]
        [HttpPost("resetpasswordwitholdpassword")]
        public async Task<IActionResult> ResetPasswordWithOldPassword([FromBody] Resetpassword req)
        {
            try
            {
                // Extract email or username - client must send at least one
                string identifier = string.IsNullOrWhiteSpace(req.email) ? req.username : req.email;
                
                if (req == null || string.IsNullOrWhiteSpace(identifier) || string.IsNullOrWhiteSpace(req.oldpassword) || string.IsNullOrWhiteSpace(req.newpassword))
                {
                    return BadRequest(new { Result = "fail", ErrorMessage = "Email or username, old password, and new password are required" });
                }

                var result = await this.userService.ResetPasswordWithOldPassword(identifier, req.oldpassword, req.newpassword);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return BadRequest(new { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        /// <summary>
        /// Login with email and password
        /// Public endpoint - used after user has set a password
        /// Endpoint: POST /api/user/loginwithpassword
        /// Returns: TokenResponse with JWT token on success
        /// </summary>
        [HttpPost("loginwithpassword")]
        public async Task<IActionResult> LoginWithPassword([FromBody] LoginWithPasswordRequest req)
        {
            try
            {
                if (req == null || string.IsNullOrWhiteSpace(req.Identifier) || string.IsNullOrWhiteSpace(req.Password))
                {
                    return BadRequest(new { Result = "fail", ErrorMessage = "Identifier and password are required" });
                }

                var token = await this.userService.LoginWithPassword(req.Identifier, req.Password);
                if (token == null)
                {
                    return Unauthorized(new { Result = "fail", ErrorMessage = "Invalid identifier or password" });
                }

                var user = await this.userService.GetUserByEmail(token.Email);
                if (user != null)
                {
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
                }

                return Ok(new
                {
                    Result = "pass",
                    Token = token.Token,
                    RefreshToken = token.RefreshToken,
                    UserRole = token.UserRole,
                    Username = token.Username,
                    CompanyId = token.CompanyId,
                    RequiresPasswordChange = token.RequiresPasswordChange
                });
            }
            catch (InvalidOperationException ex) when (ex.Message == "PASSWORD_NOT_CREATED")
            {
                return Unauthorized(new { Result = "fail", ErrorMessage = "Password not created. Please create a password after successful login with email OTP login then try to login with password." });
            }
            catch (Exception ex)
            {
                return BadRequest(new { Result = "fail", ErrorMessage = ex.Message });
            }
        }
        // ==================== SUPER ADMIN ROLE MANAGEMENT ENDPOINTS ====================

        /// <summary>
        /// Resend registration OTP to email (for pending registrations)
        /// Public endpoint - no authentication required
        /// Endpoint: POST /api/user/resendregistrationotp
        /// </summary>
        [HttpPost("resendregistrationotp")]
        public async Task<IActionResult> ResendRegistrationOtp([FromBody] ForgotPasswordRequest req)
        {
            if (string.IsNullOrWhiteSpace(req?.Email))
                return BadRequest(new { Result = "fail", ErrorMessage = "Email is required" });

            var result = await this.userService.ResendRegistrationOtp(req.Email);
            return Ok(result);
        }

    }
}

