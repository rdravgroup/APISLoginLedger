// api/Container/UserRoleService.cs
// CHANGED: Added GetAllPermissionsByRole, GetMenuTree, GetFullMenuTree.
// All existing methods are byte-for-byte identical to original.

using Microsoft.EntityFrameworkCore;
using store_app_apis.Helper;
using store_app_apis.Modal;
using store_app_apis.Repos;
using store_app_apis.Repos.Models;
using store_app_apis.Service;

namespace store_app_apis.Container
{
    public class UserRoleService : IUserRoleService
    {
        private readonly Repos.StoreAppContext context;
        public UserRoleService(Repos.StoreAppContext learndata)
        {
            this.context = learndata;
        }

        // ── EXISTING (unchanged) ──────────────────────────────────────────────
        public async Task<APIResponse> AssignRolePermission(List<TblRolepermission> _data)
        {
            var response = new APIResponse();
            try
            {
                using var dbtransaction = await this.context.Database.BeginTransactionAsync();
                if (_data != null && _data.Count > 0)
                {
                    foreach (var item in _data)
                    {
                        var existing = await this.context.TblRolepermissions
                            .FirstOrDefaultAsync(x => x.Userrole == item.Userrole && x.Menucode == item.Menucode);
                        if (existing != null)
                        {
                            existing.Haveview   = item.Haveview;
                            existing.Haveadd    = item.Haveadd;
                            existing.Haveedit   = item.Haveedit;
                            existing.Havedelete = item.Havedelete;
                        }
                        else
                        {
                            item.Id = 0;
                            await this.context.TblRolepermissions.AddAsync(item);
                        }
                    }
                    await this.context.SaveChangesAsync();
                    await dbtransaction.CommitAsync();
                    response.Result       = "pass";
                    response.ErrorMessage = "Data saved successfully";
                }
                else
                {
                    response.Result       = "fail";
                    response.ErrorMessage = "No data to save";
                }
            }
            catch (Exception ex)
            {
                response.Result       = "fail";
                response.ErrorMessage = $"Failed exception: {ex.Message}";
            }
            return response;
        }

        public async Task<List<TblMenu>> GetAllMenus()
        {
            return await this.context.TblMenus
                .Where(m => m.Status == true)
                .OrderBy(m => m.DisplayOrder ?? 999).ThenBy(m => m.Name)
                .ToListAsync();
        }

        public async Task<List<TblRole>> GetAllRoles()
        {
            return await this.context.TblRoles.Where(r => r.Status == true).ToListAsync();
        }

        public async Task<List<AppMenus>> GetAllMenusByRole(string userrole)
        {
            var accessdata = await (
                from menu in this.context.TblRolepermissions
                where menu.Userrole == userrole && menu.Haveview
                join m in this.context.TblMenus on menu.Menucode equals m.Code
                where m.Status == true
                orderby m.DisplayOrder ?? 999, m.Name
                select new AppMenus
                {
                    Menucode     = menu.Menucode,
                    Menuname     = m.Name,
                    MenuIcon     = m.MenuIcon,
                    DisplayOrder = m.DisplayOrder,
                    Parentcode   = m.Parentcode
                }).ToListAsync();
            return accessdata;
        }

        public async Task<MenuPermission> GetAllMenusPermissionByRole(string userrole, string menucode)
        {
            var _data = await (
                from perm in this.context.TblRolepermissions
                where perm.Userrole == userrole && perm.Menucode == menucode
                join m in this.context.TblMenus on perm.Menucode equals m.Code into _jointable
                from p in _jointable.DefaultIfEmpty()
                select new MenuPermission
                {
                    Menucode     = perm.Menucode,
                    Menuname     = p != null ? p.Name : string.Empty,
                    MenuIcon     = p != null ? p.MenuIcon : null,
                    Parentcode   = p != null ? p.Parentcode : null,
                    Haveview     = perm.Haveview,
                    Haveadd      = perm.Haveadd,
                    Haveedit     = perm.Haveedit,
                    Havedelete   = perm.Havedelete
                }).FirstOrDefaultAsync();
            return _data ?? new MenuPermission();
        }

