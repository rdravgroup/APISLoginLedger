using AutoMapper;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Identity.Client;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using store_app_apis.Container;
using store_app_apis.Helper;
using store_app_apis.Modal;
using store_app_apis.Service;
using System.Text;
using store_app_apis.Repos;
using QuestPDF.Infrastructure;
using MailKit.Net.Smtp;
using MailKit.Security;

var builder = WebApplication.CreateBuilder(args);
// Ensure environment variables are available as a configuration source
// (CreateBuilder already adds this, but call explicitly to make intent clear)
builder.Configuration.AddEnvironmentVariables();

// Configure Serilog with environment-specific logging
string logpath;
string logDir;

if (builder.Environment.IsProduction())
{
    //// Azure: Use D:\home\LogFiles (Azure's standard path)
    //logpath = "D:\\home\\LogFiles\\APILogs.txt";
    //var azureLogDir = "D:\\home\\LogFiles";
    //if (!Directory.Exists(azureLogDir))
    //{
    //    Directory.CreateDirectory(azureLogDir);
    //}

    // MonsterASP.NET: use logs folder inside wwwroot
    logDir = Path.Combine(AppContext.BaseDirectory, "logs");
    logpath = Path.Combine(logDir, "APILogs.txt");

    if (!Directory.Exists(logDir))
    {
        Directory.CreateDirectory(logDir);
    }

}
else
{
    // Local: Use C:\Logs
    logpath = "C:\\Logs\\APILogs.txt";
    var localLogDir = "C:\\Logs";
    if (!Directory.Exists(localLogDir))
    {
        Directory.CreateDirectory(localLogDir);
    }
}

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Debug()
    .MinimumLevel.Override("Microsoft", Serilog.Events.LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore", Serilog.Events.LogEventLevel.Warning)
    .MinimumLevel.Override("System", Serilog.Events.LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .WriteTo.Console(
        outputTemplate: "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff}] [{Level:u3}] {Message:lj}{NewLine}{Exception}")
    .WriteTo.File(
        path: logpath,
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30,
        outputTemplate: "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff}] [{Level:u3}] {Message:lj}{NewLine}{Exception}{NewLine}",
        shared: true,
        flushToDiskInterval: TimeSpan.FromSeconds(1))
    .WriteTo.File(
        path: logpath.Replace(".txt", "-errors.txt"),
        restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Error,
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 90,
        outputTemplate: "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff}] [{Level:u3}] {Message:lj}{NewLine}{Exception}{NewLine}---{NewLine}",
        shared: true)
    .CreateLogger();

builder.Logging.ClearProviders();
builder.Logging.AddSerilog();

Log.Information("========================================");
Log.Information("Application Starting - CodeXClear App APIs");
Log.Information("Environment: {Environment}", builder.Environment.EnvironmentName);
Log.Information("========================================");

var _jwtsettings = builder.Configuration.GetSection("JwtSettings");
builder.Services.Configure<JwtSettings>(_jwtsettings);

// Add services to the container.
builder.Services.AddControllers()
    .AddApplicationPart(typeof(Program).Assembly)
    .AddJsonOptions(options => {
        options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.DictionaryKeyPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(option =>
{
    option.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        Description = "Enter your JWT token in the format: Bearer {token}"
    });

    option.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            new string[] { }
        }
    });
});
builder.Services.Configure<EmailSettings>(builder.Configuration.GetSection("EmailSettings"));
builder.Services.AddTransient<ICustomerService, CustomerService>();
builder.Services.AddTransient<IRefreshHandler, RefreshHandler>();
builder.Services.AddTransient<IEmailService, EmailService>();
builder.Services.AddTransient<IEmailTemplateService, EmailTemplateService>();
builder.Services.AddScoped<IStayUpdatedService, StayUpdatedService>();
builder.Services.AddScoped<IContactUsService, ContactUsService>();
builder.Services.AddScoped<IServiceOfInterestService, ServiceOfInterestService>();
builder.Services.AddTransient<IUserService, UserService>();
builder.Services.AddTransient<IUserRoleService, UserRoleService>();
builder.Services.AddTransient<ICompanyService, CompanyService>();  // Register CompanyService
builder.Services.AddTransient<ILoginLogService, LoginLogService>();  // ✅ Register LoginLogService


