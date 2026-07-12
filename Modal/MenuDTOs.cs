// api/Modal/MenuDTOs.cs
// NEW FILE — contains ONLY classes that are new (not already in Modal folder).
// AppMenus → update Modal/AppMenus.cs instead (already done above)
// MenuPermission → update Modal/MenuPermission.cs instead (already done above)
// The classes below are entirely new — safe to add.

namespace store_app_apis.Modal
{
    // ── Batch: all permissions for one role in one API call ──────────────────
    public class RolePermissionBatch
    {
        public string Role { get; set; } = string.Empty;
        public List<MenuPermission> Permissions { get; set; } = new();
    }

    // ── Simple tree node (no permissions) — used by GetFullMenuTree ──────────
    public class MenuTreeNode
    {
        public string  Code         { get; set; } = null!;
        public string  Name         { get; set; } = null!;
        public string? MenuIcon     { get; set; }
        public int?    DisplayOrder { get; set; }
        public string? Parentcode   { get; set; }
        public List<MenuTreeNode> Children { get; set; } = new();
    }

    // ── Tree with permissions — used by GetMenuTree for sidebar ──────────────
    public class MenuTreeWithPermissions
    {
        public string Role { get; set; } = string.Empty;
        public List<MenuTreeNodeWithPerm> Tree { get; set; } = new();
    }

    public class MenuTreeNodeWithPerm
    {
        public string  Code         { get; set; } = null!;
        public string  Name         { get; set; } = null!;
        public string? MenuIcon     { get; set; }
        public int?    DisplayOrder { get; set; }
        public string? Parentcode   { get; set; }
        public bool    IsParent     { get; set; }
        public bool    Haveview     { get; set; }
        public bool    Haveadd      { get; set; }
        public bool    Haveedit     { get; set; }
        public bool    Havedelete   { get; set; }
        public List<MenuTreeNodeWithPerm> Children { get; set; } = new();
    }
}
