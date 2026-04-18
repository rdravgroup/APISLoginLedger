using Microsoft.AspNetCore.Authorization;

namespace store_app_apis.Helper
{
    /// <summary>
    /// Custom authorization requirement for conditional authorization
    /// </summary>
    public class ConditionalAuthorizationRequirement : IAuthorizationRequirement { }

    /// <summary>
    /// Custom authorization handler that can enable/disable authorization from configuration
    /// </summary>
    public class AuthorizationToggleHandler : AuthorizationHandler<ConditionalAuthorizationRequirement>
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<AuthorizationToggleHandler> _logger;

        public AuthorizationToggleHandler(IConfiguration configuration, ILogger<AuthorizationToggleHandler> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, ConditionalAuthorizationRequirement requirement)
        {
            try
            {
                var isAuthorizationEnabled = _configuration.GetValue<bool>("AuthorizationSettings:EnableAuthorization", true);

                _logger.LogInformation($"Authorization Check - Enabled: {isAuthorizationEnabled}, User Authenticated: {context.User.Identity?.IsAuthenticated}");

                if (!isAuthorizationEnabled)
                {
                    // Authorization is disabled, allow the request
                    _logger.LogWarning("⚠️  Authorization is DISABLED - Request allowed without authentication");
                    context.Succeed(requirement);
                }
                else
                {
                    // Authorization is enabled, check if user is authenticated
                    if (context.User.Identity?.IsAuthenticated == true)
                    {
                        _logger.LogInformation("✅ User authenticated and authorization enabled");
                        context.Succeed(requirement);
                    }
                    else
                    {
                        _logger.LogWarning("❌ User not authenticated and authorization is enabled");
                        context.Fail();
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error in AuthorizationToggleHandler: {ex.Message}");
                context.Fail();
            }

            return Task.CompletedTask;
        }
    }
}
