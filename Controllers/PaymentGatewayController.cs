using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using store_app_apis.Modal;
using store_app_apis.Repos;
using System.Linq;

namespace store_app_apis.Controllers;

[ApiController]
[Route("api/Payment/gateways")]
public class PaymentGatewayController : ControllerBase
{
    private readonly StoreAppContext _db;
    private readonly ILogger<PaymentGatewayController> _log;

    public PaymentGatewayController(StoreAppContext db, ILogger<PaymentGatewayController> log)
    {
        _db = db;
        _log = log;
    }

    // Public: frontend may query which gateways are enabled
    [HttpGet]
    [AllowAnonymous]
    public IActionResult GetGateways()
    {
        var list = _db.TblPaymentGateways
            .Select(g => new PaymentGatewayDto {
                RecId = g.Rec_Id,
                GatewayName = g.GatewayName,
                DisplayName = g.DisplayName,
                IsEnabled = g.IsEnabled
            })
            .ToList();
        return Ok(new { result = "pass", data = list });
    }

    // Admin: toggle a gateway on/off
    [HttpPut("{id}")]
    [Authorize(Roles = "admin,super_admin")]
    public async Task<IActionResult> UpdateGateway([FromRoute] int id, [FromBody] UpdatePaymentGatewayRequest req)
    {
        try
        {
            var gw = await _db.TblPaymentGateways.FindAsync(id);
            if (gw == null) return NotFound(new { result = "fail", errorMessage = "Gateway not found" });
            gw.IsEnabled = req.IsEnabled;
            _db.TblPaymentGateways.Update(gw);
            await _db.SaveChangesAsync();
            return Ok(new { result = "pass", data = new { gw.Rec_Id, gw.GatewayName, gw.DisplayName, gw.IsEnabled } });
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "[PAY-GW] update error");
            return BadRequest(new { result = "fail", errorMessage = ex.Message });
        }
    }
}