        // ── NEW: Batch permissions — one DB call replaces N+1 ────────────────
        public async Task<RolePermissionBatch> GetAllPermissionsByRole(string userrole)
        {
            var allMenus  = await this.context.TblMenus.Where(m => m.Status == true)
                                .ToDictionaryAsync(m => m.Code, m => m);
            var perms     = await this.context.TblRolepermissions.Where(p => p.Userrole == userrole).ToListAsync();
            var permDict  = perms.ToDictionary(p => p.Menucode, p => p);

            var result = allMenus.Values
                .OrderBy(m => m.DisplayOrder ?? 999).ThenBy(m => m.Name)
                .Select(m => {
                    var p = permDict.TryGetValue(m.Code, out var perm) ? perm : null;
                    return new MenuPermission {
                        Menucode     = m.Code,
                        Menuname     = m.Name,
                        MenuIcon     = m.MenuIcon,
                        DisplayOrder = m.DisplayOrder,
                        Parentcode   = m.Parentcode,
                        Haveview     = p?.Haveview    ?? false,
                        Haveadd      = p?.Haveadd     ?? false,
                        Haveedit     = p?.Haveedit    ?? false,
                        Havedelete   = p?.Havedelete  ?? false
                    };
                }).ToList();

            return new RolePermissionBatch { Role = userrole, Permissions = result };
        }

        // ── NEW: Menu tree with permissions for sidebar ───────────────────────
        public async Task<MenuTreeWithPermissions> GetMenuTree(string userrole)
        {
            var flat = await (
                from perm in this.context.TblRolepermissions
                where perm.Userrole == userrole && perm.Haveview
                join m in this.context.TblMenus on perm.Menucode equals m.Code
                where m.Status == true
                orderby m.DisplayOrder ?? 999, m.Name
                select new MenuTreeNodeWithPerm {
                    Code         = m.Code,
                    Name         = m.Name,
                    MenuIcon     = m.MenuIcon,
                    DisplayOrder = m.DisplayOrder,
                    Parentcode   = m.Parentcode,
                    Haveview     = perm.Haveview,
                    Haveadd      = perm.Haveadd,
                    Haveedit     = perm.Haveedit,
                    Havedelete   = perm.Havedelete
                }).ToListAsync();

            // Ensure parent group nodes are present even if role has no direct perm on them.
            //
            // IMPORTANT: this used to be `.Where(m => parentCodes.Contains(m.Code) ...)`,
            // which EF Core 8/9 translates into SQL using OPENJSON(@param) to pass the
            // C# collection to SQL Server as a JSON array. OPENJSON requires SQL Server
            // database compatibility level 130+ (SQL Server 2016+). If the actual
            // database is running at a lower compatibility level — common for older or
            // migrated databases that were never explicitly upgraded — SQL Server throws
            // "Incorrect syntax near '$'" because it doesn't recognize OPENJSON's path
            // argument at all. This is a documented EF Core 8.0 breaking change, entirely
            // unrelated to the menu-tree logic itself; see:
            // https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-8.0/breaking-changes
            //
            // Fix: query for all active menu rows with NO parameters (a handful of rows
            // in practice — five parent groups plus their children), then filter for the
            // matching parent codes in C#. A parameterless query can never be translated
            // to OPENJSON, so this works regardless of the database's compatibility level.
            var parentCodes = flat.Where(n => n.Parentcode != null)
                                  .Select(n => n.Parentcode!.Trim())
                                  .Distinct(StringComparer.OrdinalIgnoreCase)
                                  .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var allActiveMenus = await this.context.TblMenus
                .Where(m => m.Status == true || m.Status == null).ToListAsync();
            var missingParents = allActiveMenus
                .Where(m => parentCodes.Contains(m.Code.Trim())).ToList();
            foreach (var pm in missingParents)
                // In-memory check after materialization — must match BuildTree's
                // case-insensitive/trimmed comparison, or a parent could be added
                // here twice (or never matched against an existing node) purely
                // because of a casing difference that SQL itself doesn't care about.
                if (!flat.Any(n => n.Code.Trim().Equals(pm.Code.Trim(), StringComparison.OrdinalIgnoreCase)))
                    flat.Add(new MenuTreeNodeWithPerm {
                        Code = pm.Code, Name = pm.Name, MenuIcon = pm.MenuIcon,
                        DisplayOrder = pm.DisplayOrder, IsParent = true, Haveview = true
                    });

            var tree = BuildTree(flat);
            return new MenuTreeWithPermissions { Role = userrole, Tree = tree };
        }

