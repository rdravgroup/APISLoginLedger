using Microsoft.AspNetCore.Http;

namespace store_app_apis.Helper
{
    /// <summary>
    /// Helper class to extract request information for login logging
    /// </summary>
    public static class LoginLogHelper
    {
        /// <summary>
        /// Get client IP address from HTTP context
        /// Handles proxy scenarios and IPv6
        /// </summary>
        public static string GetClientIpAddress(HttpContext httpContext)
        {
            try
            {
                // Check for IP from a proxy
                if (!string.IsNullOrEmpty(httpContext.Request.Headers["CF-Connecting-IP"]))
                {
                    return httpContext.Request.Headers["CF-Connecting-IP"].ToString();
                }

                if (!string.IsNullOrEmpty(httpContext.Request.Headers["X-Forwarded-For"]))
                {
                    var xForwardedFor = httpContext.Request.Headers["X-Forwarded-For"].ToString();
                    var ips = xForwardedFor.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                    return ips[0].Trim();
                }

                if (!string.IsNullOrEmpty(httpContext.Request.Headers["X-Real-IP"]))
                {
                    return httpContext.Request.Headers["X-Real-IP"].ToString();
                }

                // Otherwise, get the remote IP address
                return httpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";
            }
            catch
            {
                return "Unknown";
            }
        }

        /// <summary>
        /// Get user agent from HTTP context
        /// </summary>
        public static string? GetUserAgent(HttpContext httpContext)
        {
            try
            {
                return httpContext.Request.Headers["User-Agent"].ToString();
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Extract device info from user agent
        /// Returns a simplified device description
        /// </summary>
        public static string? GetDeviceInfo(string? userAgent)
        {
            if (string.IsNullOrWhiteSpace(userAgent))
                return null;

            try
            {
                if (userAgent.Contains("Mobile"))
                    return "Mobile Device";
                else if (userAgent.Contains("Tablet"))
                    return "Tablet";
                else if (userAgent.Contains("iPad"))
                    return "iPad";
                else if (userAgent.Contains("Android"))
                    return "Android Device";
                else if (userAgent.Contains("iPhone"))
                    return "iPhone";
                else
                    return "Desktop";
            }
            catch
            {
                return null;
            }
        }
    }
}
