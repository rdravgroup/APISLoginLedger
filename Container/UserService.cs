using AutoMapper;
using Azure;
using BCrypt.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using store_app_apis.Helper;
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
    public class UserService : IUserService
    {
        private readonly Repos.StoreAppContext context;
        private readonly IMapper mapper;
        private readonly IEmailService emailService;
        private readonly IEmailTemplateService emailTemplateService;
        private readonly IRefreshHandler refreshHandler;
        private readonly ILogger<UserService>? logger;
        private readonly string _jwtKey;

        public UserService(Repos.StoreAppContext learndata, IMapper mapper, IEmailService emailService, IEmailTemplateService emailTemplateService, IRefreshHandler refreshHandler, ILogger<UserService>? logger = null, Microsoft.Extensions.Options.IOptions<store_app_apis.Modal.JwtSettings>? jwtOptions = null)
        {
            this.context = learndata;
            this.mapper = mapper;
            this.emailService = emailService;
            this.emailTemplateService = emailTemplateService;
            this.refreshHandler = refreshHandler;
            this.logger = logger;
            // Read JWT key from configured options (falls back to empty string if not provided)
            _jwtKey = jwtOptions?.Value?.securitykey ?? string.Empty;
        }

        /// <summary>
        /// Update user profile information (Name, Phone, Address)
        /// ⚠️ Email CANNOT be changed - it's used as the login identifier
        /// Only Name, Phone, and Address can be updated
        /// Authorization: User can update their own profile, higher roles can update lower-level users
        /// </summary>
        public async Task<APIResponse> UpdateProfile(string requestedByUsername, string targetUsername, string? name, string? phone, string? address, string? newUsername = null)
        {
            APIResponse response = new APIResponse();
            logger?.LogInformation($"[UPDATE-PROFILE] Request: {requestedByUsername} updating profile of {targetUsername}");
            
            try
            {
                // Validate input
                if (string.IsNullOrWhiteSpace(targetUsername))
                {
                    logger?.LogWarning($"[UPDATE-PROFILE] Invalid target username provided");
                    response.Result = "fail";
                    response.ErrorMessage = "Target username is required";
                    return response;
                }

                // Check if requester is trying to update without authorization
                if (string.IsNullOrWhiteSpace(requestedByUsername))
                {
                    logger?.LogWarning($"[UPDATE-PROFILE] No requester specified");
                    response.Result = "fail";
                    response.ErrorMessage = "Not authorized to update profile";
                    return response;
                }

                // Get requester info (match by username OR email - token may contain email)
                var requester = await this.context.TblUsers
                    .FirstOrDefaultAsync(x => (x.Username == requestedByUsername || x.Email == requestedByUsername) && x.Isactive == true);
                
                if (requester == null)
                {
                    logger?.LogWarning($"[UPDATE-PROFILE] Requester not found: {requestedByUsername}");
                    response.Result = "fail";
                    response.ErrorMessage = "Requester not authenticated";
                    return response;
                }

                // Get requester's role level
                var requesterRole = await this.context.TblRoles
                    .FirstOrDefaultAsync(x => x.Code == requester.Role);
                
                int requesterLevel = requesterRole?.RoleLevel ?? 10;

                // Find target user (support lookup by username or email)
                var user = await this.context.TblUsers
                    .FirstOrDefaultAsync(x => (x.Username == targetUsername || x.Email == targetUsername) && x.Isactive == true);
                
                if (user == null)
                {
                    logger?.LogWarning($"[UPDATE-PROFILE] Target user not found: {targetUsername}");
                    response.Result = "fail";
                    response.ErrorMessage = "Target user not found or inactive";
                    return response;
                }

                // Get target user's role level
                var targetRole = await this.context.TblRoles
                    .FirstOrDefaultAsync(x => x.Code == user.Role);
                
                int targetLevel = targetRole?.RoleLevel ?? 10;

                // Authorization Check: Can requester update target user?
                bool canUpdate = false;

                if (requestedByUsername == targetUsername)
                {
                    // Users can always update their own profile
                    canUpdate = true;
                    logger?.LogInformation($"[UPDATE-PROFILE] User updating own profile");
                }
                else if (requesterLevel <= targetLevel)
                {
                    // Higher-level role (lower number) can update lower-level role (higher number)
                    canUpdate = true;
                    logger?.LogInformation($"[UPDATE-PROFILE] Requester level {requesterLevel} can update target level {targetLevel}");
                }
                else if (requesterLevel == 1) // SUPER_ADMIN
                {
                    // Super admin can update anyone
                    canUpdate = true;
                    logger?.LogInformation($"[UPDATE-PROFILE] SUPER_ADMIN can update anyone");
                }

                if (!canUpdate)
                {
                    logger?.LogWarning($"[UPDATE-PROFILE] Unauthorized: {requestedByUsername} (level {requesterLevel}) cannot update {targetUsername} (level {targetLevel})");
                    response.Result = "fail";
                    response.ErrorMessage = "You do not have permission to update this user's profile";
                    return response;
                }

                // Track what was updated
                var updateLog = new List<string>();

                // Handle username change if requested
                if (!string.IsNullOrWhiteSpace(newUsername) && newUsername != user.Username)
                {
                    // Only allow username change if requester is authorized (canUpdate) - do a quick check
                    // We'll re-evaluate permission below, but if requester is not allowed to update target, reject early
                    if (!canUpdate)
                    {
                        logger?.LogWarning($"[UPDATE-PROFILE] Unauthorized username change attempt by {requestedByUsername} on {targetUsername}");
                        response.Result = "fail";
                        response.ErrorMessage = "You do not have permission to change this user's username";
                        return response;
                    }

                    // Validate new username uniqueness (case-insensitive)
                    var existing = await this.context.TblUsers
                        .FirstOrDefaultAsync(u => u.Username != null && u.Username.ToLower() == newUsername.ToLower());
                    if (existing != null)
                    {
                        logger?.LogWarning($"[UPDATE-PROFILE] New username already in use: {newUsername}");
                        response.Result = "fail";
                        response.ErrorMessage = "Requested username is already taken";
                        return response;
                    }

                    // Persist username change
                    logger?.LogInformation($"[UPDATE-PROFILE] Updating username from '{user.Username}' to '{newUsername}'");
                    user.Username = newUsername;
                    updateLog.Add("Username");
                }

                // Update Name if provided
                if (!string.IsNullOrWhiteSpace(name) && name != user.Name)
                {
                    logger?.LogInformation($"[UPDATE-PROFILE] Updating name from '{user.Name}' to '{name}'");
                    user.Name = name;
                    updateLog.Add("Name");
                }

                // Update Phone if provided
                if (!string.IsNullOrWhiteSpace(phone) && phone != user.Phone)
                {
                    logger?.LogInformation($"[UPDATE-PROFILE] Updating phone from '{user.Phone}' to '{phone}'");
                    user.Phone = phone;
                    updateLog.Add("Phone");
                }

                // Update Address if provided
                if (!string.IsNullOrWhiteSpace(address) && address != user.Address)
                {
                    logger?.LogInformation($"[UPDATE-PROFILE] Updating address from '{user.Address}' to '{address}'");
                    user.Address = address;
                    updateLog.Add("Address");
                }

                // Check if any updates were made
                if (updateLog.Count == 0)
                {
                    logger?.LogInformation($"[UPDATE-PROFILE] No changes detected for user: {targetUsername}");
                    response.Result = "pass";
                    response.ErrorMessage = "No profile changes were made";
                    return response;
                }

                // Save changes
                user.UpdatedAt = DateTime.UtcNow;
                await this.context.SaveChangesAsync();

                var updatedFields = string.Join(", ", updateLog);
                logger?.LogInformation($"[UPDATE-PROFILE] Success: {targetUsername} profile updated ({updatedFields}) by {requestedByUsername}");
                response.Result = "pass";
                response.ErrorMessage = $"Profile updated successfully. Updated fields: {updatedFields}";
                return response;
            }
            catch (Exception ex)
            {
                logger?.LogError($"[UPDATE-PROFILE] Exception: {ex.Message}\nStackTrace: {ex.StackTrace}");
                response.Result = "fail";
                response.ErrorMessage = $"Error updating profile: {ex.Message}";
                return response;
            }
        }

        /// <summary>
        /// Get all users based on the logged-in user's role and hierarchy level
        /// Super Admin: Returns all users
        /// Admin: Returns all users they can manage (same and lower levels)
        /// Manager/Supervisor/Team Lead: Returns self and subordinates
        /// Staff/Operator: Returns self only
        /// Viewer/Guest: Returns self only
        /// </summary>
        public async Task<List<UserModel>> Getall(string? currentUsername = null)
        {
            try
            {
                logger?.LogInformation($"[GETALL] Request from user: {currentUsername ?? "ANONYMOUS"}");

                // If no current user specified, return empty (protection against anonymous access)
                if (string.IsNullOrWhiteSpace(currentUsername))
                {
                    logger?.LogWarning($"[GETALL] No current user specified - returning empty list");
                    return new List<UserModel>();
                }

                // Get current user (match by username OR email - tokens often contain email as Name)
                var currentUser = await this.context.TblUsers
                    .FirstOrDefaultAsync(x => (x.Username == currentUsername || x.Email == currentUsername) && x.Isactive == true);

                if (currentUser == null)
                {
                    logger?.LogWarning($"[GETALL] Current user not found: {currentUsername}");
                    return new List<UserModel>();
                }

                // Get current user's role with level
                var currentUserRole = await this.context.TblRoles
                    .FirstOrDefaultAsync(x => x.Code == currentUser.Role);

                if (currentUserRole == null)
                {
                    logger?.LogWarning($"[GETALL] User role definition not found: {currentUser.Role}");
                    return new List<UserModel>();
                }

                int currentUserLevel = currentUserRole.RoleLevel ?? 10;
                logger?.LogInformation($"[GETALL] User {currentUsername} has role {currentUser.Role} at level {currentUserLevel}");

                List<TblUser> _data;

                // Role-based filtering logic
                switch (currentUserLevel)
                {
                    case 1: // SUPER_ADMIN - can see all users
                        logger?.LogInformation($"[GETALL] SUPER_ADMIN: Returning all users");
                        _data = await this.context.TblUsers
                            //.Where(x => x.Isactive == true)
                            .ToListAsync();
                        break;

                    case 2: // ADMIN - can see all users (same and lower levels)
                        logger?.LogInformation($"[GETALL] ADMIN: Returning all visible users");
                        _data = await this.context.TblUsers
                            .Where(x => x.Isactive == true)
                            .ToListAsync();
                        break;

                    case 3: // MANAGER - can see self and subordinates (level 3-10)
                        logger?.LogInformation($"[GETALL] MANAGER: Returning self and subordinates");
                        _data = await this.context.TblUsers
                            .Where(x => x.Isactive == true &&
                                (x.Username == currentUsername ||  // Self
                                x.Email == currentUser.Email ||    // Self
                                (x.Role != null && 
                                 this.context.TblRoles
                                    .Where(r => r.Code == x.Role && r.RoleLevel >= 3)
                                    .Any())))
                            .ToListAsync();
                        break;

                    case 4: // SUPERVISOR - can see self and subordinates (level 4-10)
                        logger?.LogInformation($"[GETALL] SUPERVISOR: Returning self and subordinates");
                        _data = await this.context.TblUsers
                            .Where(x => x.Isactive == true &&
                                (x.Username == currentUsername ||
                                x.Email == currentUser.Email ||
                                (x.Role != null && 
                                 this.context.TblRoles
                                    .Where(r => r.Code == x.Role && r.RoleLevel >= 4)
                                    .Any())))
                            .ToListAsync();
                        break;

                    case 5: // TEAM_LEAD - can see self and subordinates (level 5-10)
                        logger?.LogInformation($"[GETALL] TEAM_LEAD: Returning self and subordinates");
                        _data = await this.context.TblUsers
                            .Where(x => x.Isactive == true &&
                                (x.Username == currentUsername ||
                                x.Email == currentUser.Email ||
                                (x.Role != null && 
                                 this.context.TblRoles
                                    .Where(r => r.Code == x.Role && r.RoleLevel >= 5)
                                    .Any())))
                            .ToListAsync();
                        break;

                    case 6: // STAFF - can see self and operators (level 7-10)
                        logger?.LogInformation($"[GETALL] STAFF: Returning self and related operators");
                        _data = await this.context.TblUsers
                            .Where(x => x.Isactive == true &&
                                (x.Username == currentUsername ||
                                x.Email == currentUser.Email ||
                                (x.Role != null && 
                                 this.context.TblRoles
                                    .Where(r => r.Code == x.Role && r.RoleLevel >= 7 && r.RoleLevel <= 10)
                                    .Any())))
                            .ToListAsync();
                        break;

                    default: // OPERATOR, VIEWER, GUEST, RESTRICTED - can see self only (level 7+)
                        logger?.LogInformation($"[GETALL] Level {currentUserLevel}: Returning self only");
                        _data = await this.context.TblUsers
                            .Where(x => (x.Username == currentUsername || x.Email == currentUsername) && x.Isactive == true)
                            .ToListAsync();
                        break;
                }

                var result = this.mapper.Map<List<TblUser>, List<UserModel>>(_data);
                logger?.LogInformation($"[GETALL] Returning {result.Count} users to {currentUsername}");
                return result;
            }
            catch (Exception ex)
            {
                logger?.LogError($"[GETALL] Exception: {ex.Message}\nStackTrace: {ex.StackTrace}");
                return new List<UserModel>();
            }
        }

        public async Task<UserModel> Getbycode(string code)
        {
            UserModel _response = new UserModel();
            // Find by username or email - support both identifiers
            var _data = await this.context.TblUsers.FirstOrDefaultAsync(u => u.Username == code || u.Email == code);
            if (_data != null)
            {
                _response = this.mapper.Map<TblUser, UserModel>(_data);
            }
            return _response;
        }

        /// <summary>
        /// Get all users with enhanced details including company information
        /// </summary>
        public async Task<List<UserDetailedDTO>> GetallDetailed(string? currentUsername = null)
        {
            try
            {
                logger?.LogInformation($"[GETALL_DETAILED] Request from user: {currentUsername ?? "ANONYMOUS"}");

                // If no current user specified, return empty (protection against anonymous access)
                if (string.IsNullOrWhiteSpace(currentUsername))
                {
                    logger?.LogWarning($"[GETALL_DETAILED] No current user specified - returning empty list");
                    return new List<UserDetailedDTO>();
                }

                // Get current user (match by username OR email - tokens often contain email as Name)
                var currentUser = await this.context.TblUsers
                    .FirstOrDefaultAsync(x => (x.Username == currentUsername || x.Email == currentUsername) && x.Isactive == true);

                if (currentUser == null)
                {
                    logger?.LogWarning($"[GETALL_DETAILED] Current user not found: {currentUsername}");
                    return new List<UserDetailedDTO>();
                }

                // Get current user's role with level
                var currentUserRole = await this.context.TblRoles
                    .FirstOrDefaultAsync(x => x.Code == currentUser.Role);

                if (currentUserRole == null)
                {
                    logger?.LogWarning($"[GETALL_DETAILED] User role definition not found: {currentUser.Role}");
                    return new List<UserDetailedDTO>();
                }

                int currentUserLevel = currentUserRole.RoleLevel ?? 10;
                logger?.LogInformation($"[GETALL_DETAILED] User {currentUsername} has role {currentUser.Role} at level {currentUserLevel}");

                List<TblUser> _data;

                // Role-based filtering logic (same as Getall)
                switch (currentUserLevel)
                {
                    case 1: // SUPER_ADMIN - can see all users
                        logger?.LogInformation($"[GETALL_DETAILED] SUPER_ADMIN: Returning all users");
                        _data = await this.context.TblUsers.ToListAsync();
                        break;

                    case 2: // ADMIN
                        logger?.LogInformation($"[GETALL_DETAILED] ADMIN: Returning all visible users");
                        _data = await this.context.TblUsers
                            .Where(x => x.Isactive == true)
                            .ToListAsync();
                        break;

                    default:
                        logger?.LogInformation($"[GETALL_DETAILED] Level {currentUserLevel}: Returning self only");
                        _data = await this.context.TblUsers
                            .Where(x => (x.Username == currentUsername || x.Email == currentUsername) && x.Isactive == true)
                            .ToListAsync();
                        break;
                }

                // Map users with company details
                var result = new List<UserDetailedDTO>();
                foreach (var user in _data)
                {
                    var userDto = MapUserToDetailedDTO(user);
                    
                    // If user has company mapping, get company details
                    if (!string.IsNullOrWhiteSpace(user.CompanyId))
                    {
                        var company = await this.context.TblCompaniesImproved
                            .FirstOrDefaultAsync(c => c.CompanyId == user.CompanyId);
                        
                        if (company != null)
                        {
                            userDto.Company = new CompanyBasicInfo
                            {
                                CompanyId = company.CompanyId,
                                Name = company.Name,
                                AddressDetails = company.AddressDetails,
                                GstNumber = company.GstNumber,
                                CountryCode = company.CountryCode,
                                CountryName = company.CountryName,
                                StateCode = company.StateCode,
                                StateName = company.StateName,
                                BankName = company.BankName,
                                AccountNumber = company.AccountNumber,
                                IFSC = company.Ifsc,
                                AccountAddress = company.AccountAddress,
                                MobileNo = company.MobileNo,
                                AlternateMobile = company.AlternateMobile,
                                EmailId = company.EmailId,
                                Status = company.Status,
                                CreateDate = company.CreatedDate,
                                UpdateDate = company.UpdatedDate
                            };
                        }
                    }
                    
                    result.Add(userDto);
                }

                logger?.LogInformation($"[GETALL_DETAILED] Returning {result.Count} users to {currentUsername}");
                return result;
            }
            catch (Exception ex)
            {
                logger?.LogError($"[GETALL_DETAILED] Exception: {ex.Message}\nStackTrace: {ex.StackTrace}");
                return new List<UserDetailedDTO>();
            }
        }

        /// <summary>
        /// Get single user by username/email with enhanced details including company information
        /// </summary>
        public async Task<UserDetailedDTO?> GetbycodeDetailed(string code)
        {
            try
            {
                logger?.LogInformation($"[GETBYCODE_DETAILED] Request for user: {code}");

                // Find by username or email
                var user = await this.context.TblUsers
                    .FirstOrDefaultAsync(u => u.Username == code || u.Email == code);
                
                if (user == null)
                {
                    logger?.LogWarning($"[GETBYCODE_DETAILED] User not found: {code}");
                    return null;
                }

                var userDto = MapUserToDetailedDTO(user);

                // If user has company mapping, get company details
                if (!string.IsNullOrWhiteSpace(user.CompanyId))
                {
                    var company = await this.context.TblCompaniesImproved
                        .FirstOrDefaultAsync(c => c.CompanyId == user.CompanyId);
                    
                    if (company != null)
                    {
                        userDto.Company = new CompanyBasicInfo
                        {
                            CompanyId = company.CompanyId,
                            Name = company.Name,
                            AddressDetails = company.AddressDetails,
                            GstNumber = company.GstNumber,
                            CountryCode = company.CountryCode,
                            CountryName = company.CountryName,
                            StateCode = company.StateCode,
                            StateName = company.StateName,
                            BankName = company.BankName,
                            AccountNumber = company.AccountNumber,
                            IFSC = company.Ifsc,
                            AccountAddress = company.AccountAddress,
                            MobileNo = company.MobileNo,
                            AlternateMobile = company.AlternateMobile,
                            EmailId = company.EmailId,
                            Status = company.Status,
                            CreateDate = company.CreatedDate,
                            UpdateDate = company.UpdatedDate
                        };
                    }
                }

                logger?.LogInformation($"[GETBYCODE_DETAILED] User found: {user.Username}");
                return userDto;
            }
            catch (Exception ex)
            {
                logger?.LogError($"[GETBYCODE_DETAILED] Exception: {ex.Message}\nStackTrace: {ex.StackTrace}");
                return null;
            }
        }

        /// <summary>
        /// Helper method to map TblUser to UserDetailedDTO
        /// </summary>
        private UserDetailedDTO MapUserToDetailedDTO(TblUser user)
        {
            return new UserDetailedDTO
            {
                Username = user.Username,
                Name = user.Name,
                Email = user.Email,
                Phone = user.Phone,
                Role = user.Role,
                Isactive = user.Isactive,
                Islocked = user.Islocked,
                  MustChangePassword = user.MustChangePassword,
                FailAttempt = user.Failattempt,
                Address = user.Address,
                CreateDate = user.CreatedAt,
                UpdateDate = user.UpdatedAt,
                LastLoginDate = null, // Not available in TblUser model
                PasswordChangedDate = null, // Not available in TblUser model
                CreatedAt = user.CreatedAt,
                UpdatedAt = user.UpdatedAt,
                CreateIp = null, // Not available in TblUser model
                UpdateIp = null, // Not available in TblUser model
                LastIpAddress = null, // Not available in TblUser model
                AuthProvider = user.AuthProvider,
                GoogleId = user.GoogleId,
                CompanyId = user.CompanyId
            };
        }

        public async Task<APIResponse> ConfirmRegister(string email, string otptext)
        {
            APIResponse response = new APIResponse();
            logger?.LogInformation($"[CONFIRM] Starting confirmation for email: {email}");
            
            // Find temp user by email
            var _tempdata = await this.context.TblTempusers.FirstOrDefaultAsync(x => x.Email == email);
            if (_tempdata == null)
            {
                logger?.LogWarning($"[CONFIRM] Temp user not found for email: {email}");
                response.Result = "fail";
                response.ErrorMessage = "Email not found in registration. Please register first.";
                return response;
            }

            logger?.LogInformation($"[CONFIRM] Temp user found: {_tempdata.Code}");
            
            // Validate OTP
            bool otpresponse = await ValidateOTP(_tempdata.Code, otptext);
            if (!otpresponse)
            {
                logger?.LogWarning($"[CONFIRM] OTP validation failed for {_tempdata.Code}");
                response.Result = "fail";
                response.ErrorMessage = "Invalid or expired OTP";
                return response;
            }

            logger?.LogInformation($"[CONFIRM] OTP validated successfully");

            // Determine role: First user gets super_admin, others get guest
            int totalUsers = await this.context.TblUsers.CountAsync();
            string assignedRole = totalUsers == 0 ? "super_admin" : "guest";  // ✅ Changed from 'user' to 'guest'
            
            logger?.LogInformation($"[CONFIRM] Total users in system: {totalUsers}, assigning role: {assignedRole}");

            // Create permanent user account
            var _user = new TblUser
            {
                Name = _tempdata.Name,
                Username = _tempdata.Code,
                Email = _tempdata.Email ?? string.Empty,
                Phone = _tempdata.Phone,
                CompanyId = "COMP00000",
                Password = "EMAIL_AUTH_ONLY",  // Placeholder for email-only authentication
                Failattempt = 0,
                Isactive = true,
                Islocked = false,
                Role = assignedRole,
                AuthProvider = "EmailPassword",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            await this.context.TblUsers.AddAsync(_user);
            await this.context.SaveChangesAsync();
            
            logger?.LogInformation($"[CONFIRM] Permanent user account created: {_user.Username}, role: {assignedRole}");
            
            // Delete temp user after successful registration
            this.context.TblTempusers.Remove(_tempdata);
            await this.context.SaveChangesAsync();
            
            response.Result = "pass";
            response.ErrorMessage = assignedRole == "super_admin" 
                ? "Registration confirmed successfully! You are the first user and have been assigned SUPER_ADMIN role. You can now login and manage other users."
                : "Registration confirmed successfully! You have been assigned the GUEST role. You can now login.";  // ✅ Updated message

            return response;
        }

        public async Task<APIResponse> UserInitialRegistration(Modal.UserInitialRegister userRegister)
        {
            APIResponse response = new APIResponse();
            logger?.LogInformation($"[REGISTRATION] Starting initial registration for email: {userRegister?.Email}");
            try
            {
                // Validate email
                if (string.IsNullOrWhiteSpace(userRegister?.Email))
                {
                    logger?.LogWarning($"[REGISTRATION] Email is empty or null");
                    response.Result = "fail";
                    response.ErrorMessage = "Email is required";
                    return response;
                }

                logger?.LogInformation($"[REGISTRATION] Checking if email exists in TblUsers");
                // Check if email already exists in confirmed users
                var existingUser = await this.context.TblUsers.FirstOrDefaultAsync(u => u.Email == userRegister.Email);
                if (existingUser != null)
                {
                    logger?.LogWarning($"[REGISTRATION] Email already registered: {userRegister.Email}");
                    response.Result = "fail";
                    response.ErrorMessage = "This email is already registered. Please login with your email.";
                    return response;
                }

                logger?.LogInformation($"[REGISTRATION] Checking if email exists in TblTempusers");
                // Check if email already exists in pending registrations
                var existingTempUser = await this.context.TblTempusers.FirstOrDefaultAsync(t => t.Email == userRegister.Email);
                if (existingTempUser != null)
                {
                    logger?.LogWarning($"[REGISTRATION] Stale temp user found, deleting: {existingTempUser.Code}");
                    // Delete stale temp user and related OTPs to allow fresh registration
                    var otpsToDelete = await this.context.TblOtpManagers
                        .Where(o => o.Username == existingTempUser.Code)
                        .ToListAsync();
                    
                    if (otpsToDelete.Count > 0)
                    {
                        logger?.LogInformation($"[REGISTRATION] Deleting {otpsToDelete.Count} old OTPs");
                        this.context.TblOtpManagers.RemoveRange(otpsToDelete);
                    }
                    
                    this.context.TblTempusers.Remove(existingTempUser);
                    await this.context.SaveChangesAsync();
                    logger?.LogInformation($"[REGISTRATION] Stale data cleanup completed");
                }

                // Generate unique code for temp user
                string tempUserCode = "u" + Guid.NewGuid().ToString("N").Substring(0, 8);
                string displayName = userRegister.Email.Split('@')[0];

                logger?.LogInformation($"[REGISTRATION] Creating temp user with code: {tempUserCode}, email: {userRegister.Email}");
                
                // Create temp user record
                var tempUser = new TblTempuser
                {
                    Code = tempUserCode,
                    Name = displayName,
                    Email = userRegister.Email,
                    Phone = null,
                    Password = null
                };

                this.context.TblTempusers.Add(tempUser);
                int tempUserResult = await this.context.SaveChangesAsync();
                
                if (tempUserResult <= 0)
                {
                    logger?.LogError($"[REGISTRATION] Failed to save temp user to database");
                    response.Result = "fail";
                    response.ErrorMessage = "Failed to create temp user record";
                    return response;
                }
                
                logger?.LogInformation($"[REGISTRATION] Temp user saved successfully, now generating OTP");

                // Generate OTP
                var otpManager = await GenerateOtp(tempUserCode, "register");
                
                if (otpManager == null)
                {
                    logger?.LogError($"[REGISTRATION] Failed to generate OTP");
                    response.Result = "fail";
                    response.ErrorMessage = "Failed to generate OTP";
                    return response;
                }
                
                logger?.LogInformation($"[REGISTRATION] OTP generated: {otpManager.Otptext} for user {tempUserCode}");

                // Send OTP email
                try
                {
                    logger?.LogInformation($"[REGISTRATION] Sending OTP email to {userRegister.Email}");
                    await SendOtpMail(userRegister.Email, otpManager.Otptext, displayName, "registration");
                    logger?.LogInformation($"[REGISTRATION] Email sent successfully");
                }
                catch (Exception emailEx)
                {
                    // OTP is created but email failed - still return success but warn user
                    logger?.LogWarning($"[REGISTRATION] Email send failed: {emailEx.Message}");
                    response.Result = "pass";
                    response.ErrorMessage = $"Registration OTP created but email send failed. OTP for testing: {otpManager.Otptext}";
                    return response;
                }

                response.Result = "pass";
                response.ErrorMessage = $"OTP sent to {userRegister.Email}. Please verify within 2 minutes.";
                logger?.LogInformation($"[REGISTRATION] Registration successful for {userRegister.Email}");
                return response;
            }
            catch (Exception ex)
            {
                logger?.LogError($"[REGISTRATION] Exception: {ex.Message}\n{ex.StackTrace}");
                response.Result = "fail";
                response.ErrorMessage = $"Registration failed: {ex.Message}";
                return response;
            }
        }

        public async Task<APIResponse> ResendRegistrationOtp(string email)
        {
            APIResponse response = new APIResponse();
            logger?.LogInformation($"[RESEND-REG] Request received for email: {email}");
            try
            {
                // Validate email
                if (string.IsNullOrWhiteSpace(email))
                {
                    logger?.LogWarning($"[RESEND-REG] Email is empty");
                    response.Result = "fail";
                    response.ErrorMessage = "Email is required";
                    return response;
                }

                // Find temp user by email
                var tempUser = await this.context.TblTempusers.FirstOrDefaultAsync(x => x.Email == email);
                if (tempUser == null)
                {
                    logger?.LogWarning($"[RESEND-REG] Temp user not found for email: {email}");
                    response.Result = "fail";
                    response.ErrorMessage = "Email not found in pending registrations. Please register first.";
                    return response;
                }

                logger?.LogInformation($"[RESEND-REG] Temp user found: {tempUser.Code}");

                // Check rate limit - 2 minutes between OTP resend requests
                var recentOtp = await this.context.TblOtpManagers
                    .Where(x => x.Username == tempUser.Code && x.Otptype == "register")
                    .OrderByDescending(x => x.Createddate)
                    .FirstOrDefaultAsync();

                if (recentOtp != null && recentOtp.Expiration > DateTime.UtcNow)
                {
                    var remainingSeconds = (int)(recentOtp.Expiration - DateTime.UtcNow).TotalSeconds;
                    logger?.LogWarning($"[RESEND-REG] Rate limit exceeded, remaining: {remainingSeconds} seconds");
                    response.Result = "fail";
                    response.ErrorMessage = $"Please wait {remainingSeconds} seconds before requesting a new OTP.";
                    return response;
                }

                // Delete old OTPs for this user before generating new one
                logger?.LogInformation($"[RESEND-REG] Deleting old OTPs");
                var oldOtps = await this.context.TblOtpManagers
                    .Where(x => x.Username == tempUser.Code && x.Otptype == "register")
                    .ToListAsync();
                
                if (oldOtps.Count > 0)
                {
                    logger?.LogInformation($"[RESEND-REG] Found {oldOtps.Count} old OTPs to delete");
                    this.context.TblOtpManagers.RemoveRange(oldOtps);
                    await this.context.SaveChangesAsync();
                }

                // Generate new OTP
                logger?.LogInformation($"[RESEND-REG] Generating new OTP");
                var otpManager = await GenerateOtp(tempUser.Code, "register");
                
                if (otpManager == null)
                {
                    logger?.LogError($"[RESEND-REG] Failed to generate OTP");
                    response.Result = "fail";
                    response.ErrorMessage = "Failed to generate OTP";
                    return response;
                }

                logger?.LogInformation($"[RESEND-REG] New OTP created: {otpManager.Otptext}");

                // Send OTP email
                try
                {
                    logger?.LogInformation($"[RESEND-REG] Sending OTP email to {email}");
                    await SendOtpMail(email, otpManager.Otptext, tempUser.Name, "registration");
                    logger?.LogInformation($"[RESEND-REG] Email sent successfully");
                }
                catch (Exception emailEx)
                {
                    // OTP is created but email failed - still return success
                    logger?.LogWarning($"[RESEND-REG] Email send failed: {emailEx.Message}");
                    response.Result = "pass";
                    response.ErrorMessage = $"OTP created but email send failed. OTP for testing: {otpManager.Otptext}";
                    return response;
                }

                response.Result = "pass";
                response.ErrorMessage = "OTP resent successfully. Please check your email.";
                logger?.LogInformation($"[RESEND-REG] Request completed successfully");
                return response;
            }
            catch (Exception ex)
            {
                logger?.LogError($"[RESEND-REG] Exception: {ex.Message}\nStackTrace: {ex.StackTrace}");
                response.Result = "fail";
                response.ErrorMessage = $"Failed to resend OTP: {ex.Message}";
                return response;
            }
        }

        public async Task<TblUser?> GetUserByEmail(string email)
        {
            return await this.context.TblUsers.FirstOrDefaultAsync(u => u.Email == email);
        }

        public async Task<TblTempuser?> GetTempUserByEmail(string email)
        {
            return await this.context.TblTempusers.FirstOrDefaultAsync(u => u.Email == email);
        }

        public async Task<APIResponse> RequestLoginOtp(string email, string ipAddress = "")
        {
            APIResponse response = new APIResponse();
            logger?.LogInformation($"[LOGIN-OTP] Request received for email: {email}, IP: {ipAddress}");
            
            try
            {
                // Validate email
                if (string.IsNullOrWhiteSpace(email))
                {
                    logger?.LogWarning($"[LOGIN-OTP] Email is empty");
                    response.Result = "fail";
                    response.ErrorMessage = "Email is required";
                    return response;
                }

                logger?.LogInformation($"[LOGIN-OTP] Looking up user by email");
                // Check if user exists in TblUsers (confirmed users only)
                var user = await GetUserByEmail(email);
                if (user == null)
                {
                    logger?.LogWarning($"[LOGIN-OTP] User not found in TblUsers, checking TblTempusers");
                    // Check if in pending registration
                    var tempUser = await GetTempUserByEmail(email);
                    if (tempUser != null)
                    {
                        logger?.LogWarning($"[LOGIN-OTP] User found in pending registration");
                        response.Result = "fail";
                        response.ErrorMessage = "Your registration is pending verification. Please complete registration first.";
                        return response;
                    }

                    logger?.LogWarning($"[LOGIN-OTP] Email not registered at all");
                    response.Result = "fail";
                    response.ErrorMessage = "Email not registered. Please register first.";
                    return response;
                }
                
                logger?.LogInformation($"[LOGIN-OTP] User found: {user.Username}");

                // ✅ IP-Based Rate Limiting Check
                if (!string.IsNullOrWhiteSpace(ipAddress))
                {
                    var (ipExceeded, ipCount, ipMessage) = await OtpRateLimitHelper.CheckIpBasedRateLimit(context, ipAddress, logger);
                    if (ipExceeded)
                    {
                        logger?.LogWarning($"[LOGIN-OTP] IP rate limit exceeded for {ipAddress}");
                        response.Result = "fail";
                        response.ErrorMessage = ipMessage;
                        return response;
                    }
                }

                // Check rate limit - 2 minutes between OTP requests
                logger?.LogInformation($"[LOGIN-OTP] Checking rate limit for user");
                var recentOtp = await this.context.TblOtpManagers
                    .Where(x => x.Username == user.Username && x.Otptype == "login")
                    .OrderByDescending(x => x.Createddate)
                    .FirstOrDefaultAsync();

                if (recentOtp != null && recentOtp.Expiration > DateTime.UtcNow)
                {
                    double remainingSeconds = (recentOtp.Expiration - DateTime.UtcNow).TotalSeconds;
                    logger?.LogWarning($"[LOGIN-OTP] Rate limit exceeded, remaining: {remainingSeconds} seconds");
                    response.Result = "fail";
                    response.ErrorMessage = $"Please wait {(int)remainingSeconds} seconds before requesting a new OTP";
                    return response;
                }

                // ✅ Check for too many failed OTP verification attempts (brute force protection)
                logger?.LogInformation($"[LOGIN-OTP] Checking for failed OTP attempts");
                var oneHourAgo = DateTime.UtcNow.AddHours(-1);
                var failedAttempts = await this.context.TblOtpManagers
                    .Where(x => x.Username == user.Username && 
                                x.Otptype == "login" && 
                                x.IsUsed == false &&  // Not used = failed attempts
                                x.Createddate >= oneHourAgo)
                    .CountAsync();

                if (failedAttempts > 5)
                {
                    logger?.LogWarning($"[LOGIN-OTP] Too many failed OTP attempts ({failedAttempts}) for user {user.Username} in last hour");
                    response.Result = "fail";
                    response.ErrorMessage = "Too many failed OTP attempts. Please try again after 1 hour.";
                    return response;
                }

                if (failedAttempts > 0)
                {
                    logger?.LogInformation($"[LOGIN-OTP] User has {failedAttempts} failed attempts in last hour");
                }

                // Delete old login OTPs for this user
                logger?.LogInformation($"[LOGIN-OTP] Deleting old login OTPs");
                var oldLoginOtps = await this.context.TblOtpManagers
                    .Where(x => x.Username == user.Username && x.Otptype == "login")
                    .ToListAsync();
                
                if (oldLoginOtps.Count > 0)
                {
                    logger?.LogInformation($"[LOGIN-OTP] Found {oldLoginOtps.Count} old OTPs to delete");
                    this.context.TblOtpManagers.RemoveRange(oldLoginOtps);
                    await this.context.SaveChangesAsync();
                }

                // Generate new OTP
                logger?.LogInformation($"[LOGIN-OTP] Generating new OTP");
                var newOtp = await GenerateOtp(user.Username ?? string.Empty, "login");
                
                if (newOtp == null)
                {
                    logger?.LogError($"[LOGIN-OTP] GenerateOtp returned null");
                    response.Result = "fail";
                    response.ErrorMessage = "Failed to generate OTP";
                    return response;
                }
                
                logger?.LogInformation($"[LOGIN-OTP] New OTP created: {newOtp.Otptext}");

                // Send OTP email
                try
                {
                    logger?.LogInformation($"[LOGIN-OTP] Sending OTP email to {user.Email}");
                    if (!string.IsNullOrWhiteSpace(user.Email))
                    {
                        await SendOtpMail(user.Email, newOtp.Otptext, user.Name, "login");
                    }
                    logger?.LogInformation($"[LOGIN-OTP] Email sent successfully");
                }
                catch (Exception emailEx)
                {
                    // OTP is created but email failed - still return success but warn
                    logger?.LogWarning($"[LOGIN-OTP] Email send failed: {emailEx.Message}");
                    response.Result = "pass";
                    response.ErrorMessage = $"OTP created but email send failed. OTP for testing: {newOtp.Otptext}";
                    return response;
                }

                response.Result = "pass";
                response.ErrorMessage = "OTP sent to your registered email";
                logger?.LogInformation($"[LOGIN-OTP] Request completed successfully");
                return response;
            }
            catch (Exception ex)
            {
                logger?.LogError($"[LOGIN-OTP] Exception: {ex.Message}\nStackTrace: {ex.StackTrace}");
                response.Result = "fail";
                response.ErrorMessage = $"Failed to send OTP: {ex.Message}";
                return response;
            }
        }

        public async Task<TokenResponse?> VerifyLoginOtp(string email, string otptext)
        {
            logger?.LogInformation($"[VERIFY-LOGIN] Request received for email: {email}");
            var user = await GetUserByEmail(email);
            if (user == null)
            {
                logger?.LogWarning($"[VERIFY-LOGIN] User not found");
                return null;
            }

            bool valid = await ValidateOTP(user.Username ?? string.Empty, otptext);
            if (!valid)
            {
                logger?.LogWarning($"[VERIFY-LOGIN] OTP validation failed");
                return null;
            }

            logger?.LogInformation($"[VERIFY-LOGIN] OTP validated, generating token");
            // OTP valid - generate token using unified method
            var token = await refreshHandler.GenerateJwtToken(user);
            
            // Send login confirmation email
            if (token != null)
            {
                try
                {
                    logger?.LogInformation($"[VERIFY-LOGIN] Sending login confirmation email to {user.Email}");
                    await SendConfirmationEmail(user.Email, user.Name ?? string.Empty, "login_successful");
                    logger?.LogInformation($"[VERIFY-LOGIN] Login confirmation email sent successfully");
                }
                catch (Exception emailEx)
                {
                    logger?.LogWarning($"[VERIFY-LOGIN] Failed to send confirmation email: {emailEx.Message}");
                    // Don't fail login if email fails
                }
            }
            
            return token;
        }

        private async Task SaveChangesAsync()
        {
            await this.context.SaveChangesAsync();
        }

        // Generate OTP and save to database
        private async Task<TblOtpManager> GenerateOtp(string username, string otptype)
        {
            try
            {
                logger?.LogInformation($"[OTP-GENERATE] Starting OTP generation for username: {username}, type: {otptype}");
                
                // Generate random 6-digit OTP
                byte[] tokenData = new byte[4];
                System.Security.Cryptography.RandomNumberGenerator.Fill(tokenData);
                int otp = BitConverter.ToInt32(tokenData, 0) % 1000000;
                if (otp < 0) otp = -otp;
                string otptext = otp.ToString("D6");
                
                logger?.LogInformation($"[OTP-GENERATE] Generated OTP: {otptext}");

                // Create OTP record with all required fields
                var otpManager = new TblOtpManager
                {
                    Username = username,
                    Otptext = otptext,
                    Otptype = otptype,
                    Expiration = DateTime.UtcNow.AddMinutes(2), // OTP valid for 2 minutes (stored as UTC)
                    IsUsed = false,
                    Createddate = DateTime.UtcNow
                };

                logger?.LogInformation($"[OTP-GENERATE] OTP object created with expiration: {otpManager.Expiration}");

                // Add to database
                this.context.TblOtpManagers.Add(otpManager);
                logger?.LogInformation($"[OTP-GENERATE] OTP added to context");
                
                int saveResult = await this.context.SaveChangesAsync();
                logger?.LogInformation($"[OTP-GENERATE] SaveChangesAsync returned: {saveResult}");
                
                if (saveResult <= 0)
                {
                    logger?.LogError($"[OTP-GENERATE] SaveChangesAsync returned {saveResult} - Failed to save");
                    throw new Exception("Failed to save OTP to database");
                }
                
                logger?.LogInformation($"[OTP-GENERATE] OTP saved successfully to database");

                return otpManager;
            }
            catch (Exception ex)
            {
                logger?.LogError($"[OTP-GENERATE] Exception: {ex.Message}\nStackTrace: {ex.StackTrace}");
                throw new Exception($"Error generating OTP: {ex.Message}", ex);
            }
        }

        // Removed - using updated version in new password management section below

        private async Task<bool> ValidateOTP(string username, string otptext)
        {
            logger?.LogInformation($"[VALIDATE-OTP] Validating OTP for username: {username}");
            var otp = await this.context.TblOtpManagers.FirstOrDefaultAsync(x => x.Username == username && x.Otptext == otptext && x.Expiration > DateTime.UtcNow && x.IsUsed == false);
            if (otp != null)
            {
                logger?.LogInformation($"[VALIDATE-OTP] OTP found and valid, marking as used");
                otp.IsUsed = true;
                await this.context.SaveChangesAsync();
                return true;
            }
            logger?.LogWarning($"[VALIDATE-OTP] OTP not found or invalid");
            return false;
        }

        /// <summary>
        /// Update user status (active/inactive)
        /// Admin or super admin can deactivate users
        /// </summary>
        public async Task<APIResponse> UpdateStatus(string username, bool userstatus)
        {
           APIResponse response = new APIResponse();
            var _user = await this.context.TblUsers.FirstOrDefaultAsync(x => (x.Username == username || x.Email == username));
            if (_user != null)
            {
                _user.Isactive = userstatus;
                await this.context.SaveChangesAsync();
                response.Result = "pass";
                response.ErrorMessage = "User status updated successfully";
            }
            else
            {
                response.Result = "fail";
                response.ErrorMessage = "Invalid username";
            }
            return response;
        }

        public async Task<APIResponse> CreateManagedUser(string requestedByUsername, CreateManagedUserRequest request, string? clientIp, string applicationUrl)
        {
            var response = new APIResponse();
            var requester = await context.TblUsers.FirstOrDefaultAsync(user =>
                user.Email == requestedByUsername || user.Username == requestedByUsername);
            if (requester == null || !string.Equals(requester.Role, "super_admin", StringComparison.OrdinalIgnoreCase))
            {
                response.Result = "fail";
                response.ErrorMessage = "Only a super admin can create users.";
                return response;
            }

            var email = request.Email.Trim().ToLowerInvariant();
            if (await context.TblUsers.AnyAsync(user => user.Email == email))
            {
                response.Result = "fail";
                response.ErrorMessage = "A user with this email already exists.";
                return response;
            }

            var baseUsername = new string(request.Name.Trim().ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
            if (baseUsername.Length < 3) baseUsername = "user";
            baseUsername = baseUsername[..Math.Min(baseUsername.Length, 35)];
            string username;
            do
            {
                username = $"{baseUsername}{RandomNumberGenerator.GetInt32(1000, 10000)}";
            }
            while (await context.TblUsers.AnyAsync(user => user.Username == username));

            var temporaryPassword = GenerateTemporaryPassword();
            var user = new TblUser
            {
                Username = username,
                Name = request.Name.Trim(),
                Email = email,
                Phone = request.Phone?.Trim(),
                CompanyId = string.IsNullOrWhiteSpace(request.CompanyId) ? requester.CompanyId : request.CompanyId.Trim(),
                Role = request.Role.Trim(),
                Password = BCrypt.Net.BCrypt.HashPassword(temporaryPassword),
                Isactive = true,
                Islocked = false,
                Failattempt = 0,
                AuthProvider = "Email/Password",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
                MustChangePassword = true
            };

            await context.TblUsers.AddAsync(user);
            await context.SaveChangesAsync();
            await UpdatePWDManager(username, temporaryPassword);

            try
            {
                await emailService.SendEmail(new Mailrequest
                {
                    ToEmail = user.Email,
                    Subject = "Your account credentials",
                    Body = $"<div style='font-family:Arial,sans-serif;max-width:620px;margin:auto;color:#24324a'><div style='background:#4338ca;color:#fff;padding:24px;border-radius:12px 12px 0 0'><h2 style='margin:0'>Welcome to CodeXClear</h2><p style='margin:8px 0 0;opacity:.9'>Your account is ready</p></div><div style='border:1px solid #e2e8f0;border-top:0;padding:24px;border-radius:0 0 12px 12px'><p>Hello {System.Net.WebUtility.HtmlEncode(user.Name)},</p><p>An account has been created for you. Use the credentials below to sign in:</p><table style='border-collapse:collapse;width:100%;margin:18px 0'><tr><td style='padding:10px;background:#f8fafc;font-weight:bold'>Login ID</td><td style='padding:10px;background:#f8fafc'>{System.Net.WebUtility.HtmlEncode(username)}</td></tr><tr><td style='padding:10px;background:#f8fafc;font-weight:bold'>Temporary password</td><td style='padding:10px;background:#f8fafc'>{System.Net.WebUtility.HtmlEncode(temporaryPassword)}</td></tr></table><p><a href='{System.Net.WebUtility.HtmlEncode(applicationUrl)}' style='display:inline-block;background:#4338ca;color:#fff;text-decoration:none;padding:12px 20px;border-radius:8px;font-weight:bold'>Open CodeXClear</a></p><p style='color:#64748b;font-size:13px'>For security, you must change the temporary password immediately after your first login.</p><p style='color:#64748b;font-size:12px'>If you did not expect this account, contact your administrator.</p></div></div>"
                });
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "User created but credential email failed for {Email}", user.Email);
            }

            response.Result = "pass";
            response.ErrorMessage = "User created and credentials emailed.";
            response.Data = new { username, email = user.Email, temporaryPasswordSent = true };
            return response;
        }

        public async Task<List<TblRole>> GetAssignableRoles(string username)
        {
            var requester = await context.TblUsers.FirstOrDefaultAsync(user => user.Email == username || user.Username == username);
            var requesterRole = requester == null ? null : await context.TblRoles.FirstOrDefaultAsync(role => role.Code == requester.Role);
            var level = requesterRole?.RoleLevel ?? 10;
            return await context.TblRoles.AsNoTracking()
                .Where(role => role.Status != false && (role.RoleLevel ?? 10) >= level)
                .OrderBy(role => role.RoleLevel).ThenBy(role => role.Name)
                .ToListAsync();
        }

        public async Task<APIResponse> UpdateManagedUser(string requestedByUsername, UpdateManagedUserRequest request)
        {
            var response = new APIResponse();
            var requester = await context.TblUsers.FirstOrDefaultAsync(user => user.Email == requestedByUsername || user.Username == requestedByUsername);
            if (requester == null || !string.Equals(requester.Role, "super_admin", StringComparison.OrdinalIgnoreCase))
            {
                response.Result = "fail"; response.ErrorMessage = "Only a super admin can edit users."; return response;
            }

            var user = await context.TblUsers.FirstOrDefaultAsync(item => item.Username == request.Username || item.Email == request.Username);
            if (user == null) { response.Result = "fail"; response.ErrorMessage = "User not found."; return response; }
            if (!string.IsNullOrWhiteSpace(request.NewUsername) && !string.Equals(request.NewUsername, user.Username, StringComparison.OrdinalIgnoreCase))
            {
                if (await context.TblUsers.AnyAsync(item => item.Username == request.NewUsername))
                { response.Result = "fail"; response.ErrorMessage = "Username is already in use."; return response; }
                user.Username = request.NewUsername.Trim();
            }

            var allowedRoles = await GetAssignableRoles(requestedByUsername);
            if (!allowedRoles.Any(role => role.Code == request.Role))
            { response.Result = "fail"; response.ErrorMessage = "Selected role is not assignable."; return response; }

            user.Name = request.Name.Trim();
            user.Phone = request.Phone?.Trim();
            user.CompanyId = string.IsNullOrWhiteSpace(request.CompanyId) ? null : request.CompanyId.Trim();
            user.Role = request.Role.Trim();
            user.Isactive = request.IsActive;
            user.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync();
            response.Result = "pass"; response.ErrorMessage = "User updated successfully."; return response;
        }

        private static string GenerateTemporaryPassword()
        {
            const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
            const string lower = "abcdefghijkmnopqrstuvwxyz";
            const string digits = "23456789";
            const string special = "@$!%*?&";
            var chars = new[]
            {
                upper[RandomNumberGenerator.GetInt32(upper.Length)],
                lower[RandomNumberGenerator.GetInt32(lower.Length)],
                digits[RandomNumberGenerator.GetInt32(digits.Length)],
                special[RandomNumberGenerator.GetInt32(special.Length)]
            }.Concat(Enumerable.Range(0, 8).Select(_ => (upper + lower + digits + special)[RandomNumberGenerator.GetInt32(upper.Length + lower.Length + digits.Length + special.Length)])).ToArray();
            return new string(chars.OrderBy(_ => RandomNumberGenerator.GetInt32(int.MaxValue)).ToArray());
        }

        private async Task UpdatePWDManager(string username, string password)
        {
            var _otp = new TblPwdManger
            {
                Username = username,
                Password = password,
                ModifyDate = DateTime.UtcNow
            };
            await this.context.TblPwdMangers.AddAsync(_otp);
            await this.context.SaveChangesAsync();
        }

        private async Task<bool> ValidatepwdHistory(string username, string password)
        {
            bool response = false;
            var _pwd = await this.context.TblPwdMangers.Where(x => x.Username == username).OrderByDescending(p => p.ModifyDate).Take(3).ToListAsync();
            if (_pwd != null && _pwd.Count > 0)
            {
                var validate = _pwd.Where(x => 
                {
                    try
                    {
                        return BCrypt.Net.BCrypt.Verify(password, x.Password);
                    }
                    catch (Exception ex)
                    {
                        logger?.LogWarning($"[VALIDATE-PWD-HISTORY] Corrupted password hash detected for user {username}: {ex.Message}");
                        return false;
                    }
                });
                if (validate.Any())
                {
                    response = true;
                }
            }
            return response;
        }

        /// <summary>
        /// Create password for authenticated user (after OTP login)
        /// User must be authenticated via JWT token
        /// </summary>
        public async Task<APIResponse> CreatePassword(string username, string newPassword)
        {
            APIResponse response = new APIResponse();
            logger?.LogInformation($"[CREATE-PWD] Request received for username: {username}");
            
            try
            {
                if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(newPassword))
                {
                    logger?.LogWarning($"[CREATE-PWD] Invalid parameters");
                    response.Result = "fail";
                    response.ErrorMessage = "Username and password are required";
                    return response;
                }

                var user = await this.context.TblUsers.FirstOrDefaultAsync(x => (x.Username == username || x.Email == username) && x.Isactive == true);
                if (user == null)
                {
                    logger?.LogWarning($"[CREATE-PWD] User not found: {username}");
                    response.Result = "fail";
                    response.ErrorMessage = "User not found";
                    return response;
                }

                // Check if user already has a password (not EMAIL_AUTH_ONLY)
                if (!string.IsNullOrWhiteSpace(user.Password) && user.Password != "EMAIL_AUTH_ONLY" && !user.MustChangePassword)
                {
                    logger?.LogWarning($"[CREATE-PWD] User already has password set");
                    response.Result = "fail";
                    response.ErrorMessage = "Password already set for this user. Use reset password instead.";
                    return response;
                }

                // Hash and set the password
                string hashedPassword = BCrypt.Net.BCrypt.HashPassword(newPassword);
                user.Password = hashedPassword;
                user.MustChangePassword = false;
                user.UpdatedAt = DateTime.UtcNow;
                await this.context.SaveChangesAsync();
                await UpdatePWDManager(username, newPassword);

                logger?.LogInformation($"[CREATE-PWD] Password created successfully for user: {username}");
                
                // Send password created confirmation email
                try
                {
                    logger?.LogInformation($"[CREATE-PWD] Sending password created confirmation email to {user.Email}");
                    await SendConfirmationEmail(user.Email, user.Name ?? string.Empty, "password_created");
                    logger?.LogInformation($"[CREATE-PWD] Password created confirmation email sent successfully");
                }
                catch (Exception emailEx)
                {
                    logger?.LogWarning($"[CREATE-PWD] Failed to send confirmation email: {emailEx.Message}");
                    // Don't fail password creation if email fails
                }
                
                response.Result = "pass";
                response.ErrorMessage = "Password created successfully";
                return response;
            }
            catch (Exception ex)
            {
                logger?.LogError($"[CREATE-PWD] Exception: {ex.Message}\nStackTrace: {ex.StackTrace}");
                response.Result = "fail";
                response.ErrorMessage = $"Failed to create password: {ex.Message}";
                return response;
            }
        }

        /// <summary>
        /// Request OTP for forgot password - user provides email
        /// Used when user forgot their password
        /// </summary>
        public async Task<APIResponse> RequestForgotPasswordOtp(string email)
        {
            APIResponse response = new APIResponse();
            logger?.LogInformation($"[FORGOT-PWD-OTP] Request received for email: {email}");
            
            try
            {
                if (string.IsNullOrWhiteSpace(email))
                {
                    logger?.LogWarning($"[FORGOT-PWD-OTP] Email is empty");
                    response.Result = "fail";
                    response.ErrorMessage = "Email is required";
                    return response;
                }

                // Find user by email
                var user = await GetUserByEmail(email);
                if (user == null)
                {
                    logger?.LogWarning($"[FORGOT-PWD-OTP] User not found for email: {email}");
                    response.Result = "fail";
                    response.ErrorMessage = "Email not registered. Please register first.";
                    return response;
                }

                if (user.Isactive == false)
                {
                    logger?.LogWarning($"[FORGOT-PWD-OTP] User account is inactive: {user.Username}");
                    response.Result = "fail";
                    response.ErrorMessage = "User account is inactive. Contact support.";
                    return response;
                }

                // Check if user has password set (not EMAIL_AUTH_ONLY)
                if (string.IsNullOrWhiteSpace(user.Password) || user.Password == "EMAIL_AUTH_ONLY")
                {
                    logger?.LogWarning($"[FORGOT-PWD-OTP] User has no password set: {user.Username}");
                    response.Result = "fail";
                    response.ErrorMessage = "Password not yet created. Please create a password first.";
                    return response;
                }

                logger?.LogInformation($"[FORGOT-PWD-OTP] User found: {user.Username}");

                // Check rate limit - 2 minutes between OTP requests
                logger?.LogInformation($"[FORGOT-PWD-OTP] Checking rate limit");
                var recentOtp = await this.context.TblOtpManagers
                    .Where(x => x.Username == user.Username && x.Otptype == "forgotpassword")
                    .OrderByDescending(x => x.Createddate)
                    .FirstOrDefaultAsync();

                if (recentOtp != null && recentOtp.Expiration > DateTime.UtcNow)
                {
                    double remainingSeconds = (recentOtp.Expiration - DateTime.UtcNow).TotalSeconds;
                    logger?.LogWarning($"[FORGOT-PWD-OTP] Rate limit exceeded, remaining: {remainingSeconds} seconds");
                    response.Result = "fail";
                    response.ErrorMessage = $"Please wait {(int)remainingSeconds} seconds before requesting a new OTP";
                    return response;
                }

                // Delete old OTPs for this user
                logger?.LogInformation($"[FORGOT-PWD-OTP] Deleting old OTPs");
                var oldOtps = await this.context.TblOtpManagers
                    .Where(x => x.Username == user.Username && x.Otptype == "forgotpassword")
                    .ToListAsync();
                
                if (oldOtps.Count > 0)
                {
                    this.context.TblOtpManagers.RemoveRange(oldOtps);
                    await this.context.SaveChangesAsync();
                }

                // Generate new OTP
                logger?.LogInformation($"[FORGOT-PWD-OTP] Generating new OTP");
                var newOtp = await GenerateOtp(user.Username ?? string.Empty, "forgotpassword");
                
                if (newOtp == null)
                {
                    logger?.LogError($"[FORGOT-PWD-OTP] GenerateOtp returned null");
                    response.Result = "fail";
                    response.ErrorMessage = "Failed to generate OTP";
                    return response;
                }

                logger?.LogInformation($"[FORGOT-PWD-OTP] New OTP created: {newOtp.Otptext}");

                // Send OTP email
                try
                {
                    logger?.LogInformation($"[FORGOT-PWD-OTP] Sending OTP email to {user.Email}");
                    if (!string.IsNullOrWhiteSpace(user.Email))
                    {
                        await SendOtpMail(user.Email, newOtp.Otptext, user.Name, "forgot password");
                    }
                    logger?.LogInformation($"[FORGOT-PWD-OTP] Email sent successfully");
                }
                catch (Exception emailEx)
                {
                    logger?.LogWarning($"[FORGOT-PWD-OTP] Email send failed: {emailEx.Message}");
                    response.Result = "pass";
                    response.ErrorMessage = $"OTP created but email send failed. OTP for testing: {newOtp.Otptext}";
                    return response;
                }

                response.Result = "pass";
                response.ErrorMessage = $"OTP sent to {email}. Please check your email.";
                logger?.LogInformation($"[FORGOT-PWD-OTP] Request completed successfully");
                return response;
            }
            catch (Exception ex)
            {
                logger?.LogError($"[FORGOT-PWD-OTP] Exception: {ex.Message}\nStackTrace: {ex.StackTrace}");
                response.Result = "fail";
                response.ErrorMessage = $"Failed to send OTP: {ex.Message}";
                return response;
            }
        }

        /// <summary>
        /// Reset password using OTP sent to email
        /// User provides email, OTP, and new password
        /// </summary>
        public async Task<APIResponse> ResetPasswordWithOtp(string emailOrUsername, string otp, string newPassword)
        {
            APIResponse response = new APIResponse();
            logger?.LogInformation($"[RESET-PWD-OTP] Request received for email/username: {emailOrUsername}");
            
            try
            {
                if (string.IsNullOrWhiteSpace(emailOrUsername) || string.IsNullOrWhiteSpace(otp) || string.IsNullOrWhiteSpace(newPassword))
                {
                    logger?.LogWarning($"[RESET-PWD-OTP] Invalid parameters");
                    response.Result = "fail";
                    response.ErrorMessage = "Email/username, OTP, and password are required";
                    return response;
                }

                // Find user by email or username
                var user = await GetUserByEmail(emailOrUsername);
                if (user == null)
                {
                    user = await this.context.TblUsers.FirstOrDefaultAsync(x => 
                        (x.Username == emailOrUsername || x.Email == emailOrUsername) && x.Isactive == true);
                }
                
                if (user == null)
                {
                    logger?.LogWarning($"[RESET-PWD-OTP] User not found for email/username: {emailOrUsername}");
                    response.Result = "fail";
                    response.ErrorMessage = "User not found";
                    return response;
                }

                // Check if user has password set (not EMAIL_AUTH_ONLY)
                if (string.IsNullOrWhiteSpace(user.Password) || user.Password == "EMAIL_AUTH_ONLY")
                {
                    logger?.LogWarning($"[RESET-PWD-OTP] User has no password set: {user.Username}");
                    response.Result = "fail";
                    response.ErrorMessage = "Password not yet created. Please use create password endpoint.";
                    return response;
                }

                logger?.LogInformation($"[RESET-PWD-OTP] User found: {user.Username}");

                // Validate OTP
                logger?.LogInformation($"[RESET-PWD-OTP] Validating OTP");
                bool otpValid = await ValidateOTP(user.Username ?? string.Empty, otp);
                if (!otpValid)
                {
                    logger?.LogWarning($"[RESET-PWD-OTP] OTP validation failed");
                    response.Result = "fail";
                    response.ErrorMessage = "Invalid or expired OTP";
                    return response;
                }

                // Validate password history
                logger?.LogInformation($"[RESET-PWD-OTP] Validating password history");
                bool pwdUsedBefore = await ValidatepwdHistory(user.Username ?? string.Empty, newPassword);
                if (pwdUsedBefore)
                {
                    logger?.LogWarning($"[RESET-PWD-OTP] Password used in last 3 transactions");
                    response.Result = "fail";
                    response.ErrorMessage = "Cannot use the same password used in last 3 transactions";
                    return response;
                }

                // Hash and set the password
                try
                {
                    string hashedPassword = BCrypt.Net.BCrypt.HashPassword(newPassword);
                    user.Password = hashedPassword;
                    user.UpdatedAt = DateTime.UtcNow;
                    await this.context.SaveChangesAsync();
                    await UpdatePWDManager(user.Username ?? string.Empty, newPassword);

                    logger?.LogInformation($"[RESET-PWD-OTP] Password reset successfully for user: {user.Username}");
                    
                    // Send password reset confirmation email
                    try
                    {
                        logger?.LogInformation($"[RESET-PWD-OTP] Sending password reset confirmation email to {user.Email}");
                        await SendConfirmationEmail(user.Email, user.Name ?? string.Empty, "password_reset");
                        logger?.LogInformation($"[RESET-PWD-OTP] Password reset confirmation email sent successfully");
                    }
                    catch (Exception emailEx)
                    {
                        logger?.LogWarning($"[RESET-PWD-OTP] Failed to send confirmation email: {emailEx.Message}");
                        // Don't fail password reset if email fails
                    }
                    
                    response.Result = "pass";
                    response.ErrorMessage = "Password reset successfully";
                    return response;
                }
                catch (Exception hashEx) when (hashEx.Message.Contains("salt") || hashEx.Message.Contains("Invalid") || hashEx.Message.Contains("BCrypt"))
                {
                    // BCrypt error detected - clear the corrupted password and retry
                    logger?.LogWarning($"[RESET-PWD-OTP] BCrypt error detected: {hashEx.Message}. Clearing password and retrying...");
                    user.Password = null;
                    await this.context.SaveChangesAsync();
                    
                    try
                    {
                        string hashedPassword = BCrypt.Net.BCrypt.HashPassword(newPassword);
                        user.Password = hashedPassword;
                        await this.context.SaveChangesAsync();
                        await UpdatePWDManager(user.Username ?? string.Empty, newPassword);
                        
                        logger?.LogInformation($"[RESET-PWD-OTP] Password reset successfully after clearing password");
                        
                        // Send password reset confirmation email
                        try
                        {
                            logger?.LogInformation($"[RESET-PWD-OTP] Sending password reset confirmation email to {user.Email}");
                            await SendConfirmationEmail(user.Email, user.Name ?? string.Empty, "password_reset");
                            logger?.LogInformation($"[RESET-PWD-OTP] Password reset confirmation email sent successfully");
                        }
                        catch (Exception emailEx)
                        {
                            logger?.LogWarning($"[RESET-PWD-OTP] Failed to send confirmation email: {emailEx.Message}");
                            // Don't fail password reset if email fails
                        }
                        
                        response.Result = "pass";
                        response.ErrorMessage = "Password reset successfully";
                        return response;
                    }
                    catch (Exception retryEx)
                    {
                        logger?.LogError($"[RESET-PWD-OTP] Failed even after clearing: {retryEx.Message}");
                        throw new Exception($"Password hash generation failed after retry. Please try again later.");
                    }
                }
            }
            catch (Exception ex)
            {
                logger?.LogError($"[RESET-PWD-OTP] Exception: {ex.Message}\nStackTrace: {ex.StackTrace}");
                response.Result = "fail";
                response.ErrorMessage = $"Failed to reset password: {ex.Message}";
                return response;
            }
        }

        /// <summary>
        /// Reset password using old password (authenticated user)
        /// User must know their current password
        /// </summary>
        public async Task<APIResponse> ResetPasswordWithOldPassword(string emailOrUsername, string oldPassword, string newPassword)
        {
            APIResponse response = new APIResponse();
            logger?.LogInformation($"[RESET-PWD-OLD] Request received for email/username: {emailOrUsername}");
            
            try
            {
                if (string.IsNullOrWhiteSpace(emailOrUsername) || string.IsNullOrWhiteSpace(newPassword))
                {
                    logger?.LogWarning($"[RESET-PWD-OLD] Invalid parameters");
                    response.Result = "fail";
                    response.ErrorMessage = "Email/username and new password are required";
                    return response;
                }

                // Look up user by email or username
                var user = await this.context.TblUsers.FirstOrDefaultAsync(x => 
                    (x.Email == emailOrUsername || x.Username == emailOrUsername) && x.Isactive == true);
                
                if (user == null)
                {
                    logger?.LogWarning($"[RESET-PWD-OLD] User not found: {emailOrUsername}");
                    response.Result = "fail";
                    response.ErrorMessage = "User not found or inactive";
                    return response;
                }

                // Check if user has password set
                bool hasPassword = !string.IsNullOrWhiteSpace(user.Password) && user.Password != "EMAIL_AUTH_ONLY";
                
                if (hasPassword)
                {
                    // User has password - old password is required
                    if (string.IsNullOrWhiteSpace(oldPassword))
                    {
                        logger?.LogWarning($"[RESET-PWD-OLD] Old password required but not provided");
                        response.Result = "fail";
                        response.ErrorMessage = "Old password is required";
                        return response;
                    }

                    // Verify old password
                    logger?.LogInformation($"[RESET-PWD-OLD] Verifying old password");
                    if (!BCrypt.Net.BCrypt.Verify(oldPassword, user.Password))
                    {
                        logger?.LogWarning($"[RESET-PWD-OLD] Old password verification failed");
                        response.Result = "fail";
                        response.ErrorMessage = "Old password is incorrect";
                        return response;
                    }
                }
                else
                {
                    logger?.LogWarning($"[RESET-PWD-OLD] User has no password set");
                    response.Result = "fail";
                    response.ErrorMessage = "User does not have a password set. Use create password instead.";
                    return response;
                }

                // Validate password history
                logger?.LogInformation($"[RESET-PWD-OLD] Validating password history");
                bool pwdUsedBefore = await ValidatepwdHistory(user.Username ?? string.Empty, newPassword);
                if (pwdUsedBefore)
                {
                    logger?.LogWarning($"[RESET-PWD-OLD] Password used in last 3 transactions");
                    response.Result = "fail";
                    response.ErrorMessage = "Cannot use the same password used in last 3 transactions";
                    return response;
                }

                // Hash and set the new password
                string hashedPassword = BCrypt.Net.BCrypt.HashPassword(newPassword);
                user.Password = hashedPassword;
                user.UpdatedAt = DateTime.UtcNow;
                await this.context.SaveChangesAsync();
                await UpdatePWDManager(user.Username ?? string.Empty, newPassword);

                logger?.LogInformation($"[RESET-PWD-OLD] Password reset successfully for user: {user.Username}");
                response.Result = "pass";
                response.ErrorMessage = "Password reset successfully";
                return response;
            }
            catch (Exception ex)
            {
                logger?.LogError($"[RESET-PWD-OLD] Exception: {ex.Message}\nStackTrace: {ex.StackTrace}");
                response.Result = "fail";
                response.ErrorMessage = $"Failed to reset password: {ex.Message}";
                return response;
            }
        }

        /// <summary>
        /// Login with username or email and password (after password is set)
        /// Identifier may be either an email address or a username
        /// </summary>
        public async Task<TokenResponse?> LoginWithPassword(string identifier, string password)
        {
            logger?.LogInformation($"[LOGIN-PWD] Request received for identifier: {identifier}");
            
            try
            {
                if (string.IsNullOrWhiteSpace(identifier) || string.IsNullOrWhiteSpace(password))
                {
                    logger?.LogWarning($"[LOGIN-PWD] Invalid parameters");
                    return null;
                }

                // Try lookup by email first, then by username
                TblUser? user = null;
                try
                {
                    user = await GetUserByEmail(identifier);
                }
                catch (Exception ex)
                {
                    logger?.LogWarning($"[LOGIN-PWD] GetUserByEmail threw: {ex.Message}");
                }

                if (user == null)
                {
                    logger?.LogInformation($"[LOGIN-PWD] No user found by email, trying username lookup for: {identifier}");
                    user = await this.context.TblUsers.FirstOrDefaultAsync(u => u.Username == identifier || u.Email == identifier);
                }
                if (user == null)
                {
                    logger?.LogWarning($"[LOGIN-PWD] User not found for identifier: {identifier}");
                    return null;
                }

                if (user.Isactive == false)
                {
                    logger?.LogWarning($"[LOGIN-PWD] User account is inactive: {user.Username}");
                    return null;
                }

                // Check if user has password set (not EMAIL_AUTH_ONLY)
                if (string.IsNullOrWhiteSpace(user.Password) || user.Password == "EMAIL_AUTH_ONLY")
                {
                    logger?.LogWarning($"[LOGIN-PWD] User has no password set");
                    // Store special error indicator that password is not created
                    throw new InvalidOperationException("PASSWORD_NOT_CREATED");
                }

                // Verify password using bcrypt
                logger?.LogInformation($"[LOGIN-PWD] Verifying password");
                if (!BCrypt.Net.BCrypt.Verify(password, user.Password))
                {
                    logger?.LogWarning($"[LOGIN-PWD] Password verification failed");
                    return null;
                }

                logger?.LogInformation($"[LOGIN-PWD] Password verified, generating token");
                // Password valid - generate token using unified method
                return await refreshHandler.GenerateJwtToken(user);
            }
            catch (InvalidOperationException ex) when (ex.Message == "PASSWORD_NOT_CREATED")
            {
                logger?.LogWarning($"[LOGIN-PWD] Password not created for identifier: {identifier}");
                throw;
            }
            catch (Exception ex)
            {
                logger?.LogError($"[LOGIN-PWD] Exception: {ex.Message}\nStackTrace: {ex.StackTrace}");
                return null;
            }
        }

        // Send OTP email using EmailTemplateService
        private async Task SendOtpMail(string useremail, string otptext, string name, string purpose = "registration")
        {
            try
            {
                var mailrequest = new Mailrequest
                {
                    ToEmail = useremail,
                    Subject = this.emailTemplateService.GenerateOtpEmailSubject(purpose),
                    Body = this.emailTemplateService.GenerateOtpEmailBody(name, otptext, purpose, fallbackEmail: useremail)
                };
                
                await this.emailService.SendEmail(mailrequest);
            }
            catch (Exception ex)
            {
                logger?.LogError($"[SEND-OTP-MAIL] Failed to send OTP email: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// Send confirmation email for successful operations using EmailTemplateService
        /// </summary>
        private async Task SendConfirmationEmail(string email, string name, string actionType = "registration")
        {
            try
            {
                var mailrequest = new Mailrequest
                {
                    ToEmail = email,
                    Subject = this.emailTemplateService.GenerateConfirmationEmailSubject(actionType),
                    Body = this.emailTemplateService.GenerateConfirmationEmailBody(name, actionType, fallbackEmail: email)
                };
                
                await this.emailService.SendEmail(mailrequest);
            }
            catch (Exception ex)
            {
                logger?.LogWarning($"[SEND-CONFIRMATION-EMAIL] Failed to send confirmation email: {ex.Message}");
                // Don't throw - confirmation email is non-critical
            }
        }

        /// <summary>
        /// Register Google OAuth user
        /// </summary>
        public async Task<TblUser?> RegisterGoogleUser(UserRegister userRegister, string googleId)
        {
            logger?.LogInformation($"[GOOGLE-REGISTER] Registering Google user with ID: {googleId}");
            try
            {
                if (userRegister == null || string.IsNullOrWhiteSpace(userRegister.Email))
                {
                    logger?.LogWarning($"[GOOGLE-REGISTER] Invalid user register data");
                    return null;
                }

                // Check if user already exists
                var existingUser = await this.context.TblUsers.FirstOrDefaultAsync(u => u.GoogleId == googleId);
                if (existingUser != null)
                {
                    logger?.LogInformation($"[GOOGLE-REGISTER] User already exists: {existingUser.Username}");
                    return existingUser;
                }

                // Create new user from Google auth
                string username = "u" + Guid.NewGuid().ToString("N").Substring(0, 8);
                var newUser = new TblUser
                {
                    Username = username,
                    Name = userRegister.Email.Split('@')[0], // Use email prefix as name
                    Email = userRegister.Email,
                    Phone = null,
                    Password = "GOOGLE_AUTH_ONLY",
                    GoogleId = googleId,
                    AuthProvider = "Google",
                    Isactive = true,
                    Islocked = false,
                    Failattempt = 0,
                    Role = userRegister.Role ?? "user",
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                await this.context.TblUsers.AddAsync(newUser);
                await this.context.SaveChangesAsync();
                logger?.LogInformation($"[GOOGLE-REGISTER] User created successfully: {username}");
                return newUser;
            }
            catch (Exception ex)
            {
                logger?.LogError($"[GOOGLE-REGISTER] Exception: {ex.Message}\nStackTrace: {ex.StackTrace}");
                return null;
            }
        }

        // ==================== SUPER ADMIN ROLE MANAGEMENT METHODS ====================

        /// <summary>
        /// Determine role based on registration type and system state
        /// </summary>
        private async Task<string> DetermineRoleByRegistrationType(Modal.RegistrationType registrationType)
        {
            // Special case: If no users exist in system, first user gets super_admin
            if (registrationType == Modal.RegistrationType.FirstTimeRegistration)
            {
                return "super_admin";
            }

            return registrationType switch
            {
                Modal.RegistrationType.SuperAdminInvite => "admin",
                Modal.RegistrationType.AdminInvite => "staff",
                Modal.RegistrationType.PublicUserRegistration => "user",
                _ => "user"
            };
        }

        /// <summary>
        /// Check if user has admin privileges (admin or super_admin)
        /// </summary>
        private async Task<bool> IsUserAdmin(string username)
        {
            try
            {
                var user = await this.context.TblUsers.FirstOrDefaultAsync(x => (x.Username == username || x.Email == username) && x.Isactive == true);
                return user?.Role == "admin" || user?.Role == "super_admin";
            }
            catch (Exception ex)
            {
                logger?.LogWarning($"[IS-ADMIN] Error checking admin status: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Check if user is super admin
        /// </summary>
        private async Task<bool> IsUserSuperAdmin(string username)
        {
            try
            {
                var user = await this.context.TblUsers.FirstOrDefaultAsync(x => (x.Username == username || x.Email == username) && x.Isactive == true);
                return user?.Role == "super_admin";
            }
            catch (Exception ex)
            {
                logger?.LogWarning($"[IS-SUPER-ADMIN] Error checking super admin status: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Get all users with a specific role
        /// </summary>
        public async Task<List<UserModel>> GetUsersByRole(string role)
        {
            try
            {
                logger?.LogInformation($"[GET-USERS-ROLE] Fetching users with role: {role}");
                var users = await this.context.TblUsers
                    .Where(x => x.Role == role && x.Isactive == true)
                    .ToListAsync();
                
                logger?.LogInformation($"[GET-USERS-ROLE] Found {users.Count} users with role {role}");
                return this.mapper.Map<List<TblUser>, List<UserModel>>(users);
            }
            catch (Exception ex)
            {
                logger?.LogError($"[GET-USERS-ROLE] Error: {ex.Message}");
                return new List<UserModel>();
            }
        }

        /// <summary>
        /// Updated UpdateRole with hierarchical authorization checks
        /// Supports 10-level role hierarchy with granular authorization:
        /// - SUPER_ADMIN (Level 1): Can update any user's role to any role
        /// - ADMIN (Level 2): Can update users of Level 2 and below
        /// - MANAGER (Level 3): Can update users of Level 3 and below
        /// - SUPERVISOR/TEAM_LEAD/STAFF: Can only update lower-level users
        /// - Lower-level users: Cannot update roles
        /// </summary>
        public async Task<APIResponse> UpdateRole(string requestedByUsername, string targetUsername, string newRole)
        {
            APIResponse response = new APIResponse();
            logger?.LogInformation($"[UPDATE-ROLE-HIERARCHY] Request: {requestedByUsername} updating {targetUsername} to role {newRole}");
            
            try
            {
                // Validate inputs
                if (string.IsNullOrWhiteSpace(requestedByUsername) || string.IsNullOrWhiteSpace(targetUsername) || string.IsNullOrWhiteSpace(newRole))
                {
                    logger?.LogWarning($"[UPDATE-ROLE-HIERARCHY] Invalid parameters");
                    response.Result = "fail";
                    response.ErrorMessage = "Requester, target user, and new role are required";
                    return response;
                }

                // Get requester info (match by username or email)
                var requestedBy = await this.context.TblUsers
                    .FirstOrDefaultAsync(x => (x.Username == requestedByUsername || x.Email == requestedByUsername) && x.Isactive == true);
                
                if (requestedBy == null)
                {
                    logger?.LogWarning($"[UPDATE-ROLE-HIERARCHY] Requester not found: {requestedByUsername}");
                    response.Result = "fail";
                    response.ErrorMessage = "Requester not found or inactive";
                    return response;
                }

                // Get requester's role level
                var requesterRole = await this.context.TblRoles
                    .FirstOrDefaultAsync(x => x.Code == requestedBy.Role);
                
                if (requesterRole == null)
                {
                    logger?.LogWarning($"[UPDATE-ROLE-HIERARCHY] Requester's role definition not found: {requestedBy.Role}");
                    response.Result = "fail";
                    response.ErrorMessage = "Requester's role definition not found";
                    return response;
                }

                int requesterLevel = requesterRole.RoleLevel ?? 10;
                logger?.LogInformation($"[UPDATE-ROLE-HIERARCHY] Requester {requestedByUsername} has level {requesterLevel}");

                // Authorization check: Can requester update roles?
                // Only users with role level 1-5 (Super Admin to Team Lead) can update roles
                if (requesterLevel > 5)
                {
                    logger?.LogWarning($"[UPDATE-ROLE-HIERARCHY] Unauthorized: {requestedByUsername} (level {requesterLevel}) cannot update roles");
                    response.Result = "fail";
                    response.ErrorMessage = "You do not have permission to update user roles";
                    return response;
                }

                // Get target user (support lookup by username or email)
                var targetUser = await this.context.TblUsers
                    .FirstOrDefaultAsync(x => x.Username == targetUsername || x.Email == targetUsername);
                
                if (targetUser == null)
                {
                    logger?.LogWarning($"[UPDATE-ROLE-HIERARCHY] Target user not found: {targetUsername}");
                    response.Result = "fail";
                    response.ErrorMessage = "Target user not found";
                    return response;
                }

                // Get target user's current role level
                var targetRole = await this.context.TblRoles
                    .FirstOrDefaultAsync(x => x.Code == targetUser.Role);
                
                int targetLevel = targetRole?.RoleLevel ?? 10;
                logger?.LogInformation($"[UPDATE-ROLE-HIERARCHY] Target user {targetUsername} currently has level {targetLevel}");

                // Get new role definition
                var newRoleDefinition = await this.context.TblRoles
                    .FirstOrDefaultAsync(x => x.Code == newRole);
                
                if (newRoleDefinition == null)
                {
                    logger?.LogWarning($"[UPDATE-ROLE-HIERARCHY] Invalid new role: {newRole}");
                    response.Result = "fail";
                    response.ErrorMessage = $"Role '{newRole}' does not exist";
                    return response;
                }

                int newRoleLevel = newRoleDefinition.RoleLevel ?? 10;
                logger?.LogInformation($"[UPDATE-ROLE-HIERARCHY] New role {newRole} has level {newRoleLevel}");

                // Authorization check: Can requester update this target user?
                // 1. SUPER_ADMIN (level 1) can update anyone to any role
                // 2. Lower-level admins can only update users of their own level or lower
                // 3. Cannot update users of higher level than yourself
                // 4. Cannot assign roles higher than your own level

                if (requesterLevel != 1 && targetLevel < requesterLevel)
                {
                    // Trying to update someone with higher privilege
                    logger?.LogWarning($"[UPDATE-ROLE-HIERARCHY] Unauthorized: {requestedByUsername} (level {requesterLevel}) cannot update {targetUsername} (level {targetLevel})");
                    response.Result = "fail";
                    response.ErrorMessage = "You cannot update users with higher privilege level than yourself";
                    return response;
                }

                if (requesterLevel != 1 && newRoleLevel < requesterLevel)
                {
                    // Trying to assign a role higher than their own
                    logger?.LogWarning($"[UPDATE-ROLE-HIERARCHY] Unauthorized: {requestedByUsername} (level {requesterLevel}) cannot assign role with level {newRoleLevel}");
                    response.Result = "fail";
                    response.ErrorMessage = $"You cannot assign roles with privilege level higher than your own (Level {newRoleLevel} > Level {requesterLevel})";
                    return response;
                }

                // All authorizations passed - update role
                string oldRole = targetUser.Role ?? "unknown";
                targetUser.Role = newRole;
                targetUser.UpdatedAt = DateTime.UtcNow;
                await this.context.SaveChangesAsync();

                logger?.LogInformation($"[UPDATE-ROLE-HIERARCHY] Success: {targetUsername} role updated from {oldRole} (level {targetLevel}) to {newRole} (level {newRoleLevel}) by {requestedByUsername} (level {requesterLevel})");
                response.Result = "pass";
                response.ErrorMessage = $"User role updated from '{oldRole}' to '{newRole}' successfully";
                return response;
            }
            catch (Exception ex)
            {
                logger?.LogError($"[UPDATE-ROLE-HIERARCHY] Exception: {ex.Message}\nStackTrace: {ex.StackTrace}");
                response.Result = "fail";
                response.ErrorMessage = $"Error updating role: {ex.Message}";
                return response;
            }
        }

        /// <summary>
        /// Map/assign a company code to the authenticated user.
        /// This enables users to associate themselves with a company for creating products, customers, invoices, etc.
        /// Authorization: Any authenticated user can call this for their own account
        /// </summary>
        public async Task<APIResponse> MapCompanyCode(string requesterUsername, string targetUsername, string companyCode)
        {
            APIResponse response = new APIResponse();
            logger?.LogInformation($"[MAP-COMPANY-CODE] Request: {requesterUsername} mapping target {targetUsername} to company {companyCode}");
            
            try
            {
                // Validate inputs
                if (string.IsNullOrWhiteSpace(requesterUsername))
                {
                    logger?.LogWarning($"[MAP-COMPANY-CODE] Requester username is empty");
                    response.Result = "fail";
                    response.ErrorMessage = "Username is required";
                    return response;
                }

                if (string.IsNullOrWhiteSpace(companyCode))
                {
                    logger?.LogWarning($"[MAP-COMPANY-CODE] Company code is empty");
                    response.Result = "fail";
                    response.ErrorMessage = "Company code is required";
                    return response;
                }
                // Determine target user (defaults to requester if not provided)
                var effectiveTarget = string.IsNullOrWhiteSpace(targetUsername) ? requesterUsername : targetUsername;

                // If requester is not the target, ensure requester is super_admin
                if (!string.Equals(requesterUsername, effectiveTarget, StringComparison.OrdinalIgnoreCase))
                {
                    var requester = await this.context.TblUsers.FirstOrDefaultAsync(x => (x.Username == requesterUsername || x.Email == requesterUsername) && x.Isactive == true);
                    if (requester == null)
                    {
                        logger?.LogWarning($"[MAP-COMPANY-CODE] Requester not found: {requesterUsername}");
                        response.Result = "fail";
                        response.ErrorMessage = "Requester not found or inactive";
                        return response;
                    }

                    // Check role for super_admin
                    if (!string.Equals(requester.Role, "super_admin", StringComparison.OrdinalIgnoreCase))
                    {
                        logger?.LogWarning($"[MAP-COMPANY-CODE] Unauthorized: {requesterUsername} attempted to map other user's company");
                        response.Result = "fail";
                        response.ErrorMessage = "Only super_admin can map company for other users";
                        return response;
                    }
                }

                // Get target user
                var user = await this.context.TblUsers
                    .FirstOrDefaultAsync(x => (x.Username == effectiveTarget || x.Email == effectiveTarget) && x.Isactive == true);
                
                if (user == null)
                {
                    logger?.LogWarning($"[MAP-COMPANY-CODE] Target user not found: {effectiveTarget}");
                    response.Result = "fail";
                    response.ErrorMessage = "Target user not found or inactive";
                    return response;
                }

                // Validate company exists
                var company = await this.context.TblCompaniesImproved
                    .FirstOrDefaultAsync(x => x.CompanyId == companyCode);
                
                if (company == null)
                {
                    logger?.LogWarning($"[MAP-COMPANY-CODE] Company not found: {companyCode}");
                    response.Result = "fail";
                    response.ErrorMessage = $"Company with code '{companyCode}' does not exist";
                    return response;
                }

                // Update user's company mapping
                string previousCompanyId = user.CompanyId ?? "None";
                user.CompanyId = companyCode;
                user.UpdatedAt = DateTime.UtcNow;
                await this.context.SaveChangesAsync();

                logger?.LogInformation($"[MAP-COMPANY-CODE] Success: User {effectiveTarget} mapped from company {previousCompanyId} to {companyCode}");
                response.Result = "pass";
                response.ErrorMessage = $"User successfully mapped to company '{company.Name}' (Code: {companyCode})";
                response.responseCode = 200;
                response.Data = new { companyCode = companyCode, companyName = company.Name };
                return response;
            }
            catch (Exception ex)
            {
                logger?.LogError($"[MAP-COMPANY-CODE] Exception: {ex.Message}\nStackTrace: {ex.StackTrace}");
                response.Result = "fail";
                response.ErrorMessage = $"Error mapping company code: {ex.Message}";
                return response;
            }
        }

        /// <summary>
        /// Logout user - sends logout confirmation email
        /// </summary>
        public async Task<APIResponse> Logout(string username)
        {
            APIResponse response = new APIResponse();
            logger?.LogInformation($"[LOGOUT] Logout request for username: {username}");
            
            try
            {
                if (string.IsNullOrWhiteSpace(username))
                {
                    logger?.LogWarning($"[LOGOUT] Username is empty");
                    response.Result = "fail";
                    response.ErrorMessage = "Username is required";
                    return response;
                }

                // Get user by username or email
                var user = await this.context.TblUsers.FirstOrDefaultAsync(x => x.Username == username || x.Email == username);
                if (user == null)
                {
                    logger?.LogWarning($"[LOGOUT] User not found for username: {username}");
                    response.Result = "fail";
                    response.ErrorMessage = "User not found";
                    return response;
                }

                logger?.LogInformation($"[LOGOUT] User found: {user.Email}");

                // Send logout confirmation email
                try
                {
                    logger?.LogInformation($"[LOGOUT] Sending logout confirmation email to {user.Email}");
                    await SendConfirmationEmail(user.Email, user.Name ?? string.Empty, "logout_successful");
                    logger?.LogInformation($"[LOGOUT] Logout confirmation email sent successfully");
                }
                catch (Exception emailEx)
                {
                    logger?.LogWarning($"[LOGOUT] Failed to send logout confirmation email: {emailEx.Message}");
                    // Don't fail logout if email fails
                }

                logger?.LogInformation($"[LOGOUT] Logout successful for user: {username}");
                response.Result = "pass";
                response.ErrorMessage = "Logout successful";
                return response;
            }
            catch (Exception ex)
            {
                logger?.LogError($"[LOGOUT] Exception: {ex.Message}\nStackTrace: {ex.StackTrace}");
                response.Result = "fail";
                response.ErrorMessage = $"Logout failed: {ex.Message}";
                return response;
            }
        }
    }
}
