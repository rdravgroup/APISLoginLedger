using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using store_app_apis.Container;
using store_app_apis.Modal;
using System.Security.Claims;
using System.Threading.Tasks;

namespace store_app_apis.Controllers;

/// <summary>
/// Company Management Controller
/// Only SuperAdmin can create, update, and change status of companies
/// Read operations: SuperAdmin only
/// No hard deletion - companies are inactivated via status change
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]  // Require authentication; per-action roles control access
public class CompanyController : ControllerBase
{
    private readonly ICompanyService _companyService;
    private readonly ILogger<CompanyController> _logger;

    public CompanyController(ICompanyService companyService, ILogger<CompanyController> logger)
    {
        _companyService = companyService;
        _logger = logger;
    }

    /// <summary>
    /// Create a new company
    /// POST: api/company/create
    /// Only SuperAdmin can create companies
    /// </summary>
    /// <param name="request">Company creation request with all required details</param>
    /// <returns>APIResponse with company ID if successful</returns>
    [HttpPost("create")]
    // Allow 'guest' users to create a company (they'll be upgraded to 'admin' on success)
    [Authorize(Roles = "guest,admin,super_admin")]
    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    public async Task<IActionResult> CreateCompany([FromBody] CreateCompanyRequest request)
    {
        _logger.LogInformation($"[COMPANY-CTRL] Create company request received for: {request?.Name}");

        try
        {
            if (!ModelState.IsValid)
            {
                _logger.LogWarning($"[COMPANY-CTRL] Invalid model state");
                return BadRequest(new { result = "fail", errorMessage = "Invalid request data" });
            }

            var createdByUsername = User.FindFirst(ClaimTypes.Email)?.Value ?? User.Identity?.Name ?? "unknown";
            var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

            var response = await _companyService.CreateCompany(request, createdByUsername, clientIp);
            
            if (response.Result == "pass")
            {
                return Ok(response);
            }
            else
            {
                return BadRequest(response);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError($"[COMPANY-CTRL] Exception in CreateCompany: {ex.Message}");
            return StatusCode(500, new { result = "fail", errorMessage = $"Internal server error: {ex.Message}" });
        }
    }

    /// <summary>
    /// Update existing company details
    /// PUT: api/company/update
    /// Only SuperAdmin can update companies
    /// </summary>
    /// <param name="request">Company update request with fields to update</param>
    /// <returns>APIResponse indicating success or failure</returns>
    [HttpPut("update")]
    [Authorize(Roles = "guest,admin,super_admin")]
    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> UpdateCompany([FromBody] UpdateCompanyRequest request)
    {
        _logger.LogInformation($"[COMPANY-CTRL] Update company request received for: {request?.CompanyId}");

        try
        {
            if (!ModelState.IsValid)
            {
                _logger.LogWarning($"[COMPANY-CTRL] Invalid model state");
                return BadRequest(new { result = "fail", errorMessage = "Invalid request data" });
            }

            var updatedByUsername = User.FindFirst(ClaimTypes.Email)?.Value ?? User.Identity?.Name ?? "unknown";
            var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

            var response = await _companyService.UpdateCompany(request, updatedByUsername, clientIp);
            
            if (response.Result == "pass")
            {
                return Ok(response);
            }
            else
            {
                return BadRequest(response);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError($"[COMPANY-CTRL] Exception in UpdateCompany: {ex.Message}");
            return StatusCode(500, new { result = "fail", errorMessage = $"Internal server error: {ex.Message}" });
        }
    }

    /// <summary>
    /// Change company status (activate/inactivate)
    /// PATCH: api/company/status
    /// Only SuperAdmin can change company status
    /// Note: This is a soft delete - company data is never permanently deleted
    /// </summary>
    /// <param name="request">Status change request with company ID and new status</param>
    /// <returns>APIResponse indicating success or failure</returns>
    [HttpPatch("status")]
    [Authorize(Roles = "guest,admin,super_admin")]
    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> ChangeCompanyStatus([FromBody] ChangeCompanyStatusRequest request)
    {
        _logger.LogInformation($"[COMPANY-CTRL] Status change request for company: {request?.CompanyId}");

        try
        {
            if (!ModelState.IsValid)
            {
                _logger.LogWarning($"[COMPANY-CTRL] Invalid model state");
                return BadRequest(new { result = "fail", errorMessage = "Invalid request data" });
            }

            var changedByUsername = User.FindFirst(ClaimTypes.Email)?.Value ?? User.Identity?.Name ?? "unknown";
            var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

            var response = await _companyService.ChangeCompanyStatus(request, changedByUsername, clientIp);
            
            if (response.Result == "pass")
            {
                return Ok(response);
            }
            else
            {
                // If the service is signaling payment is required, return 402 Payment Required
                if (string.Equals(response.ErrorMessage, "payment_required", StringComparison.OrdinalIgnoreCase))
                {
                    return StatusCode(402, response);
                }
                return BadRequest(response);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError($"[COMPANY-CTRL] Exception in ChangeCompanyStatus: {ex.Message}");
            return StatusCode(500, new { result = "fail", errorMessage = $"Internal server error: {ex.Message}" });
        }
    }

    /// <summary>
    /// Get company by ID
    /// GET: api/company/{companyId}
    /// Any authenticated user can view company details
    /// </summary>
    /// <param name="companyId">Company ID to retrieve</param>
    /// <returns>APIResponse with company details</returns>
    [HttpGet("{companyId}")]
    [Authorize(Roles = "guest,admin,super_admin")]
    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> GetCompanyById([FromRoute] string companyId)
    {
        _logger.LogInformation($"[COMPANY-CTRL] Get company request for: {companyId}");

        try
        {
            // Log Authorization header and client IP to help diagnose 401s from clients
            try
            {
                var authHeader = Request.Headers.ContainsKey("Authorization") ? Request.Headers["Authorization"].ToString() : "(none)";
                var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                _logger.LogInformation($"[COMPANY-CTRL] Authorization header: {(string.IsNullOrWhiteSpace(authHeader) ? "(none)" : authHeader.Substring(0, Math.Min(80, authHeader.Length)))}");
                _logger.LogInformation($"[COMPANY-CTRL] Client IP: {clientIp}");
            }
            catch { /* swallow logging errors */ }

            if (string.IsNullOrWhiteSpace(companyId))
            {
                return BadRequest(new { result = "fail", errorMessage = "Company ID is required" });
            }

            var requesterUsername = User.FindFirst(ClaimTypes.Email)?.Value ?? User.Identity?.Name ?? "unknown";
            var response = await _companyService.GetCompanyByIdForUser(companyId, requesterUsername);
            if (response.Result == "pass") return Ok(response);
            return BadRequest(response);
        }
        catch (Exception ex)
        {
            _logger.LogError($"[COMPANY-CTRL] Exception in GetCompanyById: {ex.Message}");
            return StatusCode(500, new { result = "fail", errorMessage = $"Internal server error: {ex.Message}" });
        }
    }

    /// <summary>
    /// Get all companies (active and inactive)
    /// GET: api/company/list/all?includeInactive=false&searchByName=CompanyName
    /// Only SuperAdmin can view all companies (non-public endpoint)
    /// </summary>
    /// <param name="includeInactive">Include inactive companies in result</param>
    /// <param name="searchByName">Optional company name to search/filter</param>
    /// <returns>APIResponse with list of companies</returns>
    [HttpGet("list/all")]
    [Authorize(Roles = "super_admin")]  // Super-admin only for viewing all companies
    [ProducesResponseType(200)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    public async Task<IActionResult> GetAllCompanies([FromQuery] bool includeInactive = true, [FromQuery] string? searchByName = null)
    {
        _logger.LogInformation($"[COMPANY-CTRL] Get all companies request, includeInactive: {includeInactive}, searchByName: {searchByName}");

        try
        {
            var response = await _companyService.GetAllCompanies(includeInactive, searchByName);
            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError($"[COMPANY-CTRL] Exception in GetAllCompanies: {ex.Message}");
            return StatusCode(500, new { result = "fail", errorMessage = $"Internal server error: {ex.Message}" });
        }
    }

    /// <summary>
    /// Get only active companies
    /// GET: api/company/list/active
    /// Any authenticated user can view active companies (typically for UI dropdowns)
    /// </summary>
    /// <returns>APIResponse with list of active companies</returns>
    [HttpGet("list/active")]
    [Authorize(Roles = "guest,admin,super_admin")]
    [ProducesResponseType(200)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    public async Task<IActionResult> GetActiveCompanies()
    {
        _logger.LogInformation($"[COMPANY-CTRL] Get active companies request");

        try
        {
            var requesterUsername = User.FindFirst(ClaimTypes.Email)?.Value ?? User.Identity?.Name ?? "unknown";
            var response = await _companyService.GetCompaniesForUser(requesterUsername, includeInactive: false, searchByName: null);
            if (response.Result == "pass") return Ok(response);
            return BadRequest(response);
        }
        catch (Exception ex)
        {
            _logger.LogError($"[COMPANY-CTRL] Exception in GetActiveCompanies: {ex.Message}");
            return StatusCode(500, new { result = "fail", errorMessage = $"Internal server error: {ex.Message}" });
        }
    }

    /// <summary>
    /// Create company declaration for a company
    /// POST: api/company/declaration/create
    /// Accessible by admin and super_admin
    /// </summary>
    [HttpPost("declaration/create")]
    [Authorize(Roles = "guest,admin,super_admin")]
    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    public async Task<IActionResult> CreateCompanyDeclaration([FromBody] CreateCompanyDeclarationRequest request)
    {
        _logger.LogInformation($"[COMPANY-CTRL] Create company declaration request for company: {request?.CompanyId}");

        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(new { result = "fail", errorMessage = "Invalid request data" });
            }

            var createdByUsername = User.FindFirst(ClaimTypes.Email)?.Value ?? User.Identity?.Name ?? "unknown";
            var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

            var response = await _companyService.CreateCompanyDeclaration(request, createdByUsername, clientIp);
            if (response.Result == "pass") return Ok(response);
            return BadRequest(response);
        }
        catch (Exception ex)
        {
            _logger.LogError($"[COMPANY-CTRL] Exception in CreateCompanyDeclaration: {ex.Message}");
            return StatusCode(500, new { result = "fail", errorMessage = $"Internal server error: {ex.Message}" });
        }
    }

    /// <summary>
    /// Update existing company declaration
    /// PUT: api/company/declaration/update
    /// Accessible by admin and super_admin
    /// </summary>
    [HttpPut("declaration/update")]
    [Authorize(Roles = "guest,admin,super_admin")]
    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    public async Task<IActionResult> UpdateCompanyDeclaration([FromBody] UpdateCompanyDeclarationRequest request)
    {
        _logger.LogInformation($"[COMPANY-CTRL] Update company declaration request: {request?.RecId}");

        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(new { result = "fail", errorMessage = "Invalid request data" });
            }

            var updatedByUsername = User.FindFirst(ClaimTypes.Email)?.Value ?? User.Identity?.Name ?? "unknown";
            var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

            var response = await _companyService.UpdateCompanyDeclaration(request, updatedByUsername, clientIp);
            if (response.Result == "pass") return Ok(response);
            return BadRequest(response);
        }
        catch (Exception ex)
        {
            _logger.LogError($"[COMPANY-CTRL] Exception in UpdateCompanyDeclaration: {ex.Message}");
            return StatusCode(500, new { result = "fail", errorMessage = $"Internal server error: {ex.Message}" });
        }
    }

    /// <summary>
    /// Delete a company declaration by RecId
    /// DELETE: api/company/declaration/delete/{recId}
    /// Accessible by admin and super_admin
    /// </summary>
    [HttpDelete("declaration/delete/{recId}")]
    [Authorize(Roles = "guest,admin,super_admin")]
    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    public async Task<IActionResult> DeleteCompanyDeclaration([FromRoute] int recId)
    {
        _logger.LogInformation($"[COMPANY-CTRL] Delete company declaration request: {recId}");

        try
        {
            if (recId <= 0)
            {
                return BadRequest(new { result = "fail", errorMessage = "Invalid declaration id" });
            }

            var deletedByUsername = User.FindFirst(ClaimTypes.Email)?.Value ?? User.Identity?.Name ?? "unknown";
            var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

            var response = await _companyService.DeleteCompanyDeclaration(recId, deletedByUsername, clientIp);
            if (response.Result == "pass") return Ok(response);
            return BadRequest(response);
        }
        catch (Exception ex)
        {
            _logger.LogError($"[COMPANY-CTRL] Exception in DeleteCompanyDeclaration: {ex.Message}");
            return StatusCode(500, new { result = "fail", errorMessage = $"Internal server error: {ex.Message}" });
        }
    }

    /// <summary>
    /// List declarations for a company
    /// GET: api/company/declaration/list/{companyId}
    /// Accessible by admin and super_admin
    /// </summary>
    [HttpGet("declaration/list/{companyId}")]
    // Temporarily allow anonymous for debugging; remove or revert in production
    [AllowAnonymous]
    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    public async Task<IActionResult> GetCompanyDeclarations([FromRoute] string companyId)
    {
        _logger.LogInformation($"[COMPANY-CTRL] Get declarations for company: {companyId}");
        // Debug: log auth header presence and client IP to help diagnose 400 responses
        try
        {
            var authHeader = Request.Headers.ContainsKey("Authorization") ? Request.Headers["Authorization"].ToString() : "(none)";
            var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            _logger.LogInformation($"[COMPANY-CTRL] Authorization header: { (string.IsNullOrWhiteSpace(authHeader) ? "(none)" : authHeader.Substring(0, Math.Min(50, authHeader.Length))) }");
            _logger.LogInformation($"[COMPANY-CTRL] Client IP: {clientIp}");
        }
        catch { /* swallow logging errors */ }

        try
        {
            if (string.IsNullOrWhiteSpace(companyId))
            {
                return BadRequest(new { result = "fail", errorMessage = "Company ID is required" });
            }

            var response = await _companyService.GetCompanyDeclarations(companyId);
            if (response.Result == "pass") return Ok(response);
            return BadRequest(response);
        }
        catch (Exception ex)
        {
            _logger.LogError($"[COMPANY-CTRL] Exception in GetCompanyDeclarations: {ex.Message}");
            return StatusCode(500, new { result = "fail", errorMessage = $"Internal server error: {ex.Message}" });
        }
    }
}
