// api/Controllers/UserRoleController.cs
// CHANGED: Added GetAllPermissionsByRole, GetMenuTree, GetFullMenuTree.
// All existing endpoints identical to original.

using Microsoft.AspNetCore.Mvc;
using store_app_apis.Modal;
using store_app_apis.Repos.Models;
using store_app_apis.Service;

namespace store_app_apis.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class UserRoleController : ControllerBase
    {
        private readonly IUserRoleService userRole;
        private readonly ILogger<UserRoleController> _logger;
        public UserRoleController(IUserRoleService roleService, ILogger<UserRoleController> logger)
        {
            this.userRole = roleService;
            this._logger  = logger;
        }

        // ── EXISTING (unchanged) ──────────────────────────────────────────────
        [HttpPost("asignrolepermission")]
        public async Task<IActionResult> asignrolepermission(List<TblRolepermission> rolepermissions)
            => Ok(await this.userRole.AssignRolePermission(rolepermissions));

        [HttpGet("GetAllRoles")]
        public async Task<IActionResult> GetAllRoles()
            => Ok(await this.userRole.GetAllRoles());

        [HttpGet("GetAllMenus")]
        public async Task<IActionResult> GetAllMenus()
            => Ok(await this.userRole.GetAllMenus());

        [HttpGet("GetAllMenusByRole")]
        public async Task<IActionResult> GetAllMenusByRole(string userrole)
            => Ok(await this.userRole.GetAllMenusByRole(userrole));

        [HttpGet("GetMenusPermissionByRole")]
        public async Task<IActionResult> GetMenusPermissionByRole(string userrole, string menucode)
        {
            var traceId = HttpContext.TraceIdentifier;
            _logger.LogInformation("[MENU-AUTH] Permission lookup started. Role={UserRole}, Menu={MenuCode}, TraceId={TraceId}", userrole, menucode, traceId);
            try
            {
                var permission = await this.userRole.GetAllMenusPermissionByRole(userrole, menucode);
                _logger.LogInformation("[MENU-AUTH] Permission lookup completed. Role={UserRole}, Menu={MenuCode}, HaveView={HaveView}, HaveAdd={HaveAdd}, HaveEdit={HaveEdit}, HaveDelete={HaveDelete}, TraceId={TraceId}", userrole, menucode, permission.Haveview, permission.Haveadd, permission.Haveedit, permission.Havedelete, traceId);
                return Ok(permission);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[MENU-AUTH] Permission lookup failed. Role={UserRole}, Menu={MenuCode}, TraceId={TraceId}", userrole, menucode, traceId);
                return StatusCode(500, new { result = "fail", errorMessage = "Unable to load menu permissions", traceId });
            }
        }

        // ── NEW: one call returns all permissions for a role ──────────────────
        [HttpGet("GetAllPermissionsByRole")]
        public async Task<IActionResult> GetAllPermissionsByRole(string userrole)
        {
            if (string.IsNullOrWhiteSpace(userrole))
                return BadRequest(new { result = "fail", errorMessage = "userrole required" });
            try
            {
                return Ok(await this.userRole.GetAllPermissionsByRole(userrole));
            }
            catch (Exception ex)
            {
                _logger.LogError($"[USERROLE-CTRL] Exception in GetAllPermissionsByRole: {ex.Message}");
                return StatusCode(500, new { result = "fail", errorMessage = $"Internal server error: {ex.Message}" });
            }
        }

        // ── NEW: parent→children tree with view permissions ───────────────────
        [HttpGet("GetMenuTree")]
        public async Task<IActionResult> GetMenuTree(string userrole)
        {
            if (string.IsNullOrWhiteSpace(userrole))
                return BadRequest(new { result = "fail", errorMessage = "userrole required" });
            var traceId = HttpContext.TraceIdentifier;
            try
            {
                var menuTree = await this.userRole.GetMenuTree(userrole);
                var menuCodes = menuTree.Tree
                    .SelectMany(parent => new[] { parent.Code }.Concat(parent.Children.Select(child => child.Code)))
                    .ToArray();
                _logger.LogInformation("[MENU-AUTH] Menu tree loaded. Role={UserRole}, MenuCount={MenuCount}, HasSalesPayments={HasSalesPayments}, TraceId={TraceId}", userrole, menuCodes.Length, menuCodes.Contains("sales-payments", StringComparer.OrdinalIgnoreCase), traceId);
                return Ok(menuTree);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[MENU-AUTH] Menu tree load failed. Role={UserRole}, TraceId={TraceId}", userrole, traceId);
                return StatusCode(500, new { result = "fail", errorMessage = "Unable to load menu tree", traceId });
            }
        }

        // ── NEW: full tree of all active menus (admin UI only) ───────────────
        [HttpGet("GetFullMenuTree")]
        public async Task<IActionResult> GetFullMenuTree()
        {
            try
            {
                return Ok(await this.userRole.GetFullMenuTree());
            }
            catch (Exception ex)
            {
                _logger.LogError($"[USERROLE-CTRL] Exception in GetFullMenuTree: {ex.Message}");
                return StatusCode(500, new { result = "fail", errorMessage = $"Internal server error: {ex.Message}" });
            }
        }
    }
}
