// api/Helper/PrefixConstants.cs
// CHANGED: Added SalesReturn ("SR") and CreditNote ("CN") prefixes.

namespace store_app_apis.Helper
{
    public static class ResponseConstants
    {
        public const string Success = "pass";
        public const string Failure = "fail";
    }

    public static class PrefixConstants
    {
        public const string Invoice     = "INV";
        public const string Customer    = "CUST";
        public const string Product     = "PROD";
        // NEW ─────────────────────────────────────
        public const string SalesReturn = "SR";
        public const string CreditNote  = "CN";
    }
}