builder.Services.AddTransient<IMasterContainer, MasterContainer>();
//builder.Services.AddTransient<IInvoiceContainer, InvoiceContainer>();
builder.Services.AddTransient<IProductService, ProductContainer>();
builder.Services.AddTransient<IInvoiceContainer, InvoiceContainer>();
builder.Services.AddScoped<EscPosReceiptService>();

//builder.Services.AddScoped<InvoiceDocumentDataSource>();
var resolvedConnString = builder.Configuration.GetConnectionString("MyDatabase");

// Development fallback connection (used only when config is missing/invalid and running locally)
var devFallbackConn = "Server=localhost;Database=store_app;Trusted_Connection=true;TrustServerCertificate=true;";

// Validate connection string - treat obvious placeholders as invalid
bool connIsValid = true;
if (string.IsNullOrWhiteSpace(resolvedConnString) || resolvedConnString.TrimStart().StartsWith("<") || resolvedConnString.Contains("set-via"))
{
    connIsValid = false;
}
else
{
    try
    {
        // Try parsing using SQL client builder - if this throws, the format is invalid
        _ = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(resolvedConnString);
    }
    catch
    {
        connIsValid = false;
    }
}

if (!connIsValid)
{
    if (builder.Environment.IsDevelopment())
    {
        Log.Warning("Connection string 'MyDatabase' is missing or invalid. Falling back to development connection string.");
        resolvedConnString = devFallbackConn;
    }
    else
    {
        Log.Error("Invalid connection string for 'MyDatabase'. Please set a valid ConnectionStrings:MyDatabase in configuration or provide the proper environment settings.");
        throw new InvalidOperationException("Invalid database connection string for 'MyDatabase'.");
    }
}

// Log connection string (masked) to identify source
var connStringPreview = resolvedConnString?.Substring(0, Math.Min(50, resolvedConnString.Length)) + "..." ?? "null";
Log.Information("Resolved ConnectionString (MyDatabase): {ConnectionStringPreview}", connStringPreview);
builder.Services.AddDbContext<StoreAppContext>(o => o.UseSqlServer(resolvedConnString));


builder.Services.AddScoped<InvoiceRepository>();
builder.Services.AddScoped<InvoiceService>();
builder.Services.AddScoped<SubscriptionService>();
builder.Services.AddScoped<ICustomerLedgerService, CustomerLedgerService>();  // ✅ Customer Ledger (AR Module)
builder.Services.AddScoped<ICustomerLedgerBackgroundService, CustomerLedgerBackgroundService>();
builder.Services.AddScoped<IAuditService, AuditService>();  // ✅ Tenant audit logging
// Disambiguate AiChatService implementation between Container and Service namespaces
builder.Services.AddScoped<IAiChatService, store_app_apis.Container.AiChatService>();
builder.Services.AddSingleton<IUsageTracker, UsageTracker>();
builder.Services.AddScoped<ITelemetryService, TelemetryService>();


// Payment Gateway — microservice-ready (add new gateways by implementing IGatewayProvider)
builder.Services.AddHttpClient("razorpay");
builder.Services.AddHttpClient("payu");
builder.Services.AddHttpClient("stripe");
builder.Services.AddScoped<IGatewayProvider, RazorpayProvider>();
builder.Services.AddScoped<IGatewayProvider, PayUProvider>();
builder.Services.AddScoped<IGatewayProvider, StripeProvider>();
// ActiveGateway is read from appsettings.json PaymentSettings:ActiveGateway
builder.Services.AddScoped<IPaymentService, PaymentService>();  // ✅ Automated AR maintenance tasks
builder.Services.AddScoped<IVoucherService, VoucherService>();

builder.Services.AddScoped<IPurchaseService, PurchaseService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();

builder.Services.AddScoped<ISalesReturnService, SalesReturnService>();