        // ── NEW: Full tree (admin UI, no permission filter) ───────────────────
        public async Task<List<MenuTreeNode>> GetFullMenuTree()
        {
            var all = await this.context.TblMenus.Where(m => m.Status == true)
                .OrderBy(m => m.DisplayOrder ?? 999).ThenBy(m => m.Name)
                .Select(m => new MenuTreeNode {
                    Code = m.Code, Name = m.Name, MenuIcon = m.MenuIcon,
                    DisplayOrder = m.DisplayOrder, Parentcode = m.Parentcode
                }).ToListAsync();
            return BuildSimpleTree(all);
        }

        // ── Private tree builders ─────────────────────────────────────────────
        // FIX: SQL Server's default collation is case-insensitive, so the JOIN that
        // produces 'flat' will match e.g. code='purchase' with parentcode='Purchase'.
        // But .NET's default string comparer (used by ToDictionary/TryGetValue below)
        // is case-SENSITIVE. If a code/parentcode pair only differs by casing or
        // incidental whitespace, the SQL join succeeds but this in-memory lookup
        // silently fails to match them — every node then falls into the "no parent
        // found" branch and the whole tree renders completely flat, even though the
        // underlying data and the API call are both otherwise correct. Using
        // StringComparer.OrdinalIgnoreCase (with trimmed keys) makes this lookup
        // agree with how SQL Server already treated the data.
        private static List<MenuTreeNodeWithPerm> BuildTree(List<MenuTreeNodeWithPerm> flat)
        {
            var lookup = flat.ToDictionary(n => n.Code.Trim(), n => n, StringComparer.OrdinalIgnoreCase);
            var roots  = new List<MenuTreeNodeWithPerm>();
            foreach (var node in flat.OrderBy(n => n.DisplayOrder ?? 999).ThenBy(n => n.Name))
            {
                var parentKey = node.Parentcode?.Trim();
                if (string.IsNullOrEmpty(parentKey))
                    roots.Add(node);
                else if (lookup.TryGetValue(parentKey, out var parent))
                {
                    parent.IsParent = true;
                    if (!parent.Children.Any(c => c.Code.Equals(node.Code, StringComparison.OrdinalIgnoreCase)))
                        parent.Children.Add(node);
                }
                else roots.Add(node);
            }
            return roots.OrderBy(r => r.DisplayOrder ?? 999).ThenBy(r => r.Name).ToList();
        }

        private static List<MenuTreeNode> BuildSimpleTree(List<MenuTreeNode> flat)
        {
            var lookup = flat.ToDictionary(n => n.Code.Trim(), n => n, StringComparer.OrdinalIgnoreCase);
            var roots  = new List<MenuTreeNode>();
            foreach (var node in flat.OrderBy(n => n.DisplayOrder ?? 999).ThenBy(n => n.Name))
            {
                var parentKey = node.Parentcode?.Trim();
                if (string.IsNullOrEmpty(parentKey))
                    roots.Add(node);
                else if (lookup.TryGetValue(parentKey, out var parent))
                {
                    if (!parent.Children.Any(c => c.Code.Equals(node.Code, StringComparison.OrdinalIgnoreCase)))
                        parent.Children.Add(node);
                }
                else roots.Add(node);
            }
            return roots.OrderBy(r => r.DisplayOrder ?? 999).ThenBy(r => r.Name).ToList();
        }
    }
}
