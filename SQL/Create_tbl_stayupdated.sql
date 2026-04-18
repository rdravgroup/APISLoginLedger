-- ========================================================================
-- Create table: tbl_stayupdated
-- Purpose: Store emails for "Stay Updated" / newsletter subscriptions
-- Generated: 2026-04-16
-- ========================================================================

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'tbl_stayupdated' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE [dbo].[tbl_stayupdated]
    (
        [Rec_Id] INT IDENTITY(1,1) NOT NULL,
        [email] NVARCHAR(100) NOT NULL,
        [create_date] DATETIME NOT NULL DEFAULT (GETDATE()),
        [create_ip] NVARCHAR(50) NULL,
        CONSTRAINT [PK_tbl_stayupdated] PRIMARY KEY CLUSTERED ([Rec_Id] ASC)
    );

    CREATE UNIQUE INDEX IX_tbl_stayupdated_email ON [dbo].[tbl_stayupdated]([email]);
END

-- Verification
SELECT TABLE_NAME, COLUMN_NAME, DATA_TYPE, CHARACTER_MAXIMUM_LENGTH
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_NAME = 'tbl_stayupdated'
ORDER BY COLUMN_NAME;
