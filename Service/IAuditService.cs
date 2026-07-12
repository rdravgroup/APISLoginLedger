namespace store_app_apis.Service
{
    /// <summary>
    /// Structured audit trail for all create / update / delete operations.
    /// </summary>
    public interface IAuditService
    {
        Task LogAsync(
            string action,               // "CREATE" | "UPDATE" | "DELETE"
            string entity,               // "Invoice" | "Customer" | "Product"
            string? entityId,            // PK of the affected record
            string? actorUserId,         // Email of the user who acted
            string? actorCompanyId,      // JWT CompanyId of the actor
            string? targetCompanyId,     // CompanyId of the data changed
            string? ipAddress,
            string? oldValues = null,
            string? newValues = null);
    }
}
