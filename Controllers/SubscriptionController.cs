using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using store_app_apis.Service;
using store_app_apis.Helper;
using System.Threading.Tasks;
using System.Diagnostics;
using System;
using Microsoft.Extensions.Logging;
using System.Security.Claims;

namespace store_app_apis.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class SubscriptionController : ControllerBase
    {
        private readonly SubscriptionService _subscriptionService;
        private readonly ILogger<SubscriptionController> _logger;

        public SubscriptionController(SubscriptionService subscriptionService, ILogger<SubscriptionController> logger)
        {
            _subscriptionService = subscriptionService;
            _logger = logger;
        }

        /// <summary>
        /// Get subscription status for a company. If no companyId is provided,
        /// the companyId from the authenticated token is used.
        /// </summary>
        [HttpGet("Status")]
        public async Task<IActionResult> Status(string? companyId = null)
        {
            var stopwatch = Stopwatch.StartNew();
            LogHelper.LogApiRequest(_logger, "SubscriptionController/Status", "GET", new { companyId });

            try
            {
                if (string.IsNullOrWhiteSpace(companyId))
                {
                    companyId = User.FindFirst("CompanyId")?.Value;
                }

                if (string.IsNullOrWhiteSpace(companyId))
                {
                    // If no companyId is provided and none is present on the token,
                    // return success with null data so callers can treat it as "no subscription".
                    stopwatch.Stop();
                    LogHelper.LogApiResponse(_logger, "SubscriptionController/Status", "GET", 200,
                        new { found = false }, stopwatch.ElapsedMilliseconds);
                    return Ok(new { status = "ok", data = (object?)null });
                }

                var subscription = await _subscriptionService.GetCompanySubscriptionStatusAsync(companyId);
                stopwatch.Stop();

                if (subscription == null)
                {
                    LogHelper.LogApiResponse(_logger, "SubscriptionController/Status", "GET", 200,
                        new { found = false }, stopwatch.ElapsedMilliseconds);
                    return Ok(new { status = "ok", data = (object?)null });
                }

                LogHelper.LogApiResponse(_logger, "SubscriptionController/Status", "GET", 200,
                    new { found = true, subscriptionStatus = subscription.SubscriptionStatus }, stopwatch.ElapsedMilliseconds);

                return Ok(new { status = "ok", data = subscription });
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                LogHelper.LogError(_logger, ex, "Error getting subscription status", "SUBSCRIPTION_STATUS",
                    new { companyId, durationMs = stopwatch.ElapsedMilliseconds });
                throw;
            }
        }
    }
}
