/*
 * HOW TO USE THIS MIGRATION
 * ==========================
 *
 * STEP 1 — Add VisitorLog DbSet to your ApplicationDbContext:
 *
 *   public DbSet<VisitorLog> VisitorLogs { get; set; }
 *
 * STEP 2 — Run from Package Manager Console (or dotnet CLI):
 *
 *   Package Manager Console:
 *     Add-Migration AddVisitorLog
 *     Update-Database
 *
 *   dotnet CLI:
 *     dotnet ef migrations add AddVisitorLog
 *     dotnet ef database update
 *
 * This will auto-generate the migration from the VisitorLog model.
 * The manual migration below is provided as a reference / fallback
 * if you prefer to run raw SQL instead.
 *
 * ──────────────────────────────────────────────────────────────────
 * FALLBACK — Raw SQL (run in SQL Server Management Studio or Azure Portal):
 */

/*
CREATE TABLE [dbo].[VisitorLogs] (
    [Id]           BIGINT         IDENTITY(1,1) NOT NULL PRIMARY KEY,
    [SessionId]    NVARCHAR(64)   NOT NULL,
    [IsNewSession] BIT            NOT NULL DEFAULT 0,
    [PageUrl]      NVARCHAR(256)  NULL,
    [Referrer]     NVARCHAR(512)  NULL,
    [UserAgent]    NVARCHAR(512)  NULL,
    [IpAddress]    NVARCHAR(64)   NULL,
    [VisitedAt]    DATETIME2      NOT NULL DEFAULT GETUTCDATE(),
    [IsBot]        BIT            NOT NULL DEFAULT 0
);

-- Indexes for fast stats queries
CREATE INDEX IX_VisitorLogs_SessionId    ON [dbo].[VisitorLogs] ([SessionId]);
CREATE INDEX IX_VisitorLogs_VisitedAt    ON [dbo].[VisitorLogs] ([VisitedAt]);
CREATE INDEX IX_VisitorLogs_IsBot        ON [dbo].[VisitorLogs] ([IsBot]);
CREATE INDEX IX_VisitorLogs_IsNewSession ON [dbo].[VisitorLogs] ([IsNewSession]);
*/

/*
 * USEFUL QUERIES
 * ==============
 *
 * Total visits (non-bot):
 *   SELECT COUNT(*) FROM VisitorLogs WHERE IsBot = 0;
 *
 * Unique visitors (non-bot, distinct sessions):
 *   SELECT COUNT(DISTINCT SessionId) FROM VisitorLogs WHERE IsBot = 0 AND IsNewSession = 1;
 *
 * Online now (last 5 minutes):
 *   SELECT COUNT(DISTINCT SessionId) FROM VisitorLogs
 *   WHERE IsBot = 0 AND VisitedAt >= DATEADD(MINUTE, -5, GETUTCDATE());
 *
 * Top pages:
 *   SELECT PageUrl, COUNT(*) AS Views
 *   FROM VisitorLogs WHERE IsBot = 0 AND PageUrl IS NOT NULL
 *   GROUP BY PageUrl ORDER BY Views DESC;
 *
 * Visits per day (last 30 days):
 *   SELECT CAST(VisitedAt AS DATE) AS Day, COUNT(*) AS Visits
 *   FROM VisitorLogs WHERE IsBot = 0
 *     AND VisitedAt >= DATEADD(DAY, -30, GETUTCDATE())
 *   GROUP BY CAST(VisitedAt AS DATE)
 *   ORDER BY Day;
 */
