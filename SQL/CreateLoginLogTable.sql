-- =============================================
-- Login Log Table for Tracking User Activities
-- This table records all login and logout events
-- =============================================

-- Create Login Log Table
CREATE TABLE [dbo].[tbl_login_log](
	[LogId] [bigint] IDENTITY(1,1) PRIMARY KEY,
	[UserId] [nvarchar](100) NOT NULL,           -- Email or Username
	[Email] [nvarchar](255) NOT NULL,            -- User Email
	[CompanyId] [nvarchar](50) NOT NULL,         -- Company ID
	[UserRole] [nvarchar](50) NULL,              -- User Role (admin, guest, etc)
	[AuthMethod] [nvarchar](50) NOT NULL,        -- Authentication method: Password, OTP, Google
	[LoginTime] [datetime] NOT NULL,             -- Login timestamp (UTC)
	[LogoutTime] [datetime] NULL,                -- Logout timestamp (UTC) - NULL if still logged in
	[SessionDuration] [int] NULL,                -- Session duration in seconds
	[LoginIpAddress] [nvarchar](45) NOT NULL,    -- IP Address (IPv4 or IPv6)
	[UserAgent] [nvarchar](500) NULL,            -- Browser/Device User Agent
	[Status] [nvarchar](20) DEFAULT 'Active',    -- Active, LoggedOut, Expired, Forced
	[DeviceInfo] [nvarchar](255) NULL,           -- Device information
	[Remarks] [nvarchar](500) NULL,              -- Additional remarks/notes
	[CreatedAt] [datetime] DEFAULT GETUTCDATE()
) ON [PRIMARY]

-- Create indexes for better query performance
CREATE INDEX [IX_tbl_login_log_UserId] ON [dbo].[tbl_login_log]([UserId])
CREATE INDEX [IX_tbl_login_log_Email] ON [dbo].[tbl_login_log]([Email])
CREATE INDEX [IX_tbl_login_log_CompanyId] ON [dbo].[tbl_login_log]([CompanyId])
CREATE INDEX [IX_tbl_login_log_LoginTime] ON [dbo].[tbl_login_log]([LoginTime])
CREATE INDEX [IX_tbl_login_log_Status] ON [dbo].[tbl_login_log]([Status])

-- Create a view for active sessions
CREATE VIEW [dbo].[vw_active_sessions] AS
SELECT 
	LogId,
	UserId,
	Email,
	CompanyId,
	UserRole,
	AuthMethod,
	LoginTime,
	DATEDIFF(MINUTE, LoginTime, GETUTCDATE()) AS [ActiveMinutes],
	LoginIpAddress,
	UserAgent,
	Status
FROM [dbo].[tbl_login_log]
WHERE Status = 'Active' AND LogoutTime IS NULL

-- Create a view for session history
CREATE VIEW [dbo].[vw_session_history] AS
SELECT 
	LogId,
	UserId,
	Email,
	CompanyId,
	UserRole,
	AuthMethod,
	LoginTime,
	LogoutTime,
	CASE 
		WHEN LogoutTime IS NOT NULL THEN DATEDIFF(SECOND, LoginTime, LogoutTime)
		ELSE NULL
	END AS [SessionDurationSeconds],
	LoginIpAddress,
	UserAgent,
	Status,
	CreatedAt
FROM [dbo].[tbl_login_log]
ORDER BY LoginTime DESC

-- Insert sample data (optional - for testing)
-- INSERT INTO [dbo].[tbl_login_log] (UserId, Email, CompanyId, UserRole, AuthMethod, LoginTime, LoginIpAddress, Status)
-- VALUES (N'user@example.com', N'user@example.com', N'COMP1', N'guest', N'OTP', GETUTCDATE(), N'192.168.1.1', N'Active')