// we successfully registred our basic authenication handeler
//builder.Services.AddAuthentication("BasicAuthentication").AddScheme<AuthenticationSchemeOptions, BasicAuthenticationHandler>("BasicAuthentication", null);
// for jwt token we have to use jwt bearer nuget package: now we have registerd JWT token in our middleware/service
var _authkey = builder.Configuration.GetValue<string>("JwtSettings:securitykey") ?? throw new InvalidOperationException("JWT security key not found");
var key = Encoding.ASCII.GetBytes(_authkey);

builder.Services.AddAuthentication(item =>
{
    item.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    item.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
}).AddJwtBearer(item =>
{
    item.RequireHttpsMetadata = true;
    item.SaveToken = true;
    item.Events = new JwtBearerEvents
    {
        OnAuthenticationFailed = context =>
        {
            var failureReason = context.Exception is SecurityTokenExpiredException
                ? "expired"
                : context.Exception is SecurityTokenInvalidSignatureException
                    ? "invalid-signature"
                    : "validation-failed";
            Log.Warning(
                "[AUTH-401] JWT authentication failed path={Path} traceId={TraceId} failureType={FailureType} failureReason={FailureReason}",
                context.Request.Path,
                context.HttpContext.TraceIdentifier,
                context.Exception.GetType().Name,
                failureReason);
            return Task.CompletedTask;
        },
        OnChallenge = context =>
        {
            Log.Warning(
                "[AUTH-401] Authorization challenge path={Path} traceId={TraceId} hasAuthorizationHeader={HasAuthorizationHeader} error={Error} description={Description}",
                context.Request.Path,
                context.HttpContext.TraceIdentifier,
                context.Request.Headers.ContainsKey("Authorization"),
                context.Error ?? "none",
                context.ErrorDescription ?? "none");
            return Task.CompletedTask;
        }
    };
    item.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,/// If this false it means you will get Unable to verify the first certificate in post man and a-string-secret-at-least-256-bits-long

    IssuerSigningKey = new SymmetricSecurityKey(Encoding.ASCII.GetBytes(_authkey)),
    ValidateIssuer = false,
    ValidateAudience = false,
    // Ensure the token handler maps the incoming name/role claim types to what Authorize expects
    NameClaimType = System.Security.Claims.ClaimTypes.Name,
    RoleClaimType = System.Security.Claims.ClaimTypes.Role,
    ClockSkew = TimeSpan.Zero
    };
});

// Configure AutoMapper
builder.Services.AddAutoMapper(cfg => cfg.AddProfile(new AutoMapperHandler()));

// ✅ Register Custom Authorization Policy for Enable/Disable Toggle
builder.Services.AddScoped<IAuthorizationHandler, AuthorizationToggleHandler>();

// Determine whether authorization is enabled. Precedence:
// 1) environment variable `ENABLE_AUTHORIZATION` (true/false)
// 2) configuration key `AuthorizationSettings:EnableAuthorization` (appsettings / user-secrets / env)
string? envOverride = Environment.GetEnvironmentVariable("ENABLE_AUTHORIZATION");
bool isAuthorizationEnabled;
string authSource;
if (!string.IsNullOrWhiteSpace(envOverride) && bool.TryParse(envOverride, out var parsed))
{
    isAuthorizationEnabled = parsed;
    authSource = "EnvironmentVariable:ENABLE_AUTHORIZATION";
}
else
{
    isAuthorizationEnabled = builder.Configuration.GetValue<bool>("AuthorizationSettings:EnableAuthorization", true);
    authSource = "Configuration";
}
Log.Information("AuthorizationSettings:EnableAuthorization = {Enabled} (source: {Source})", isAuthorizationEnabled, authSource);

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("ConditionalAuthPolicy", policy =>
    {
        policy.Requirements.Add(new ConditionalAuthorizationRequirement());
        policy.AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme);
    });

    if (isAuthorizationEnabled)
    {
        // Enforce the conditional policy for endpoints that require authorization.
        // Do NOT set it as the FallbackPolicy so public endpoints remain accessible
        // unless they have an explicit [Authorize] attribute.
        var policy = options.GetPolicy("ConditionalAuthPolicy");
        if (policy != null)
            options.DefaultPolicy = policy;
    }
    else
    {
        // Authorization disabled - allow all requests by setting permissive policies
        var permissive = new AuthorizationPolicyBuilder()
            .RequireAssertion(_ => true)
            .Build();

        options.DefaultPolicy = permissive;
        options.FallbackPolicy = permissive;
    }
});


