# GitHub Copilot Prompts for Angular Login Log Implementation

## Prompt 1: Create Login History Service

```
Create an Angular service called LoginHistoryService that:

1. Implements methods to interact with the backend login log API endpoints:
   - getMyLoginHistory(days: number = 30): Observable<any> - GET /api/loginlog/myhistory
   - getCompanyLoginHistory(days: number = 30): Observable<any> - GET /api/loginlog/company
   - getActiveSessions(): Observable<any> - GET /api/loginlog/active-sessions
   - getLoginStats(days: number = 30): Observable<any> - GET /api/loginlog/stats
   - getCompanyLoginStats(days: number = 30): Observable<any> - GET /api/loginlog/company-stats

2. The service should:
   - Use HttpClient to make API calls
   - Use the API base URL from environment configuration
   - Include proper error handling with try-catch
   - Add logging using a provided logger service
   - Return typed Observable responses with proper typing

3. Add methods to:
   - Format session duration from seconds to readable format (e.g., "2h 30m 45s")
   - Extract device type from user agent string
   - Filter login records by date range
   - Get unique users from login history

Include proper TypeScript interfaces for:
- LoginHistoryRecord (LogId, UserId, Email, CompanyId, UserRole, AuthMethod, LoginTime, LogoutTime, SessionDuration, LoginIpAddress, UserAgent, Status, DeviceInfo)
- LoginStats (TotalLogins, UniqueUsers, ActiveSessions, AverageSessionDuration, LoginsByAuthMethod, LoginsByCompany)
```

## Prompt 2: Implement Logout Functionality

```
Update the existing AuthService in my Angular project to:

1. Store the LoginLogId returned from login response:
   - After successful login (both OTP and password auth), extract the loginLogId from the response
   - Save loginLogId to localStorage with key 'loginLogId'
   - Also save to a BehaviorSubject for reactive use: loginLogId$

2. Create a logout() method that:
   - Retrieves the stored loginLogId from localStorage
   - Calls POST /api/logout with request body { logId: loginLogId }
   - On success: clear all auth tokens, clear localStorage, emit logout event
   - On error: log the error but still clear local auth data
   - Returns an Observable<any>

3. Modify the login response handling:
   - Extract TokenResponse which now contains loginLogId property
   - Store loginLogId before clearing other data

4. Create a method getCurrentLoginLogId(): string that returns the stored loginLogId

5. Handle edge cases:
   - If loginLogId is missing/null, still allow logout (just clear local data)
   - Add a loginLogId$ observable that other components can subscribe to
```

## Prompt 3: Create Login History Component

```
Create an Angular component called LoginHistoryComponent that displays:

1. Component Structure:
   - Selector: app-login-history
   - Location: src/app/components/login-history/ (or appropriate path)
   - Standalone component or module-based as per your project structure

2. Features:
   - Display table of login history with columns:
     * Login Time (formatted to readable date/time)
     * Logout Time (formatted, or "Still Logged In" if null)
     * Session Duration (formatted as human-readable, e.g., "2 hours 30 minutes")
     * Auth Method (Password, OTP, Google)
     * IP Address
     * Device Info
     * Status (Active, LoggedOut, Expired)
   
   - Add filters:
     * Days dropdown (7, 14, 30, 60, 90)
     * Auth method filter (all, Password, OTP, Google)
     * Status filter (all, Active, LoggedOut, Expired)
   
   - Add features:
     * Search by IP address
     * Sort by date (newest first)
     * Pagination (10, 25, 50 items per page)
     * Export table to CSV
     * Refresh button to reload data

3. Component Logic:
   - In ngOnInit: load user's login history using LoginHistoryService
   - Handle loading state (show spinner while fetching)
   - Handle error state (show error message)
   - Implement filter and search methods
   - Format timestamps using Angular's DatePipe
   - Highlight current session differently (green background)

4. Template:
   - Use Material Design or Bootstrap for UI (match your project)
   - Responsive design for mobile
   - Show "No data available" message when empty
   - Show session duration in seconds converted to readable format

5. Style:
   - Highlight suspicious activity (multiple logins in short time frame)
   - Color code by auth method (green for Password, blue for OTP, orange for Google)
```

