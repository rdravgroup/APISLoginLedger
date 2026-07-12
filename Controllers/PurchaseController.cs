using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using store_app_apis.Helper;
using store_app_apis.Modal;
using store_app_apis.Service;
using System;
using System.Security.Claims;
using System.Threading.Tasks;

namespace store_app_apis.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class PurchaseController : ControllerBase
    {
        private readonly IPurchaseService _svc;
        private readonly ILogger<PurchaseController> _logger;

        public PurchaseController(IPurchaseService svc, ILogger<PurchaseController> logger)
        {
            _svc    = svc;
            _logger = logger;
        }

        private string UserId  => User.FindFirstValue("UserId")   ?? User.FindFirstValue(ClaimTypes.Name) ?? "unknown";
        private string UserIp  => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        // ── Vendor ────────────────────────────────────────────────────────────
        [HttpGet("vendors")]
        public async Task<IActionResult> GetVendors(
            [FromQuery] string companyId,
            [FromQuery] string? filter     = null,
            [FromQuery] bool   activeOnly  = true)
        {
            if (string.IsNullOrWhiteSpace(companyId))
                return BadRequest(new APIResponse { Result = "fail", ErrorMessage = "companyId required" });
            try   { return Ok(await _svc.GetVendors(companyId, filter, activeOnly)); }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE-CTRL] GetVendors: {ex.Message}");
                return StatusCode(500, new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        [HttpGet("vendors/{vendorId}")]
        public async Task<IActionResult> GetVendorById(string vendorId, [FromQuery] string companyId)
        {
            try   { return Ok(await _svc.GetVendorById(vendorId, companyId)); }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE-CTRL] GetVendorById: {ex.Message}");
                return StatusCode(500, new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        [HttpPost("vendors")]
        public async Task<IActionResult> CreateVendor([FromBody] VendorDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(new APIResponse { Result = "fail", ErrorMessage = "Invalid request" });
            try   { return Ok(await _svc.CreateVendor(dto, UserId, UserIp)); }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE-CTRL] CreateVendor: {ex.Message}");
                return StatusCode(500, new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        [HttpPut("vendors")]
        public async Task<IActionResult> UpdateVendor([FromBody] VendorDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.VendorId))
                return BadRequest(new APIResponse { Result = "fail", ErrorMessage = "VendorId required" });
            try   { return Ok(await _svc.UpdateVendor(dto, UserId, UserIp)); }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE-CTRL] UpdateVendor: {ex.Message}");
                return StatusCode(500, new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        [HttpDelete("vendors/{vendorId}")]
        public async Task<IActionResult> DeleteVendor(string vendorId, [FromQuery] string companyId)
        {
            try   { return Ok(await _svc.DeleteVendor(vendorId, companyId)); }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE-CTRL] DeleteVendor: {ex.Message}");
                return StatusCode(500, new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        [HttpGet("vendors/{vendorId}/ledger")]
        public async Task<IActionResult> GetVendorLedger(string vendorId, [FromQuery] string companyId)
        {
            try   { return Ok(await _svc.GetVendorLedger(vendorId, companyId)); }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE-CTRL] GetVendorLedger: {ex.Message}");
                return StatusCode(500, new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        // ── Purchase Order ────────────────────────────────────────────────────
        [HttpGet("orders")]
        public async Task<IActionResult> GetPurchaseOrders(
            [FromQuery] string  companyId,
            [FromQuery] string? vendorId = null,
            [FromQuery] string? status   = null)
        {
            try   { return Ok(await _svc.GetPurchaseOrders(companyId, vendorId, status)); }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE-CTRL] GetPurchaseOrders: {ex.Message}");
                return StatusCode(500, new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        [HttpGet("orders/{poNumber}")]
        public async Task<IActionResult> GetPurchaseOrderById(string poNumber, [FromQuery] string companyId)
        {
            try   { return Ok(await _svc.GetPurchaseOrderById(poNumber, companyId)); }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE-CTRL] GetPurchaseOrderById: {ex.Message}");
                return StatusCode(500, new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        [HttpPost("orders")]
        public async Task<IActionResult> CreatePurchaseOrder([FromBody] PurchaseOrderDto dto)
        {
            try   { return Ok(await _svc.CreatePurchaseOrder(dto, UserId, UserIp)); }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE-CTRL] CreatePurchaseOrder: {ex.Message}");
                return StatusCode(500, new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        [HttpPut("orders")]
        public async Task<IActionResult> UpdatePurchaseOrder([FromBody] PurchaseOrderDto dto)
        {
            try   { return Ok(await _svc.UpdatePurchaseOrder(dto, UserId, UserIp)); }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE-CTRL] UpdatePurchaseOrder: {ex.Message}");
                return StatusCode(500, new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        [HttpPatch("orders/{poNumber}/cancel")]
        public async Task<IActionResult> CancelPurchaseOrder(string poNumber, [FromQuery] string companyId)
        {
            try   { return Ok(await _svc.CancelPurchaseOrder(poNumber, companyId, UserId)); }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE-CTRL] CancelPurchaseOrder: {ex.Message}");
                return StatusCode(500, new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        // ── Purchase Invoice ──────────────────────────────────────────────────
        [HttpGet("invoices")]
        public async Task<IActionResult> GetPurchaseInvoices(
            [FromQuery] string  companyId,
            [FromQuery] string? vendorId = null,
            [FromQuery] string? status   = null)
        {
            try   { return Ok(await _svc.GetPurchaseInvoices(companyId, vendorId, status)); }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE-CTRL] GetPurchaseInvoices: {ex.Message}");
                return StatusCode(500, new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        [HttpGet("invoices/{piNumber}")]
        public async Task<IActionResult> GetPurchaseInvoiceById(string piNumber, [FromQuery] string companyId)
        {
            try   { return Ok(await _svc.GetPurchaseInvoiceById(piNumber, companyId)); }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE-CTRL] GetPurchaseInvoiceById: {ex.Message}");
                return StatusCode(500, new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        [HttpPost("invoices")]
        public async Task<IActionResult> CreatePurchaseInvoice([FromBody] PurchaseInvoiceDto dto)
        {
            try   { return Ok(await _svc.CreatePurchaseInvoice(dto, UserId, UserIp)); }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE-CTRL] CreatePurchaseInvoice: {ex.Message}");
                return StatusCode(500, new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        [HttpPut("invoices")]
        public async Task<IActionResult> UpdatePurchaseInvoice([FromBody] PurchaseInvoiceDto dto)
        {
            try   { return Ok(await _svc.UpdatePurchaseInvoice(dto, UserId, UserIp)); }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE-CTRL] UpdatePurchaseInvoice: {ex.Message}");
                return StatusCode(500, new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        [HttpPatch("invoices/{piNumber}/cancel")]
        public async Task<IActionResult> CancelPurchaseInvoice(string piNumber, [FromQuery] string companyId)
        {
            try   { return Ok(await _svc.CancelPurchaseInvoice(piNumber, companyId, UserId)); }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE-CTRL] CancelPurchaseInvoice: {ex.Message}");
                return StatusCode(500, new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        // ── Purchase Payment ──────────────────────────────────────────────────
        [HttpGet("payments")]
        public async Task<IActionResult> GetPurchasePayments(
            [FromQuery] string  companyId,
            [FromQuery] string? vendorId = null)
        {
            try   { return Ok(await _svc.GetPurchasePayments(companyId, vendorId)); }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE-CTRL] GetPurchasePayments: {ex.Message}");
                return StatusCode(500, new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        [HttpPost("payments")]
        public async Task<IActionResult> CreatePurchasePayment([FromBody] PurchasePaymentDto dto)
        {
            try   { return Ok(await _svc.CreatePurchasePayment(dto, UserId, UserIp)); }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE-CTRL] CreatePurchasePayment: {ex.Message}");
                return StatusCode(500, new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        // ── Purchase Return ───────────────────────────────────────────────────
        [HttpGet("returns")]
        public async Task<IActionResult> GetPurchaseReturns(
            [FromQuery] string  companyId,
            [FromQuery] string? vendorId = null)
        {
            try   { return Ok(await _svc.GetPurchaseReturns(companyId, vendorId)); }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE-CTRL] GetPurchaseReturns: {ex.Message}");
                return StatusCode(500, new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }

        [HttpPost("returns")]
        public async Task<IActionResult> CreatePurchaseReturn([FromBody] PurchaseReturnDto dto)
        {
            try   { return Ok(await _svc.CreatePurchaseReturn(dto, UserId, UserIp)); }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE-CTRL] CreatePurchaseReturn: {ex.Message}");
                return StatusCode(500, new APIResponse { Result = "fail", ErrorMessage = ex.Message });
            }
        }
    }
}