/// Note: If we want to allow to access my API to all of the domain or application then we can use this code. *  e.g.  build.WithOrigins("*").AllowAnyMethod().AllowAnyHeader();
// We have defined CORS Policy 
////builder.Services.AddCors(p => p.AddPolicy("corspolicy", build =>
////{
////    /// build.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader();
////    build.WithOrigins("*").AllowAnyMethod().AllowAnyHeader();
////}));

// We can have diffrent  cors policy for diffrent controller

////builder.Services.AddCors(p => p.AddPolicy("corspolicy1", build =>
////{
////    /// build.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader();
////    build.WithOrigins("http://localhost:4300").AllowAnyMethod().AllowAnyHeader();
////}));

/////// For Default policy we can use this code
////builder.Services.AddCors(p => p.AddDefaultPolicy(build =>
////{
////    /// build.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader();
////    build.WithOrigins("http://localhost:4300").AllowAnyMethod().AllowAnyHeader();
////}));
// If we want to include this CORS policy for one of our controller or action methods then we can use this attribute: corspolicy1 

// ✅ CORS Configuration - Single policy with proper origin validation
builder.Services.AddCors(p => p.AddPolicy("corspolicy", build =>
{
    build
        .SetIsOriginAllowed(origin =>
        {
            // Allow localhost with any port (for development)
            if (origin.StartsWith("http://localhost") || origin.StartsWith("https://localhost"))
                return true;
            
            // Allow codexclear.com and all subdomains
            // This includes:
            // - https://codexclear.com ✓
            // - https://www.codexclear.com ✓
            // - https://login.codexclear.com ✓
            // - https://app.codexclear.com ✓
            var uri = new Uri(origin);
            if (uri.Host == "codexclear.com" || uri.Host.EndsWith(".codexclear.com"))
                return true;
            
            // Allow Vercel deployments
            if (origin.EndsWith(".vercel.app"))
                return true;
            
            return false;
        })
        .AllowAnyMethod()
        .AllowAnyHeader()
        .WithExposedHeaders("Content-Disposition")
        .AllowCredentials();
}));



builder.Services.AddRateLimiter(options => 
{
    options.RejectionStatusCode = 429;  // Changed from 401 to 429 (Too Many Requests)
    
    // ✅ Strict limit for OTP endpoints: 1 request per 30 seconds (120 per hour)
    options.AddFixedWindowLimiter(policyName: "otpLimiter", limiterOptions =>
    {
        limiterOptions.Window = TimeSpan.FromSeconds(30);
        limiterOptions.PermitLimit = 1;
        limiterOptions.QueueLimit = 0;
        limiterOptions.QueueProcessingOrder = System.Threading.RateLimiting.QueueProcessingOrder.OldestFirst;
    });
    
    // ✅ Moderate limit for general API endpoints: 10 requests per 60 seconds
    options.AddFixedWindowLimiter(policyName: "apiLimiter", limiterOptions =>
    {
        limiterOptions.Window = TimeSpan.FromSeconds(60);
        limiterOptions.PermitLimit = 10;
        limiterOptions.QueueLimit = 2;
        limiterOptions.QueueProcessingOrder = System.Threading.RateLimiting.QueueProcessingOrder.OldestFirst;
    });
    
    // ✅ Lenient limit for read-only endpoints: 20 requests per 60 seconds
    options.AddFixedWindowLimiter(policyName: "readLimiter", limiterOptions =>
    {
        limiterOptions.Window = TimeSpan.FromSeconds(60);
        limiterOptions.PermitLimit = 20;
        limiterOptions.QueueLimit = 5;
        limiterOptions.QueueProcessingOrder = System.Threading.RateLimiting.QueueProcessingOrder.OldestFirst;
    });
    
    // ✅ Default policy for endpoints without explicit limiter
    options.AddFixedWindowLimiter(policyName: "default", limiterOptions =>
    {
        limiterOptions.Window = TimeSpan.FromSeconds(60);
        limiterOptions.PermitLimit = 10;
        limiterOptions.QueueLimit = 2;
        limiterOptions.QueueProcessingOrder = System.Threading.RateLimiting.QueueProcessingOrder.OldestFirst;
    });
});