## Prompt 4: Create Active Sessions Component (Admin Only)

```
Create an Angular component called ActiveSessionsComponent that:

1. Component Details:
   - Selector: app-active-sessions
   - Route: /admin/active-sessions (or /dashboard/active-sessions)
   - OnlyAccessible to admin and super_admin roles

2. Display:
   - Table showing all active sessions with columns:
     * User Email
     * Company ID
     * User Role
     * Login Time
     * Active Duration (calculate from LoginTime to now)
     * IP Address
     * Device Info
     * Auth Method
     * Last Activity (if available)
   
   - Statistics cards:
     * Total Active Sessions (count)
     * Most Active User
     * Most Common Auth Method
     * Most Common Device Type

3. Features:
   - Real-time updates: refresh every 30 seconds using timer/interval
   - Force logout button for each session (if enabled)
   - Filter by company
   - Filter by user role
   - Search by email/IP
   - Auto-refresh toggle

4. Security:
   - Only show to admin/super_admin
   - Log all accesses to session viewing
   - Show warning if user tries to view without permission

5. Template:
   - Update timestamp to show actual duration (e.g., "Active for 2 hours 15 minutes")
   - Show visual indicator for active sessions (green dot/badge)
   - Highlight very long sessions (>8 hours) in yellow
```

## Prompt 5: Create Login Statistics Dashboard

```
Create an Angular component called LoginStatisticsComponent that:

1. Component:
   - Selector: app-login-statistics
   - Admin/Super-admin only
   - Display statistics for login activity

2. Key Metrics to Display:
   - Total Logins (in selected period)
   - Unique Users
   - Active Sessions
   - Average Session Duration
   - Login Success Rate (if tracked)
   - Most Active Company
   - Most Used Auth Method

3. Charts (using Chart.js or another charting library):
   - Line chart: Logins over time (daily)
   - Pie chart: Auth method distribution
   - Bar chart: Logins by company
   - Pie chart: Top 5 logged-in users
   - Line chart: Average session duration trend

4. Filters:
   - Date range picker (Last 7 days, 30 days, 90 days, custom range)
   - Company filter
   - Auth method filter

5. Features:
   - Export data as CSV
   - Export charts as images
   - Refresh data button
   - Show loading spinner while fetching

6. Data Insights:
   - Highlight unusual patterns (e.g., "30 logins from one user in 1 hour")
   - Show peak login times
   - Show geographic distribution of IPs (if GeoIP enabled)
```

## Prompt 6: Update Auth Interceptor

```
Update the HTTP interceptor in my Angular project to:

1. After successful login response:
   - Check if response contains loginLogId
   - Store loginLogId using: localStorage.setItem('loginLogId', response.loginLogId)
   - Also emit to AuthService.loginLogId$ subject
   - Log the stored ID for debugging

2. Add logout handling in error interceptor:
   - If 401 Unauthorized error occurs, assume session expired
   - Call AuthService.logout() to clean up local data
   - Redirect to login page

3. Request Interceptor:
   - Always attach Authorization header with Bearer token
   - Attach X-Client-IP header with client IP if available
   - Attach User-Agent to headers for backend logging

4. Response Interceptor:
   - Check for loginLogId in response
   - If present and different from stored ID, update localStorage
   - Log any security-related responses
```

## Prompt 7: Add Logout on App Close

