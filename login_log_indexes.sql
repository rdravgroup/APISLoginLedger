/* Login-log performance indexes.
   No new columns are required: tbl_login_log already contains the fields used by the API and Angular page.
   Run once against the live store_app database. */

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_tbl_login_log_CompanyId_LoginTime'
      AND object_id = OBJECT_ID(N'dbo.tbl_login_log')
)
BEGIN
    CREATE INDEX IX_tbl_login_log_CompanyId_LoginTime
        ON dbo.tbl_login_log (CompanyId, LoginTime DESC)
        INCLUDE (Email, UserRole, AuthMethod, LogoutTime, SessionDuration, LoginIpAddress, Status, DeviceInfo);
END;
GO

/* Login Log menu and initial super_admin access.
   The UserRole page loads active tbl_menu rows and merges tbl_rolepermission,
   so this row is required before Login Log can be assigned from Angular. */
IF NOT EXISTS (
    SELECT 1 FROM dbo.tbl_menu WHERE code = N'login-log'
)
BEGIN
    INSERT INTO dbo.tbl_menu
        (code, name, status, create_date, update_date, menuicon, displayorder, parentcode)
    VALUES
        (N'login-log', N'Login Activity', 1, GETUTCDATE(), GETUTCDATE(), N'login', 250, NULL);
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM dbo.tbl_rolepermission
    WHERE userrole = N'super_admin' AND menucode = N'login-log'
)
BEGIN
    INSERT INTO dbo.tbl_rolepermission
        (userrole, menucode, haveview, haveadd, haveedit, havedelete)
    VALUES
        (N'super_admin', N'login-log', 1, 0, 0, 0);
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_tbl_login_log_Email_LoginTime'
      AND object_id = OBJECT_ID(N'dbo.tbl_login_log')
)
BEGIN
    CREATE INDEX IX_tbl_login_log_Email_LoginTime
        ON dbo.tbl_login_log (Email, LoginTime DESC)
        INCLUDE (CompanyId, UserRole, AuthMethod, LogoutTime, SessionDuration, LoginIpAddress, Status, DeviceInfo);
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_tbl_login_log_Status_LogoutTime'
      AND object_id = OBJECT_ID(N'dbo.tbl_login_log')
)
BEGIN
    CREATE INDEX IX_tbl_login_log_Status_LogoutTime
        ON dbo.tbl_login_log (Status, LogoutTime)
        INCLUDE (Email, CompanyId, UserRole, AuthMethod, LoginTime, LoginIpAddress, DeviceInfo);
END;
GO
