## Login History Tracking - Integration Guide

This guide explains how to integrate login/logout logging into your authentication endpoints.

### 1. Database Setup

Run the SQL script first:
```sql
-- File: SQL/CreateLoginLogTable.sql
-- This creates the tbl_login_log table and views
```

### 2. Code Integration

#### A. Logging Login Event (OTP Authentication)

In `UserController.cs` - After OTP verification:

```csharp
[HttpPost("verifyloginotp")]
public async Task<IActionResult> VerifyLoginOtp(Modal.LoginOtpVerify req)
{
    var token = await this.userService.VerifyLoginOtp(req.Email, req.otptext);
    if (token == null)
    {
        return Unauthorized(new { Result = "fail", ErrorMessage = "Invalid OTP or email" });
    }
    
    // ✅ LOG LOGIN EVENT
    var ipAddress = LoginLogHelper.GetClientIpAddress(HttpContext);
    var userAgent = LoginLogHelper.GetUserAgent(HttpContext);
    var deviceInfo = LoginLogHelper.GetDeviceInfo(userAgent);
    
    var user = await this.userService.Getbycode(req.Email);
    await this._loginLogService.LogLogin(
        userId: req.Email,
        email: req.Email,
        companyId: user?.CompanyId ?? "COMP00000",
        userRole: user?.Role,
        authMethod: "OTP",
        ipAddress: ipAddress,
        userAgent: userAgent,
        deviceInfo: deviceInfo,
        remarks: "Login via OTP"
    );
    
    return Ok(token);
}
```

#### B. Logging Login Event (Password Authentication)

In `AuthorizeController.cs` - After password verification:

```csharp
[HttpPost("GenerateToken")]
public async Task<IActionResult> GenerateToken([FromBody] UserCred userCred)
{
    var user = await this.context.TblUsers
        .FirstOrDefaultAsync(item => item.Email == userCred.Email);

    if (user != null)
    {
        // Verify password...
        
        // ✅ LOG LOGIN EVENT
        var ipAddress = LoginLogHelper.GetClientIpAddress(HttpContext);
        var userAgent = LoginLogHelper.GetUserAgent(HttpContext);
        var deviceInfo = LoginLogHelper.GetDeviceInfo(userAgent);
        
        await this._loginLogService.LogLogin(
            userId: user.Email,
            email: user.Email,
            companyId: user.CompanyId,
            userRole: user.Role,
            authMethod: "Password",
            ipAddress: ipAddress,
            userAgent: userAgent,
            deviceInfo: deviceInfo,
            remarks: "Login via Email/Password"
        );
        
        var finaltoken = tokenhandler.WriteToken(token);
        
        return Ok(new TokenResponse()
        {
            Token = finaltoken,
            RefreshToken = await this.refresh.GenerateToken(userCred.Email),
            UserRole = user.Role
        });
    }
}
```

#### C. Logging Logout Event

In a new `LogoutController.cs`:

```csharp
[Route("api/[controller]")]
[ApiController]
[Authorize]
public class LogoutController : ControllerBase
{
    private readonly ILoginLogService _loginLogService;
    private readonly ILogger<LogoutController> _logger;
    
    public LogoutController(ILoginLogService loginLogService, ILogger<LogoutController> logger)
    {
        _loginLogService = loginLogService;
        _logger = logger;
    }

    /// <summary>
    /// User logout endpoint
    /// POST: api/logout
    /// Logs the logout event with session duration
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest request)
    {
        try
        {
            if (request?.LogId <= 0)
            {
                return BadRequest(new { Result = "fail", ErrorMessage = "LogId is required" });
            }

            var email = User.FindFirst(ClaimTypes.Email)?.Value;
            _logger.LogInformation($"[LOGOUT] User {email} is logging out, LogId: {request.LogId}");

            var result = await _loginLogService.LogLogout(request.LogId, "User initiated logout");
            
            if (result)
            {
                return Ok(new { Result = "pass", ErrorMessage = "Logout successful" });
            }
            else
            {
                return BadRequest(new { Result = "fail", ErrorMessage = "Failed to log logout" });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError($"[LOGOUT] Error: {ex.Message}");
            return StatusCode(500, new { Result = "fail", ErrorMessage = "Internal server error" });
        }
    }
}

public class LogoutRequest
{
    public long LogId { get; set; }  // From login response
}
```