var app = builder.Build();

using (var schemaScope = app.Services.CreateScope())
{
    var schemaContext = schemaScope.ServiceProvider.GetRequiredService<StoreAppContext>();
    schemaContext.Database.ExecuteSqlRaw("IF COL_LENGTH('tbl_user', 'must_change_password') IS NULL ALTER TABLE tbl_user ADD must_change_password bit NOT NULL CONSTRAINT DF_tbl_user_must_change_password DEFAULT 0;");
}

// Startup SMTP connectivity check - attempt to connect and authenticate (no password logged)
try
{
    var emailOptions = app.Services.GetService<IOptions<EmailSettings>>()?.Value;
    if (emailOptions == null || string.IsNullOrWhiteSpace(emailOptions.Host) || string.IsNullOrWhiteSpace(emailOptions.Email) || emailOptions.Port == 0)
    {
        Log.Warning("SMTP check skipped: EmailSettings not configured (Host/Email/Port missing)");
    }
            else
            {
                using var smtpCheck = new SmtpClient();
                try
                {
                    smtpCheck.Connect(emailOptions.Host, emailOptions.Port, SecureSocketOptions.StartTls);
                }
                catch (Exception connEx)
                {
                    Log.Error(connEx, "SMTP connection failed to {Host}:{Port}. Check network, firewall, and SMTP host/port.", emailOptions.Host, emailOptions.Port);
                    throw new InvalidOperationException($"SMTP connection failed to {emailOptions.Host}:{emailOptions.Port}. Check network/firewall and SMTP host/port.");
                }

                try
                {
                    // Attempt authenticate to validate credentials; do NOT log the password
                    smtpCheck.Authenticate(emailOptions.Email, emailOptions.Password);
                    Log.Information("SMTP connectivity and authentication succeeded for {Host}:{Port} (user: {Email})", emailOptions.Host, emailOptions.Port, emailOptions.Email);
                }
                catch (Exception authEx)
                {
                    Log.Error(authEx, "SMTP authentication failed for user {Email} on {Host}:{Port}. Verify credentials or use an App Password / OAuth2.", emailOptions.Email, emailOptions.Host, emailOptions.Port);
                    throw new InvalidOperationException("SMTP authentication failed. Verify credentials or use an App Password / OAuth2.");
                }
                finally
                {
                    try { smtpCheck.Disconnect(true); } catch { }
                }
            }
}
catch (Exception ex)
{
    Log.Error(ex, "Unexpected error during SMTP startup check");
}
// Minumal API Sample//
app.MapGet("/minimalapi", () => "Hello World!");
app.MapGet("/getchannel", (string channelname) => "Welcome to " + channelname);
//app.MapGet("/getchannel", (string channelname) => "Welcome to " + channelname)
//    .WithOpenApi(opt => {
//        var parameter = opt.Parameters.FirstOrDefault(p => p.Name == "channelname");
//        if (parameter != null)
//        {
//            parameter.Description = "The name of the channel";
//        }
//        return opt;
//    });

app.MapGet("/getcustomer", async (store_app_apis.Repos.StoreAppContext db) =>
{
    return await db.TblCustomers.ToListAsync();
});

//app.MapGet("/getcustomerbycode/{code}", async (StoreAppContext db, string code) =>
//{
//    return await db.TblCustomers.FindAsync(code);
//});
//app.MapPost("/createcustomer", async (StoreAppContext db, TblCustomer customer) =>
//{
//    await db.TblCustomers.AddAsync(customer);
//    await db.SaveChangesAsync();

//});

