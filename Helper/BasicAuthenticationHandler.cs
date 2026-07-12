using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection;
using store_app_apis.Repos;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;

namespace store_app_apis.Helper
{
    public class BasicAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public BasicAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder) : base(options, logger, encoder)
        {
        }

        protected async override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.ContainsKey("Authorization"))
            {
                return AuthenticateResult.Fail("No Header Found");
            }
            var authRaw = Request.Headers["Authorization"].ToString();
            if (string.IsNullOrWhiteSpace(authRaw)) return AuthenticateResult.Fail("Empty Header");

            AuthenticationHeaderValue? haedervalues;
            try { haedervalues = AuthenticationHeaderValue.Parse(authRaw); }
            catch { return AuthenticateResult.Fail("Invalid Authorization header"); }

            if (string.IsNullOrEmpty(haedervalues?.Parameter)) return AuthenticateResult.Fail("Invalid Authorization header");

            var bytes = Convert.FromBase64String(haedervalues.Parameter);
            string credentials = Encoding.ASCII.GetString(bytes);
            var parts = credentials.Split(':', 2);
            if (parts.Length < 2) return AuthenticateResult.Fail("Invalid credentials");
            string username = parts[0];
            string password = parts[1];

            var db = Context.RequestServices.GetService<StoreAppContext>();
            if (db == null) return AuthenticateResult.Fail("Server configuration error");
            var user = await db.TblUsers.FirstOrDefaultAsync(item => item.Username == username && item.Password == password);

            if (user != null)
            {
                var claim = new[] { new Claim(ClaimTypes.Name, user.Username) };
                var identity = new ClaimsIdentity(claim, Scheme.Name);
                var principal = new ClaimsPrincipal(identity);
                var ticket = new AuthenticationTicket(principal, Scheme.Name);
                return AuthenticateResult.Success(ticket);
            }
            else
            {
                return AuthenticateResult.Fail("UnAuthorized");
            }
        }
    }
}
