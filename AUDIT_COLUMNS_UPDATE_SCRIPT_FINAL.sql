-- ========================================================================
-- SQL Script to Extend Audit Column Lengths to 35 Characters
-- Date: 15-04-2026
-- Purpose: Extend create_by, update_by, created_by columns ONLY
-- ========================================================================

USE [store_app]
GO

-- ========================================================================
-- SECTION 1: Extend CREATE_BY and UPDATE_BY columns to nvarchar(35)
-- ========================================================================

-- Table: tbl_customer_ledger
ALTER TABLE [dbo].[tbl_customer_ledger]
ALTER COLUMN [create_by] [nvarchar](35) NULL;
GO

ALTER TABLE [dbo].[tbl_customer_ledger]
ALTER COLUMN [update_by] [nvarchar](35) NULL;
GO

-- Table: tbl_customer_ledger_history
ALTER TABLE [dbo].[tbl_customer_ledger_history]
ALTER COLUMN [create_by] [nvarchar](35) NULL;
GO

ALTER TABLE [dbo].[tbl_customer_ledger_history]
ALTER COLUMN [update_by] [nvarchar](35) NULL;
GO

-- Table: tbl_Invoice
ALTER TABLE [dbo].[tbl_Invoice]
ALTER COLUMN [create_by] [varchar](35) NULL;
GO

ALTER TABLE [dbo].[tbl_Invoice]
ALTER COLUMN [update_by] [varchar](35) NULL;
GO

-- Table: tbl_payment_allocation
ALTER TABLE [dbo].[tbl_payment_allocation]
ALTER COLUMN [create_by] [nvarchar](35) NULL;
GO

-- Table: tbl_sales_productinfo
ALTER TABLE [dbo].[tbl_sales_productinfo]
ALTER COLUMN [create_by] [varchar](35) NULL;
GO

ALTER TABLE [dbo].[tbl_sales_productinfo]
ALTER COLUMN [update_by] [varchar](35) NULL;
GO

-- Table: tbl_customer_payment
ALTER TABLE [dbo].[tbl_customer_payment]
ALTER COLUMN [create_by] [nvarchar](35) NULL;
GO

ALTER TABLE [dbo].[tbl_customer_payment]
ALTER COLUMN [update_by] [nvarchar](35) NULL;
GO

-- ========================================================================
-- SECTION 2: Verification Queries
-- ========================================================================

-- Run these queries to verify the changes were applied:

PRINT '===== VERIFICATION: Audit Columns Extended to 35 chars ====='
SELECT 
    TABLE_NAME,
    COLUMN_NAME,
    DATA_TYPE,
    CHARACTER_MAXIMUM_LENGTH
FROM INFORMATION_SCHEMA.COLUMNS
WHERE (COLUMN_NAME IN ('create_by', 'update_by', 'created_by', 'updated_by'))
  AND TABLE_SCHEMA = 'dbo'
ORDER BY TABLE_NAME, COLUMN_NAME;

PRINT ''
PRINT '===== VERIFICATION: IP Columns Remain at 20 chars ====='
SELECT 
    TABLE_NAME,
    COLUMN_NAME,
    DATA_TYPE,
    CHARACTER_MAXIMUM_LENGTH
FROM INFORMATION_SCHEMA.COLUMNS
WHERE (COLUMN_NAME IN ('create_ip', 'update_ip'))
  AND TABLE_SCHEMA = 'dbo'
ORDER BY TABLE_NAME, COLUMN_NAME;

-- ========================================================================
-- SUMMARY OF CHANGES
-- ========================================================================
-- 
-- AUDIT COLUMNS EXTENDED (to 35 characters):
-- - create_by
-- - update_by
-- - created_by
-- 
-- IP ADDRESS COLUMNS (NO CHANGE - remain at 20 characters):
-- - create_ip
-- - update_ip
--
-- TABLES AFFECTED: 8 tables
-- - tbl_customer_ledger
-- - tbl_customer_ledger_history
-- - tbl_Invoice
-- - tbl_sales_productinfo
-- - tbl_payment_allocation
-- - tbl_customer_payment
--
-- ========================================================================
