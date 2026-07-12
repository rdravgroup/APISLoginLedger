using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace store_app_apis.Helper
{
    /// <summary>
    /// Base controller providing tenant-resolution helpers.
    /// Inherit this instead of ControllerBase on every tenant-scoped controller.
    /// Eliminates the 4-line boilerplate repeated in every action method.
    /// </summary>
    public abstract class TenantBaseController : ControllerBase
    {
        /// <summary>CompanyId extracted from the caller's JWT claim.</summary>
        protected string TokenCompanyId =>
            User.FindFirst("CompanyId")?.Value ?? string.Empty;

        /// <summary>Role extracted from the caller's JWT claim.</summary>
        protected string UserRole =>
            User.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty;

        /// <summary>Username/email of the authenticated caller.</summary>
        protected string CallerUserId =>
            User.FindFirst(ClaimTypes.Name)?.Value ?? string.Empty;

        /// <summary>True when the caller has the super_admin role.</summary>
        protected bool IsSuperAdmin =>
            string.Equals(UserRole, "super_admin", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Returns the effective company ID for read operations.
        ///   - super_admin: uses <paramref name="requestedCompanyId"/> when provided,
        ///     otherwise falls back to TokenCompanyId.
        ///   - All other roles: always uses TokenCompanyId regardless of the requested param.
        /// </summary>
        protected string EffectiveCompanyId(string? requestedCompanyId) =>
            IsSuperAdmin && !string.IsNullOrWhiteSpace(requestedCompanyId)
                ? requestedCompanyId
                : TokenCompanyId;

        /// <summary>
        /// Guard for write operations (POST/PUT/DELETE).
        /// super_admin MUST supply an explicit company; returns a failure ResponseType when they don't.
        /// Non-super users always use their own company — this check passes through for them.
        /// Returns null when the caller is allowed to proceed.
        /// </summary>
        protected ResponseType? GuardWrite(string? requestedCompanyId)
        {
            if (IsSuperAdmin && string.IsNullOrWhiteSpace(requestedCompanyId))
            {
                return new ResponseType
                {
                    Result = ResponseConstants.Failure,
                    Message = "super_admin must select a company before performing this action."
                };
            }
            return null;
        }

        /// <summary>
        /// Same guard returning IActionResult (BadRequest) for actions that return IActionResult.
        /// Returns null when the caller is allowed to proceed.
        /// </summary>
        protected IActionResult? GuardWriteAction(string? requestedCompanyId)
        {
            if (IsSuperAdmin && string.IsNullOrWhiteSpace(requestedCompanyId))
            {
                return BadRequest(new
                {
                    result = ResponseConstants.Failure,
                    message = "super_admin must select a company before performing this action."
                });
            }
            return null;
        }
    }
}
