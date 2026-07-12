using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using store_app_apis.Container;
using store_app_apis.Modal;
using System.Security.Claims;

namespace store_app_apis.Controllers;

[ApiController]
[Route("api/[controller]")]
public class VoucherController : ControllerBase
{
    private readonly IVoucherService _svc;
    private readonly ILogger<VoucherController> _log;

    public VoucherController(IVoucherService svc, ILogger<VoucherController> log)
    { _svc=svc; _log=log; }

    string CurrentUser => User.FindFirst(ClaimTypes.Email)?.Value
                       ?? User.Identity?.Name ?? "unknown";
    string ClientIp    => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    // ── Payment Config ───────────────────────────────────────────
    [HttpGet("config")]
    [AllowAnonymous]
    public async Task<IActionResult> GetConfig()
    {
        try   { return Ok(new { result="pass", data=await _svc.GetPaymentConfig() }); }
        catch (Exception ex) { return BadRequest(new { result="fail", errorMessage=ex.Message }); }
    }

    [HttpPost("config")]
    [Authorize(Roles="super_admin")]
    public async Task<IActionResult> UpdateConfig([FromBody] UpdateConfigRequest req)
    {
        _log.LogInformation("[CFG-CTRL] Update {Key}={Val} by {User}",
            req.ConfigKey, req.ConfigValue, CurrentUser);
        try   { return Ok(new { result="pass", data=await _svc.UpdateConfig(req, CurrentUser) }); }
        catch (Exception ex) { return BadRequest(new { result="fail", errorMessage=ex.Message }); }
    }

    // ── Voucher CRUD ─────────────────────────────────────────────
    [HttpGet("list")]
    [Authorize(Roles="admin,super_admin")]
    public async Task<IActionResult> ListVouchers([FromQuery] bool includeDisabled=false)
    {
        try   { return Ok(new { result="pass", data=await _svc.ListVouchers(includeDisabled) }); }
        catch (Exception ex) { return BadRequest(new { result="fail", errorMessage=ex.Message }); }
    }

    [HttpGet("{id:long}")]
    [Authorize(Roles="admin,super_admin")]
    public async Task<IActionResult> GetVoucher([FromRoute] long id)
    {
        try
        {
            var v = await _svc.GetVoucher(id);
            return v == null
                ? NotFound(new { result="fail", errorMessage="Voucher not found" })
                : Ok(new { result="pass", data=v });
        }
        catch (Exception ex) { return BadRequest(new { result="fail", errorMessage=ex.Message }); }
    }

    [HttpPost("create")]
    [Authorize(Roles="admin,super_admin")]
    public async Task<IActionResult> CreateVoucher([FromBody] CreateVoucherRequest req)
    {
        _log.LogInformation("[VOUCHER-CTRL] Create {Code} by {User}", req.VoucherCode, CurrentUser);
        try   { return Ok(new { result="pass", data=await _svc.CreateVoucher(req, CurrentUser) }); }
        catch (Exception ex) { return BadRequest(new { result="fail", errorMessage=ex.Message }); }
    }

    [HttpPut("update")]
    [Authorize(Roles="admin,super_admin")]
    public async Task<IActionResult> UpdateVoucher([FromBody] UpdateVoucherRequest req)
    {
        _log.LogInformation("[VOUCHER-CTRL] Update {Id} by {User}", req.VoucherId, CurrentUser);
        try   { return Ok(new { result="pass", data=await _svc.UpdateVoucher(req, CurrentUser) }); }
        catch (Exception ex) { return BadRequest(new { result="fail", errorMessage=ex.Message }); }
    }

    [HttpDelete("{id:long}")]
    [Authorize(Roles="admin,super_admin")]
    public async Task<IActionResult> DeleteVoucher([FromRoute] long id)
    {
        _log.LogInformation("[VOUCHER-CTRL] Delete {Id} by {User}", id, CurrentUser);
        try
        {
            var ok = await _svc.DeleteVoucher(id, CurrentUser);
            return ok
                ? Ok(new { result="pass", errorMessage="Voucher disabled successfully" })
                : NotFound(new { result="fail", errorMessage="Voucher not found" });
        }
        catch (Exception ex) { return BadRequest(new { result="fail", errorMessage=ex.Message }); }
    }

    // ── Activation Flow ──────────────────────────────────────────
    [HttpGet("activation-mode/{companyId}")]
    [Authorize]
    public async Task<IActionResult> GetActivationMode([FromRoute] string companyId)
    {
        try   { return Ok(new { result="pass", data=await _svc.GetActivationMode(companyId) }); }
        catch (Exception ex) { return BadRequest(new { result="fail", errorMessage=ex.Message }); }
    }

    [HttpPost("validate")]
    [Authorize]
    public async Task<IActionResult> ValidateVoucher([FromBody] ValidateVoucherRequest req)
    {
        _log.LogInformation("[VOUCHER-CTRL] Validate {Code} for {Company}", req.VoucherCode, req.CompanyId);
        try   { return Ok(new { result="pass", data=await _svc.ValidateVoucher(req) }); }
        catch (Exception ex) { return BadRequest(new { result="fail", errorMessage=ex.Message }); }
    }

    [HttpPost("apply")]
    [Authorize]
    public async Task<IActionResult> ApplyVoucher([FromBody] ApplyVoucherRequest req)
    {
        _log.LogInformation("[VOUCHER-CTRL] Apply {Code} for {Company} by {User}",
            req.VoucherCode, req.CompanyId, CurrentUser);
        try
        {
            var result = await _svc.ApplyVoucher(req, CurrentUser, ClientIp);
            return result.Success
                ? Ok(new { result="pass", data=result })
                : BadRequest(new { result="fail", errorMessage=result.Message, data=result });
        }
        catch (Exception ex) { return BadRequest(new { result="fail", errorMessage=ex.Message }); }
    }
}
