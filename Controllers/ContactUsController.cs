using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using store_app_apis.Modal;
using store_app_apis.Service;

namespace store_app_apis.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ContactUsController : ControllerBase
    {
        private readonly IContactUsService _service;
        private readonly ILogger<ContactUsController> _logger;

        public ContactUsController(IContactUsService service, ILogger<ContactUsController> logger)
        {
            _service = service;
            _logger = logger;
        }

        [HttpPost("create")]
        [AllowAnonymous]
        public async Task<IActionResult> Create([FromBody] ContactUsRequest request)
        {
            if (!ModelState.IsValid) return BadRequest(new Helper.APIResponse { Result = "fail", ErrorMessage = "Invalid request" });
            var forwarded = Request.Headers["X-Forwarded-For"].FirstOrDefault();
            var ip = !string.IsNullOrWhiteSpace(forwarded) ? forwarded : HttpContext.Connection.RemoteIpAddress?.ToString();

            var resp = await _service.CreateContactAsync(request, ip ?? string.Empty);
            if (resp.Result == "pass") return Ok(resp);
            return BadRequest(resp);
        }

        [HttpGet("list")]
        [Authorize(Roles = "admin,super_admin")]
        public async Task<IActionResult> List()
        {
            var list = await _service.ListContactsAsync();
            return Ok(list);
        }

        [HttpPost("reply")]
        [Authorize(Roles = "admin,super_admin")]
        public async Task<IActionResult> Reply([FromBody] ReplyContactRequest request)
        {
            if (!ModelState.IsValid) return BadRequest(new Helper.APIResponse { Result = "fail", ErrorMessage = "Invalid request" });

            var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? string.Empty;
            var by = User.Identity?.Name ?? "system";
            var resp = await _service.ReplyContactAsync(request.RecId, request.Message, by, ip);
            if (resp.Result == "pass") return Ok(resp);
            return BadRequest(resp);
        }
    }
}
