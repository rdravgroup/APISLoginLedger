-- ========================================================================
-- Create table: tbl_broadcast
-- Purpose: Record broadcast events and metrics for Stay Updated/newsletter
-- Generated: 2026-04-16
-- ========================================================================

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'tbl_broadcast' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE [dbo].[tbl_broadcast]
    (
        [Rec_Id] INT IDENTITY(1,1) NOT NULL,
        [subject] NVARCHAR(200) NOT NULL,
        [body] NVARCHAR(MAX) NULL,
        [created_date] DATETIME NOT NULL DEFAULT (GETDATE()),
        [created_by] NVARCHAR(100) NULL,
        [total_recipients] INT NULL,
        [success_count] INT NULL,
        [failure_count] INT NULL,
        [duration_ms] INT NULL,
        [error_summary] NVARCHAR(2000) NULL,
        CONSTRAINT [PK_tbl_broadcast] PRIMARY KEY CLUSTERED ([Rec_Id] ASC)
    );
END

-- Verification
SELECT TABLE_NAME, COLUMN_NAME, DATA_TYPE, CHARACTER_MAXIMUM_LENGTH
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_NAME = 'tbl_broadcast'
ORDER BY COLUMN_NAME;