//app.MapPut("/updatecustomer", async (StoreAppContext db, TblCustomer customer, string code) =>
//{
//    var existdata = await db.TblCustomers.FindAsync(code);
//    if (existdata != null)
//    {
//        existdata.Name = customer.Name;
//        existdata.Email = customer.Email;
//        db.TblCustomers.Update(existdata);
//        await db.SaveChangesAsync();
//    }

//});

//app.MapDelete("/removecustomer", async (StoreAppContext db,  string code) =>
//{
//    var existdata = await db.TblCustomers.FindAsync(code);
//    if (existdata != null)
//    {

//        db.TblCustomers.Remove(existdata);
//        await db.SaveChangesAsync();
//    }

//});

//enable rate limiter
app.UseRateLimiter();

// ✅ CRITICAL: CORS must be early in the pipeline - BEFORE authentication
app.UseCors("corspolicy");

// Configure the HTTP request pipeline.
//if (app.Environment.IsDevelopment())
//{
app.UseSwagger();
app.UseSwaggerUI();
//}
app.UseStaticFiles();

// Disable HTTPS redirection on Azure (Azure handles SSL termination)
if (!app.Environment.IsProduction())
{
    app.UseHttpsRedirection();
}

// Enable authentication middleware. Authorization enforcement is conditional
// based on the configuration flag so that setting EnableAuthorization=false
// will bypass all authorization checks (including role-based attributes).
app.UseAuthentication();
if (isAuthorizationEnabled)
{
    app.Use(async (httpContext, next) =>
    {
        var sessionId = httpContext.User.FindFirst("SessionId")?.Value;
        var username = httpContext.User.Identity?.Name;
        if (httpContext.User.Identity?.IsAuthenticated == true
            && !string.IsNullOrWhiteSpace(sessionId)
            && !string.IsNullOrWhiteSpace(username))
        {
            var db = httpContext.RequestServices.GetRequiredService<StoreAppContext>();
            var active = await db.TblRefreshtokens.AnyAsync(item =>
                item.Userid == username
                && item.Tokenid == $"SESSION:{sessionId}"
                && item.IsRevoked != true
                && item.ExpiresAt > DateTime.UtcNow);

            if (!active)
            {
                Log.Warning(
                    "[AUTH-401] Single-device session rejected path={Path} traceId={TraceId} username={Username}",
                    httpContext.Request.Path,
                    httpContext.TraceIdentifier,
                    username ?? "unknown");
                httpContext.Response.StatusCode = StatusCodes.Status401Unauthorized;
                httpContext.Response.ContentType = "application/json";
                await httpContext.Response.WriteAsJsonAsync(new
                {
                    code = "SINGLE_DEVICE_SESSION_REPLACED",
                    message = "This session was replaced by a login on another device."
                });
                return;
            }
        }

        await next();
    });
    app.UseAuthorization();
}
else
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    logger.LogWarning("⚠️ Authorization is DISABLED via AuthorizationSettings:EnableAuthorization. All endpoints will be accessible.");
}

app.Use(async (httpContext, next) =>
{
    await next();
    if (httpContext.Response.StatusCode == StatusCodes.Status401Unauthorized)
    {
        Log.Warning(
            "[AUTH-401] Request completed unauthorized method={Method} path={Path} traceId={TraceId} authenticated={Authenticated}",
            httpContext.Request.Method,
            httpContext.Request.Path,
            httpContext.TraceIdentifier,
            httpContext.User.Identity?.IsAuthenticated == true);
    }
});

app.MapControllers();
QuestPDF.Settings.License = LicenseType.Community;  // ✅ Add this at the top


try
{
    Log.Information("Starting web host...");
    // Service registrations must happen before builder.Build();
    // The relevant services were already registered earlier in the startup sequence,
    // so avoid modifying builder.Services here (it's read-only after Build()).
    app.Run();
    Log.Information("Web host stopped gracefully");
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
    throw;
}
finally
{
    Log.Information("========================================");
    Log.Information("Application Shutdown Complete");
    Log.Information("========================================");
    Log.CloseAndFlush();
}
