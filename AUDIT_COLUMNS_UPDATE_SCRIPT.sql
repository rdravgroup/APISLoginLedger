-- ========================================================================
-- SQL Script to Extend Audit Column Lengths to 35 Characters
-- Date: 15-04-2026
-- Purpose: Extend create_by, update_by, created_by, updated_by, create_ip, update_ip columns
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
ALTER COLUMN [create_by] [nvarchar](35) NULL;
GO

ALTER TABLE [dbo].[tbl_Invoice]
ALTER COLUMN [update_by] [nvarchar](35) NULL;
GO

-- Table: tbl_payment_allocation
ALTER TABLE [dbo].[tbl_payment_allocation]
ALTER COLUMN [create_by] [nvarchar](35) NULL;
GO

-- Table: tbl_sales_productinfo
ALTER TABLE [dbo].[tbl_sales_productinfo]
ALTER COLUMN [create_by] [nvarchar](35) NULL;
GO

ALTER TABLE [dbo].[tbl_sales_productinfo]
ALTER COLUMN [update_by] [nvarchar](35) NULL;
GO

-- Table: tbl_ageing_snapshot (if it has create_by/update_by)
ALTER TABLE [dbo].[tbl_ageing_snapshot]
ALTER COLUMN [create_by] [nvarchar](35) NULL;
GO

ALTER TABLE [dbo].[tbl_ageing_snapshot]
ALTER COLUMN [update_by] [nvarchar](35) NULL;
GO

-- Table: tbl_customer_payment
ALTER TABLE [dbo].[tbl_customer_payment]
ALTER COLUMN [create_by] [nvarchar](35) NULL;
GO

ALTER TABLE [dbo].[tbl_customer_payment]
ALTER COLUMN [update_by] [nvarchar](35) NULL;
GO

-- Table: tbl_tempuser
ALTER TABLE [dbo].[tbl_tempuser]
ALTER COLUMN [created_by] [nvarchar](35) NULL;
GO

-- ========================================================================
-- SECTION 2: Extend IP Address Columns to nvarchar(45) 
-- (Standard for IPv6 support which requires max 45 characters)
-- ========================================================================

-- Table: tbl_customer_ledger
ALTER TABLE [dbo].[tbl_customer_ledger]
ALTER COLUMN [create_ip] [nvarchar](45) NULL;
GO

ALTER TABLE [dbo].[tbl_customer_ledger]
ALTER COLUMN [update_ip] [nvarchar](45) NULL;
GO

-- Table: tbl_customer_ledger_history
ALTER TABLE [dbo].[tbl_customer_ledger_history]
ALTER COLUMN [create_ip] [nvarchar](45) NULL;
GO

ALTER TABLE [dbo].[tbl_customer_ledger_history]
ALTER COLUMN [update_ip] [nvarchar](45) NULL;
GO

-- Table: tbl_Invoice
ALTER TABLE [dbo].[tbl_Invoice]
ALTER COLUMN [create_ip] [nvarchar](45) NULL;
GO

ALTER TABLE [dbo].[tbl_Invoice]
ALTER COLUMN [update_ip] [nvarchar](45) NULL;
GO

-- Table: tbl_Category
ALTER TABLE [dbo].[tbl_Category]
ALTER COLUMN [create_ip] [nvarchar](45) NULL;
GO

ALTER TABLE [dbo].[tbl_Category]
ALTER COLUMN [update_ip] [nvarchar](45) NULL;
GO

-- Table: tbl_company
ALTER TABLE [dbo].[tbl_company]
ALTER COLUMN [create_ip] [nvarchar](45) NULL;
GO

ALTER TABLE [dbo].[tbl_company]
ALTER COLUMN [update_ip] [nvarchar](45) NULL;
GO

-- Table: tbl_company_declaration
ALTER TABLE [dbo].[tbl_company_declaration]
ALTER COLUMN [create_ip] [nvarchar](45) NULL;
GO

ALTER TABLE [dbo].[tbl_company_declaration]
ALTER COLUMN [update_ip] [nvarchar](45) NULL;
GO

-- Table: tbl_designation
ALTER TABLE [dbo].[tbl_designation]
ALTER COLUMN [create_ip] [nvarchar](45) NULL;
GO

ALTER TABLE [dbo].[tbl_designation]
ALTER COLUMN [update_ip] [nvarchar](45) NULL;
GO