```
Create/update a service that handles logout when:

1. Browser/tab is closed:
   - Listen to window beforeunload event
   - Call AuthService.logout() to record logout in backend
   - Clear localStorage
   - Prevent navigation until logout is complete (if possible)

2. Session timeout:
   - Create idle timer that detects inactivity
   - After 15 minutes of inactivity, show warning dialog
   - After 30 minutes, auto-logout
   - On logout: call AuthService.logout()

3. Manual logout:
   - Add logout button to navigation/header component
   - Call AuthService.logout() on click
   - Show success message
   - Redirect to login

4. Multiple tab management:
   - Detect logout in other tabs using localStorage events
   - Auto-logout current tab if another tab logs out
   - Keep all tabs in sync using BroadcastChannel or localStorage events
```

## Prompt 8: Update Login Components

```
Update the login/OTP components in your Angular project to:

1. Login with Password Component:
   - After successful response, store the loginLogId
   - Show success message: "Logged in successfully"
   - Redirect to dashboard
   - Handle loginLogId from response.loginLogId

2. Login with OTP Component:
   - After OTP verification success, store the loginLogId
   - Show success message: "Login successful"
   - Navigate to appropriate dashboard
   - Handle loginLogId from response.loginLogId

3. Both components should:
   - Display auth method being used
   - Show login timestamp
   - Show current device info
   - Show IP address (if available from backend)
   - Ask for "Remember this device" checkbox (optional)

4. Error handling:
   - Show error if loginLogId is not in response
   - Log the error for debugging
   - Still allow login to proceed (gracefully degrade)
```

## Usage Instructions

1. **For each prompt:**
   - Copy the prompt text
   - In VS Code, open your Angular project
   - Open any relevant file (e.g., src/app/services for service prompts)
   - Press `Ctrl+I` (or `Cmd+I` on Mac) to open GitHub Copilot chat
   - Paste the prompt
   - Copilot will generate the code
   - Review and adjust as needed

2. **Order of Implementation:**
   - Prompt 1: LoginHistoryService (core service)
   - Prompt 2: Update AuthService with logout
   - Prompt 8: Update login components
   - Prompt 6: Update interceptors
   - Prompt 7: App close/timeout handling
   - Prompt 3: Login History Component
   - Prompt 4: Active Sessions Component (admin)
   - Prompt 5: Login Statistics Dashboard (admin)

3. **Testing:**
   - Test login with both password and OTP
   - Verify loginLogId is stored
   - Test logout and verify backend call is made
   - View login history in your new component
   - Verify all filters work
   - Test admin dashboards

4. **Tips for Copilot:**
   - If code isn't exactly what you want, ask for refinements
   - Example: "Add a filter by IP address range"
   - Example: "Make the table sortable by clicking headers"
   - Example: "Add a visual timeline view of login activity"
   - Example: "Create a summary card showing total logins today"
```

## Quick Copy-Paste Template

If you want to customize prompts, use this template:

```
Create/Update [ANGULAR_COMPONENT_OR_SERVICE] that:

1. [KEY_FEATURE_1]
2. [KEY_FEATURE_2]
3. [KEY_FEATURE_3]

The [ENTITY] should:
- [Requirement 1]
- [Requirement 2]
- [Requirement 3]

Include:
- [Include 1]
- [Include 2]
- [Include 3]

Use:
- [Technology 1]
- [Technology 2]
- [Technology 3]
```

---

## Need Help?

If Copilot generates code that doesn't fit your needs:

1. **Ask for specific styling:**
   - "Use Material Design (or Bootstrap/Tailwind)"
   - "Make it responsive mobile-first"
   - "Add dark mode support"

2. **Ask for specific patterns:**
   - "Use signals instead of BehaviorSubject"
   - "Make it a standalone component"
   - "Use OnPush change detection"
   - "Add RxJS operators like debounceTime and distinctUntilChanged"

3. **Ask for specific features:**
   - "Add export to Excel"
   - "Add real-time updates using SignalR"
   - "Add pagination using server-side data"
   - "Add infinite scroll"

4. **Ask for specific architecture:**
   - "Follow the smart/dumb component pattern"
   - "Use NgRx for state management"
   - "Create a facade pattern service"

Good luck with your implementation! 🚀
