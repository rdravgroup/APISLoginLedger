using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using store_app_apis.Repos;
using store_app_apis.Repos.Models;
using Microsoft.Extensions.Logging;

namespace store_app_apis.Controllers
{
    /// <summary>
    /// Visitor counter API.
    ///
    /// Endpoints:
    ///   POST /api/visitors/ping   → record visit, return live stats
    ///   GET  /api/visitors/stats  → return stats without recording
    ///
    /// Add to Program.cs:
    ///   builder.Services.AddControllers();   (already there)
    ///   app.MapControllers();                (already there)
    ///
    /// CORS: the React frontend calls this.
    /// If your frontend domain isn't already in your CORS policy, add it.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class VisitorsController : ControllerBase
    {
        private readonly StoreAppContext _db;
        private readonly ILogger<VisitorsController> _logger;

        // Bot keywords — add/remove as needed
        private static readonly string[] BotSignatures = new[]
        {
            "bot", "crawler", "spider", "headless", "prerender",
            "lighthouse", "googlebot", "bingbot", "yandex",
            "baiduspider", "facebookexternalhit", "twitterbot",
            "slurp", "archive.org", "wget", "curl", "python-requests"
        };

        // "Online now" window — visitors active in last N minutes
        private const int OnlineWindowMinutes = 5;

        public VisitorsController(StoreAppContext db, ILogger<VisitorsController> logger)
        {
            _db = db;
            _logger = logger;
        }

        // ─────────────────────────────────────────────────────────────
        // POST /api/visitors/ping
        // Body: { sessionId, isNewSession, pageUrl, referrer, userAgent }
        // ─────────────────────────────────────────────────────────────
        [HttpPost("ping")]
        public async Task<IActionResult> Ping([FromBody] PingRequest req)
        {
            if (string.IsNullOrWhiteSpace(req.SessionId))
                return BadRequest("sessionId is required.");

            // Detect bots
            bool isBot = IsBot(req.UserAgent ?? "");

            // Get real IP (handles X-Forwarded-For from reverse proxy)
            string ipAddress = GetClientIp();

            // Avoid duplicate session entries in the DB
            bool sessionExists = await _db.VisitorLogs
                .AnyAsync(v => v.SessionId == req.SessionId && v.IsNewSession);

            if (!sessionExists || !req.IsNewSession)
            {
                // Prepare truncated/normalized fields safely
                string? pageUrl = null;
                if (!string.IsNullOrWhiteSpace(req.PageUrl))
                {
                    var p = req.PageUrl.Trim().ToLowerInvariant();
                    pageUrl = p.Length <= 256 ? p : p.Substring(0, 256);
                }

                string? referrer = null;
                if (!string.IsNullOrWhiteSpace(req.Referrer))
                    referrer = req.Referrer.Length <= 512 ? req.Referrer : req.Referrer.Substring(0, 512);

                string? userAgent = null;
                if (!string.IsNullOrWhiteSpace(req.UserAgent))
                    userAgent = req.UserAgent.Length <= 512 ? req.UserAgent : req.UserAgent.Substring(0, 512);

                // Always log page views (even repeat visits), but mark correctly
                var log = new VisitorLog
                {
                    SessionId = req.SessionId,
                    IsNewSession = req.IsNewSession && !sessionExists,
                    PageUrl = pageUrl,
                    Referrer = referrer,
                    UserAgent = userAgent,
                    IpAddress = ipAddress,
                    IsBot = isBot,
                    VisitedAt = DateTime.UtcNow,
                };

                _db.VisitorLogs.Add(log);
                await _db.SaveChangesAsync();
            }

            return Ok(await BuildStats());
        }

        // ─────────────────────────────────────────────────────────────
        // GET /api/visitors/stats
        // ─────────────────────────────────────────────────────────────
        [HttpGet("stats")]
        public async Task<IActionResult> Stats()
        {
            return Ok(await BuildStats());
        }

        // ─────────────────────────────────────────────────────────────
        // PRIVATE HELPERS
        // ─────────────────────────────────────────────────────────────
        private async Task<VisitorStatsDto> BuildStats()
        {
            var cutoff = DateTime.UtcNow.AddMinutes(-OnlineWindowMinutes);

            // All non-bot rows
            var realVisits = _db.VisitorLogs.Where(v => !v.IsBot);

            long totalVisits = await realVisits.LongCountAsync();

            long uniqueVisitors = await realVisits
                .Where(v => v.IsNewSession)
                .Select(v => v.SessionId)
                .Distinct()
                .LongCountAsync();

            int onlineNow = await realVisits
                .Where(v => v.VisitedAt >= cutoff)
                .Select(v => v.SessionId)
                .Distinct()
                .CountAsync();

            return new VisitorStatsDto
            {
                TotalVisits    = totalVisits,
                UniqueVisitors = uniqueVisitors,
                OnlineNow      = Math.Max(1, onlineNow), // always show at least 1 while someone is here
            };
        }

        private static bool IsBot(string userAgent)
        {
            if (string.IsNullOrWhiteSpace(userAgent)) return true;
            var ua = userAgent.ToLowerInvariant();
            return BotSignatures.Any(sig => ua.Contains(sig));
        }

        private string GetClientIp()
        {
            // Check X-Forwarded-For (set by Nginx/Azure App Service)
            string? forwarded = HttpContext.Request.Headers["X-Forwarded-For"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(forwarded))
                return forwarded.Split(',')[0].Trim()[..Math.Min(64, forwarded.Length)];

            return HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        }
    }

    // ─── DTOs ───────────────────────────────────────────────────────
    public class PingRequest
    {
        public string  SessionId    { get; set; } = string.Empty;
        public bool    IsNewSession  { get; set; }
        public string? PageUrl       { get; set; }
        public string? Referrer      { get; set; }
        public string? UserAgent     { get; set; }
    }

    public class VisitorStatsDto
    {
        public long TotalVisits    { get; set; }
        public long UniqueVisitors { get; set; }
        public int  OnlineNow      { get; set; }
    }
}