-- Table: tbl_employee
ALTER TABLE [dbo].[tbl_employee]
ALTER COLUMN [create_ip] [nvarchar](45) NULL;
GO

ALTER TABLE [dbo].[tbl_employee]
ALTER COLUMN [update_ip] [nvarchar](45) NULL;
GO

-- Table: tbl_Measurement
ALTER TABLE [dbo].[tbl_Measurement]
ALTER COLUMN [create_ip] [nvarchar](45) NULL;
GO

ALTER TABLE [dbo].[tbl_Measurement]
ALTER COLUMN [update_ip] [nvarchar](45) NULL;
GO

-- Table: tbl_menu
ALTER TABLE [dbo].[tbl_menu]
ALTER COLUMN [create_ip] [nvarchar](45) NULL;
GO

ALTER TABLE [dbo].[tbl_menu]
ALTER COLUMN [update_ip] [nvarchar](45) NULL;
GO

-- Table: tbl_payment_allocation
ALTER TABLE [dbo].[tbl_payment_allocation]
ALTER COLUMN [create_ip] [nvarchar](45) NULL;
GO

-- Table: Tbl_product
ALTER TABLE [dbo].[Tbl_product]
ALTER COLUMN [create_ip] [nvarchar](45) NULL;
GO

ALTER TABLE [dbo].[Tbl_product]
ALTER COLUMN [update_ip] [nvarchar](45) NULL;
GO

-- Table: tbl_rolepermission
ALTER TABLE [dbo].[tbl_rolepermission]
ALTER COLUMN [create_ip] [nvarchar](45) NULL;
GO

ALTER TABLE [dbo].[tbl_rolepermission]
ALTER COLUMN [update_ip] [nvarchar](45) NULL;
GO

-- Table: tbl_sales_productinfo
ALTER TABLE [dbo].[tbl_sales_productinfo]
ALTER COLUMN [create_ip] [nvarchar](45) NULL;
GO

ALTER TABLE [dbo].[tbl_sales_productinfo]
ALTER COLUMN [update_ip] [nvarchar](45) NULL;
GO

-- Table: tbl_refreshtoken
ALTER TABLE [dbo].[tbl_refreshtoken]
ALTER COLUMN [create_ip] [nvarchar](45) NULL;
GO

-- Table: tbl_ageing_snapshot
ALTER TABLE [dbo].[tbl_ageing_snapshot]
ALTER COLUMN [create_ip] [nvarchar](45) NULL;
GO

ALTER TABLE [dbo].[tbl_ageing_snapshot]
ALTER COLUMN [update_ip] [nvarchar](45) NULL;
GO

-- Table: tbl_customer_payment
ALTER TABLE [dbo].[tbl_customer_payment]
ALTER COLUMN [create_ip] [nvarchar](45) NULL;
GO

ALTER TABLE [dbo].[tbl_customer_payment]
ALTER COLUMN [update_ip] [nvarchar](45) NULL;
GO

-- Table: tbl_tempuser
ALTER TABLE [dbo].[tbl_tempuser]
ALTER COLUMN [create_ip] [nvarchar](45) NULL;
GO

ALTER TABLE [dbo].[tbl_tempuser]
ALTER COLUMN [update_ip] [nvarchar](45) NULL;
GO

-- ========================================================================
-- SECTION 3: Verification Queries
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
ORDER BY TABLE_NAME, COLUMN_NAME;

PRINT ''
PRINT '===== VERIFICATION: IP Columns Extended to 45 chars ====='
SELECT 
    TABLE_NAME,
    COLUMN_NAME,
    DATA_TYPE,
    CHARACTER_MAXIMUM_LENGTH
FROM INFORMATION_SCHEMA.COLUMNS
WHERE (COLUMN_NAME IN ('create_ip', 'update_ip'))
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
-- IP ADDRESS COLUMNS EXTENDED (to 45 characters for IPv6):
-- - create_ip
-- - update_ip
--
-- TABLES AFFECTED: 20+ tables including:
-- - tbl_customer_ledger
-- - tbl_customer_ledger_history
-- - tbl_Invoice
-- - tbl_sales_productinfo
-- - tbl_payment_allocation
-- - tbl_ageing_snapshot
-- - tbl_customer_payment
-- - tbl_tempuser
-- - And additional metadata tables
--
-- ========================================================================
