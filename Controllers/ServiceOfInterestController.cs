using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using store_app_apis.Modal;
using store_app_apis.Service;

namespace store_app_apis.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class ServiceOfInterestController : ControllerBase
    {
        private readonly IServiceOfInterestService _service;
        private readonly ILogger<ServiceOfInterestController> _logger;

        public ServiceOfInterestController(IServiceOfInterestService service, ILogger<ServiceOfInterestController> logger)
        {
            _service = service;
            _logger = logger;
        }

        [HttpPost("create")]
        [Authorize(Roles = "admin,super_admin")]
        public async Task<IActionResult> Create([FromBody] CreateServiceOfInterestRequest request)
        {
            if (!ModelState.IsValid) return BadRequest(new Helper.APIResponse { Result = "fail", ErrorMessage = "Invalid request" });

            var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "";
            var createdBy = User.Identity?.Name ?? "system";
            var resp = await _service.CreateServiceAsync(request, createdBy, ip);
            if (resp.Result == "pass") return Ok(resp);
            return BadRequest(resp);
        }

        [HttpPut("update")]
        [Authorize(Roles = "admin,super_admin")]
        public async Task<IActionResult> Update([FromBody] UpdateServiceOfInterestRequest request)
        {
            if (!ModelState.IsValid) return BadRequest(new Helper.APIResponse { Result = "fail", ErrorMessage = "Invalid request" });
            var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "";
            var updatedBy = User.Identity?.Name ?? "system";
            var resp = await _service.UpdateServiceAsync(request, updatedBy, ip);
            if (resp.Result == "pass") return Ok(resp);
            return BadRequest(resp);
        }

        [HttpDelete("{recId}")]
        [Authorize(Roles = "admin,super_admin")]
        public async Task<IActionResult> Delete([FromRoute] int recId)
        {
            var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "";
            var by = User.Identity?.Name ?? "system";
            var resp = await _service.DeleteServiceAsync(recId, by, ip);
            if (resp.Result == "pass") return Ok(resp);
            return BadRequest(resp);
        }

        [HttpPatch("status")]
        [Authorize(Roles = "admin,super_admin")]
        public async Task<IActionResult> ChangeStatus([FromBody] ChangeStatusRequest request)
        {
            if (!ModelState.IsValid) return BadRequest(new Helper.APIResponse { Result = "fail", ErrorMessage = "Invalid request" });
            var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "";
            var by = User.Identity?.Name ?? "system";
            var resp = await _service.ChangeStatusAsync(request.RecId, request.Status, by, ip);
            if (resp.Result == "pass") return Ok(resp);
            return BadRequest(resp);
        }

        [HttpGet("list")]
        [AllowAnonymous]
        public async Task<IActionResult> List([FromQuery] bool includeInactive = false)
        {
            var list = await _service.ListServicesAsync(includeInactive);
            return Ok(list);
        }
    }
}
