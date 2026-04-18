-- ========================================================================
-- Alter table: tbl_stayupdated
-- Purpose: Add nullable first_name column to store subscriber's first name
-- Generated: 2026-04-16
-- ========================================================================

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'tbl_stayupdated' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    IF COL_LENGTH('dbo.tbl_stayupdated', 'first_name') IS NULL
    BEGIN
        ALTER TABLE dbo.tbl_stayupdated ADD first_name NVARCHAR(150) NULL;
    END
END

-- Optional: populate first_name with the email local-part for existing rows (best-effort)
UPDATE dbo.tbl_stayupdated
SET first_name = LEFT(email, CHARINDEX('@', email) - 1)
WHERE first_name IS NULL AND CHARINDEX('@', email) > 1;

-- Verification
SELECT TABLE_NAME, COLUMN_NAME, DATA_TYPE, CHARACTER_MAXIMUM_LENGTH
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_NAME = 'tbl_stayupdated'
ORDER BY COLUMN_NAME;
