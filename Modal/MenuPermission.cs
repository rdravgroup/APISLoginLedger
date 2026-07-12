// api/Modal/MenuPermission.cs
// CHANGED: Added MenuIcon, DisplayOrder, Parentcode fields.
// REPLACES the original MenuPermission.cs.
// Do NOT also add MenuDTOs.cs (would cause CS0101 compile error).

using System.ComponentModel.DataAnnotations.Schema;

namespace store_app_apis.Modal
{
    public class MenuPermission
    {
        public string  Menucode     { get; set; } = string.Empty;
        public string  Menuname     { get; set; } = string.Empty;
        public bool    Haveview     { get; set; }
        public bool    Haveadd      { get; set; }
        public bool    Haveedit     { get; set; }
        public bool    Havedelete   { get; set; }

        // NEW: for parent/child grouping in userrole UI and sidebar
        public string? MenuIcon     { get; set; }
        public int?    DisplayOrder { get; set; }
        public string? Parentcode   { get; set; }
    }
}
