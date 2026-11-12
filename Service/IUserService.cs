using store_app_apis.Helper;
using store_app_apis.Modal;
using store_app_apis.Repos.Models;

namespace store_app_apis.Service
{
    public interface IUserService
    {
        // ==================== REGISTRATION & OTP-BASED LOGIN ====================
        Task<APIResponse> UserInitialRegistration(Modal.UserInitialRegister userRegister);
        Task<APIResponse> ConfirmRegister(string email, string otptext);
        Task<APIResponse> RequestLoginOtp(string email, string ipAddress = "");
        Task<APIResponse> ResendRegistrationOtp(string email);
        Task<TokenResponse?> VerifyLoginOtp(string email, string otptext);

        // ==================== PASSWORD MANAGEMENT ====================
        /// <summary>
        /// Create password for authenticated user (after OTP login)
        /// User must be authenticated via JWT token
        /// </summary>
        Task<APIResponse> CreatePassword(string username, string newPassword);

        /// <summary>
        /// Request OTP for forgot password - user provides email
        /// Used when user forgot their password
        /// </summary>
        Task<APIResponse> RequestForgotPasswordOtp(string email);

        /// <summary>
        /// Reset password using OTP sent to email/username
        /// User provides email or username, OTP, and new password
        /// </summary>
        Task<APIResponse> ResetPasswordWithOtp(string emailOrUsername, string otp, string newPassword);

        /// <summary>
        /// Reset password using old password (authenticated user)
        /// User must know their current password
        /// Uses email or username as the identifier for the user
        /// </summary>
        Task<APIResponse> ResetPasswordWithOldPassword(string emailOrUsername, string oldPassword, string newPassword);

        /// <summary>
        /// Login with username or email and password (after password is set)
        /// Identifier may be either an email address or a username
        /// </summary>
        Task<TokenResponse?> LoginWithPassword(string identifier, string password);
        Task<APIResponse> CreateManagedUser(string requestedByUsername, CreateManagedUserRequest request, string? clientIp, string applicationUrl);
        Task<List<TblRole>> GetAssignableRoles(string username);
        Task<APIResponse> UpdateManagedUser(string requestedByUsername, UpdateManagedUserRequest request);

        Task<APIResponse> UpdateStatus(string username, bool userstatus);
		
        // ==================== PROFILE MANAGEMENT ====================
        /// <summary>
        /// Update user profile (Name, Phone, Address only)
        /// Email CANNOT be changed - it's the login identifier
        /// requestedByUsername: The user making the request (for authorization)
        /// targetUsername: The user whose profile will be updated
        /// Authorization is based on role hierarchy
        /// </summary>
        Task<APIResponse> UpdateProfile(string requestedByUsername, string targetUsername, string? name, string? phone, string? address, string? newUsername = null);
        Task<APIResponse> UpdateRole(string requestedByUsername, string targetUsername, string newRole);
        
        /// <summary>
        /// Map/assign a company code to the authenticated user.
        /// This enables users to associate themselves with a company for creating products, customers, invoices, etc.
        /// Authorization: Any authenticated user can call this for their own account
        /// </summary>
        // requesterUsername: the user making the request; targetUsername: the user to map (may be same as requester)
        Task<APIResponse> MapCompanyCode(string requesterUsername, string targetUsername, string companyCode);
        
        /// <summary>
        /// Get all users - filtered based on the requesting user's role and hierarchy level
        /// currentUsername: The authenticated user requesting the list
        /// Returns only users the requester is authorized to see
        /// </summary>
        Task<List<UserModel>> Getall(string? currentUsername = null);
        Task<UserModel> Getbycode(string code);
        
        /// <summary>
        /// Get all users with enhanced details including company information
        /// Filtered based on requesting user's role
        /// </summary>
        Task<List<UserDetailedDTO>> GetallDetailed(string? currentUsername = null);
        
        /// <summary>
        /// Get single user by username/email with enhanced details including company information
        /// </summary>
        Task<UserDetailedDTO?> GetbycodeDetailed(string code);
        
        // ==================== SUPER ADMIN ROLE MANAGEMENT ====================
        /// <summary>
        /// Get all users with a specific role (admin, staff, user, etc)
        /// </summary>
        Task<List<UserModel>> GetUsersByRole(string role);

        // ==================== UTILITY METHODS ====================
        Task<TblUser?> GetUserByEmail(string email);
        Task<TblUser?> RegisterGoogleUser(UserRegister userRegister, string googleId);
    }
}
