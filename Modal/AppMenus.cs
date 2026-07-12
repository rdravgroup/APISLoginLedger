// api/Modal/AppMenus.cs
// CHANGED: Added MenuIcon, DisplayOrder, Parentcode fields.
// These map to the menuicon, displayorder, parentcode columns in tbl_menu
// which already exist in the DB but were not previously included in this DTO.
// REPLACES the original AppMenus.cs — do NOT also add MenuDTOs.cs (would cause CS0101 compile error).

namespace store_app_apis.Modal
{
    public class AppMenus
    {
        public string  Menucode     { get; set; } = string.Empty;
        public string  Menuname     { get; set; } = string.Empty;

        // NEW: populated by updated GetAllMenusByRole and GetMenuTree
        public string? MenuIcon     { get; set; }
        public int?    DisplayOrder { get; set; }
        public string? Parentcode   { get; set; }
    }
}
