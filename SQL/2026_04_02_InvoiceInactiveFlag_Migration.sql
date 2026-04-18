-- ================================================================
-- Migration: Add Inactive Flag to Invoice Tables
-- Date: 2026-04-02
-- Description: 
--   1. Add 'is_inactive' column to tbl_Invoice for soft delete functionality
--   2. Add 'is_inactive' column to tbl_sales_productinfo for marking items as inactive
--   3. This implements soft delete pattern: regular users mark as inactive, super_admin can hard delete
--   4. Inactive invoices/items are excluded from normal queries
-- ================================================================

USE [StoreAppDB];  -- Replace with your actual database name
GO

-- ================================================================
-- Step 1: Add is_inactive column to tbl_Invoice table
-- ================================================================
IF NOT EXISTS (
    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS 
    WHERE TABLE_NAME = 'tbl_Invoice' AND COLUMN_NAME = 'is_inactive'
)
BEGIN
    ALTER TABLE [dbo].[tbl_Invoice]
    ADD [is_inactive] BIT NOT NULL DEFAULT 0;
    
    -- Create an index for faster queries filtering by is_inactive
    CREATE NONCLUSTERED INDEX [IX_tbl_Invoice_is_inactive] 
    ON [dbo].[tbl_Invoice]([is_inactive], [company_id], [customer_id]);
    
    PRINT 'Column [is_inactive] added to tbl_Invoice table';
    PRINT 'Index IX_tbl_Invoice_is_inactive created';
END
ELSE
BEGIN
    PRINT 'Column [is_inactive] already exists in tbl_Invoice table';
END
GO

-- ================================================================
-- Step 2: Add is_inactive column to tbl_sales_productinfo table
-- ================================================================
IF NOT EXISTS (
    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS 
    WHERE TABLE_NAME = 'tbl_sales_productinfo' AND COLUMN_NAME = 'is_inactive'
)
BEGIN
    ALTER TABLE [dbo].[tbl_sales_productinfo]
    ADD [is_inactive] BIT NOT NULL DEFAULT 0;
    
    -- Create an index for faster queries filtering by is_inactive
    CREATE NONCLUSTERED INDEX [IX_tbl_sales_productinfo_is_inactive] 
    ON [dbo].[tbl_sales_productinfo]([is_inactive], [invoice_number]);
    
    PRINT 'Column [is_inactive] added to tbl_sales_productinfo table';
    PRINT 'Index IX_tbl_sales_productinfo_is_inactive created';
END
ELSE
BEGIN
    PRINT 'Column [is_inactive] already exists in tbl_sales_productinfo table';
END
GO

-- ================================================================
-- Step 3: Verify the schema changes
-- ================================================================
SELECT 
    TABLE_NAME, 
    COLUMN_NAME, 
    DATA_TYPE, 
    IS_NULLABLE,
    COLUMN_DEFAULT
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_NAME IN ('tbl_Invoice', 'tbl_sales_productinfo')
AND COLUMN_NAME = 'is_inactive'
ORDER BY TABLE_NAME;

PRINT 'Migration completed successfully';
PRINT '========================================';
PRINT 'Summary:';
PRINT '- tbl_Invoice now has is_inactive column (default: 0 = active)';
PRINT '- tbl_sales_productinfo now has is_inactive column (default: 0 = active)';
PRINT '- Indexes created for performance optimization';
PRINT '========================================';
GO
