using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using store_app_apis.Modal;
using store_app_apis.Service;

namespace store_app_apis.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class StayUpdatedController : ControllerBase
    {
        private readonly IStayUpdatedService _service;
        private readonly ILogger<StayUpdatedController> _logger;

        public StayUpdatedController(IStayUpdatedService service, ILogger<StayUpdatedController> logger)
        {
            _service = service;
            _logger = logger;
        }

        [HttpPost("subscribe")]
        [AllowAnonymous]
        public async Task<IActionResult> Subscribe([FromBody] StayUpdatedRequest request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            // Prefer X-Forwarded-For header when behind proxies
            var forwarded = Request.Headers["X-Forwarded-For"].FirstOrDefault();
            var ip = !string.IsNullOrWhiteSpace(forwarded) ? forwarded : HttpContext.Connection.RemoteIpAddress?.ToString();

            var email = (request.Email ?? string.Empty).Trim();

            // Basic additional validations requested by user
            if (email.Contains(','))
                return BadRequest(new { message = "Email contains invalid characters" });

            if (email.Length > 33)
                return BadRequest(new { message = "Email must not exceed 33 characters" });

            if (!IsValidEmailFormat(email))
                return BadRequest(new { message = "Email format is invalid" });

            if (!string.IsNullOrWhiteSpace(request.FirstName) && request.FirstName.Length > 50)
                return BadRequest(new { message = "Name must not exceed 50 characters" });

            // Check duplicate and return message if already subscribed
            var already = await _service.IsSubscribedAsync(email);
            if (already)
            {
                return Ok(new { message = "Already subscribed" });
            }

            await _service.SubscribeAsync(email, ip, request.FirstName);
            return Ok(new { message = "Subscription received. A confirmation email has been sent." });
        }

        private static bool IsValidEmailFormat(string email)
        {
            try
            {
                var _ = new System.Net.Mail.MailAddress(email);
                return true;
            }
            catch
            {
                return false;
            }
        }

        [HttpGet("unsubscribe")]
        [AllowAnonymous]
        public async Task<IActionResult> Unsubscribe([FromQuery] string email)
        {
            if (string.IsNullOrWhiteSpace(email))
                return BadRequest(new { message = "Email is required" });

            var ok = await _service.UnsubscribeAsync(email);
            if (ok)
                return Ok(new { message = "You have been unsubscribed." });

            return NotFound(new { message = "Email not found" });
        }

        [HttpGet]
        [Authorize] // protect this endpoint by default
        public async Task<IActionResult> List()
        {
            var list = await _service.GetAllAsync();
            return Ok(list);
        }

        [HttpGet("broadcasts")]
        [Authorize]
        public async Task<IActionResult> GetBroadcasts()
        {
            var list = await _service.GetBroadcastsAsync();
            return Ok(list);
        }

        [HttpPost("broadcast")]
        [Authorize] // only authorized users should broadcast
        public async Task<IActionResult> Broadcast([FromBody] BroadcastRequest request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            await _service.SendBroadcastAsync(request.Subject, request.Body);
            return Ok(new { message = "Broadcast sent to subscribers (or queued)." });
        }
    }
}
