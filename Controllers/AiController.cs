using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using store_app_apis.Helper;
using store_app_apis.Modal;
using store_app_apis.Service;
using System.Security.Claims;

namespace store_app_apis.Controllers
{
    [Route("api/ai")]
    [ApiController]
    [Authorize]
    public class AiController : ControllerBase
    {
        private readonly IAiChatService _aiChatService;

        public AiController(IAiChatService aiChatService)
        {
            _aiChatService = aiChatService;
        }

        [HttpPost("chat")]
        public async Task<IActionResult> Chat([FromBody] AiChatRequest request, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(new APIResponse
                {
                    responseCode = 400,
                    Result = "fail",
                    ErrorMessage = "Message is required and must be 2000 characters or fewer."
                });
            }

            var role = (User.FindFirst(ClaimTypes.Role)?.Value ?? User.FindFirst("Role")?.Value ?? string.Empty)
                .ToLowerInvariant()
                .Replace("-", "_")
                .Replace(" ", "_");

            var context = new AiChatUserContext
            {
                TokenCompanyId = User.FindFirst("CompanyId")?.Value,
                RequestedCompanyId = request.CompanyId,
                UserId = User.FindFirst(ClaimTypes.Name)?.Value ?? User.FindFirst("email")?.Value ?? "system",
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "0.0.0.0",
                Role = role,
                IsSuperDuperAdmin = role == "super_duper_admin" || role == "superduper",
                IsSuperAdmin = role == "super_duper_admin" || role == "superduper" || role == "super_admin" || role == "superadmin"
            };

            var response = await _aiChatService.GetResponseAsync(request, context, cancellationToken);

            return Ok(new APIResponse
            {
                responseCode = 200,
                Result = "pass",
                Data = response
            });
        }
    }
}