### 3. Return LogId from Login Response

Modify your `TokenResponse` DTO to include LoginLogId:

```csharp
public class TokenResponse
{
    public string Token { get; set; }
    public string RefreshToken { get; set; }
    public string? UserRole { get; set; }
    public long? LoginLogId { get; set; }  // ✅ Add this for logout tracking
}
```

Update token generation to return LogId:

```csharp
// After LogLogin call
var loginLogId = await this._loginLogService.LogLogin(...);

return Ok(new TokenResponse()
{
    Token = finaltoken,
    RefreshToken = await this.refresh.GenerateToken(userCred.Email),
    UserRole = user.Role,
    LoginLogId = loginLogId  // ✅ Return for client
});
```

### 4. Frontend Integration

#### Store LoginLogId in browser:

```typescript
// In your auth.service.ts or login component
login(email: string, password: string) {
    this.http.post('/api/authorize/generatetoken', { email, password })
        .subscribe((response: any) => {
            localStorage.setItem('token', response.token);
            localStorage.setItem('loginLogId', response.loginLogId);  // ✅ Store LogId
        });
}
```

#### Call logout on app exit:

```typescript
// In your logout service or app component
logout() {
    const loginLogId = localStorage.getItem('loginLogId');
    
    this.http.post('/api/logout', { logId: loginLogId })
        .subscribe(() => {
            localStorage.clear();
            this.router.navigate(['/login']);
        });
}

// Call on window/tab close
@HostListener('window:beforeunload', ['$event'])
unloadNotification($event: any): void {
    this.logout();
}
```

### 5. Available APIs

#### Get My Login History
```
GET /api/loginlog/myhistory?days=30
Authorization: Bearer {token}
```

#### Get Company Login History (Admin only)
```
GET /api/loginlog/company?days=30
Authorization: Bearer {token}
```

#### Get Active Sessions (Super Admin only)
```
GET /api/loginlog/active-sessions
Authorization: Bearer {token}
```

#### Get Login Statistics (Super Admin only)
```
GET /api/loginlog/stats?days=30
Authorization: Bearer {token}
```

#### Get Company Login Statistics (Admin only)
```
GET /api/loginlog/company-stats?days=30
Authorization: Bearer {token}
```

### 6. SQL Queries for Manual Review

#### Check all login history for a user:
```sql
SELECT * FROM tbl_login_log 
WHERE Email = 'user@example.com'
ORDER BY LoginTime DESC
```

#### Get active sessions:
```sql
SELECT * FROM vw_active_sessions
```

#### Get session history with duration:
```sql
SELECT * FROM vw_session_history
WHERE CompanyId = 'COMP1'
ORDER BY LoginTime DESC
```

#### Find suspicious activity (multiple logins in short time):
```sql
SELECT Email, AuthMethod, COUNT(*) as LoginCount, 
       DATEDIFF(MINUTE, MIN(LoginTime), MAX(LoginTime)) as TimeSpanMinutes
FROM tbl_login_log
WHERE LoginTime >= GETUTCDATE() - INTERVAL '1 HOUR'
GROUP BY Email, AuthMethod
HAVING COUNT(*) > 3
ORDER BY LoginCount DESC
```

### 7. Database Cleanup (Optional)

Archive old logs (keep last 90 days):

```sql
-- Backup to archive table (if you have one)
INSERT INTO tbl_login_log_archive
SELECT * FROM tbl_login_log
WHERE LoginTime < DATEADD(DAY, -90, GETUTCDATE())

-- Delete old records
DELETE FROM tbl_login_log
WHERE LoginTime < DATEADD(DAY, -90, GETUTCDATE())
```

### Summary

✅ Login logging automatically captures:
- User email and role
- Company ID
- Authentication method (Password/OTP/Google)
- Login timestamp
- Client IP address
- User agent and device info
- Session duration
- Logout timestamp

This provides complete audit trail of user access patterns!
