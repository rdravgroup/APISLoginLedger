using Microsoft.Extensions.Logging;
using store_app_apis.Repos;
using store_app_apis.Repos.Models;

namespace store_app_apis.Service
{
    /// <summary>
    /// Writes structured audit records to tbl_audit_log.
    /// Errors are caught and logged — an audit failure must never abort the caller's operation.
    /// </summary>
    public class AuditService : IAuditService
    {
        private readonly StoreAppContext _context;
        private readonly ILogger<AuditService> _logger;

        public AuditService(StoreAppContext context, ILogger<AuditService> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task LogAsync(
            string action,
            string entity,
            string? entityId,
            string? actorUserId,
            string? actorCompanyId,
            string? targetCompanyId,
            string? ipAddress,
            string? oldValues = null,
            string? newValues = null)
        {
            try
            {
                bool crossCompany = !string.IsNullOrWhiteSpace(actorCompanyId)
                                 && !string.IsNullOrWhiteSpace(targetCompanyId)
                                 && !string.Equals(actorCompanyId, targetCompanyId, StringComparison.OrdinalIgnoreCase);

                var entry = new TblAuditLog
                {
                    Action          = action,
                    Entity          = entity,
                    EntityId        = entityId,
                    ActorUserId     = actorUserId,
                    ActorCompanyId  = actorCompanyId,
                    TargetCompanyId = targetCompanyId,
                    IsCrossCompany  = crossCompany,
                    ActionTime      = DateTime.UtcNow,
                    IpAddress       = ipAddress,
                    OldValues       = oldValues,
                    NewValues       = newValues
                };

                await _context.TblAuditLogs.AddAsync(entry);
                await _context.SaveChangesAsync();

                if (crossCompany)
                    _logger.LogWarning(
                        "[AUDIT-CROSS] {Action} {Entity} {EntityId} actor={Actor} " +
                        "actorCo={ActorCo} targetCo={TargetCo} ip={Ip}",
                        action, entity, entityId, actorUserId, actorCompanyId, targetCompanyId, ipAddress);
                else
                    _logger.LogInformation(
                        "[AUDIT] {Action} {Entity} {EntityId} actor={Actor} co={Co}",
                        action, entity, entityId, actorUserId, actorCompanyId);
            }
            catch (Exception ex)
            {
                // Never let audit failure propagate to caller
                _logger.LogError(ex,
                    "[AUDIT-FAIL] Could not write audit log: {Action}/{Entity}/{EntityId}",
                    action, entity, entityId);
            }
        }
    }
}
