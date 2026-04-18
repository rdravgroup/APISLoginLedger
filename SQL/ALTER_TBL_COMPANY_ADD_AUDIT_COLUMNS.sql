-- SQL Script to Add Missing Columns to tbl_company Table
-- This script adds audit trail columns and ensures the table schema is complete

-- Add missing columns if they don't exist
ALTER TABLE tbl_company
ADD 
    created_date DATETIME DEFAULT GETDATE(),
    updated_date DATETIME NULL,
    created_by NVARCHAR(100) NULL,
    updated_by NVARCHAR(100) NULL,
    created_ip NVARCHAR(20) NULL,
    updated_ip NVARCHAR(20) NULL;

-- Verify the table structure
-- SELECT COLUMN_NAME, DATA_TYPE, IS_NULLABLE 
-- FROM INFORMATION_SCHEMA.COLUMNS 
-- WHERE TABLE_NAME = 'tbl_company'
-- ORDER BY ORDINAL_POSITION;
