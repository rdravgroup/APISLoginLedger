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
            => Ok(await this.userRole.GetAllMenusPermissionByRole(userrole, menucode));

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
            try
            {
                return Ok(await this.userRole.GetMenuTree(userrole));
            }
            catch (Exception ex)
            {
                _logger.LogError($"[USERROLE-CTRL] Exception in GetMenuTree: {ex.Message}");
                return StatusCode(500, new { result = "fail", errorMessage = $"Internal server error: {ex.Message}" });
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
