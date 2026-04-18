-- ========================================================================
-- Additional SQL Script to Extend Remaining Audit Columns to 35 Characters
-- Date: 16-04-2026
-- Purpose: Extend created_by and updated_by columns that were missed
-- ========================================================================

USE [store_app]
GO

-- ========================================================================
-- SECTION 1: Extend CREATED_BY and UPDATED_BY columns to nvarchar(35)
-- ========================================================================

-- Table: tbl_ageing_snapshot
ALTER TABLE [dbo].[tbl_ageing_snapshot]
ALTER COLUMN [created_by] [nvarchar](35) NULL;
GO

-- Note: tbl_company already has created_by and updated_by at nvarchar(100)
-- which exceeds the 35 character requirement, so no change needed

-- ========================================================================
-- SECTION 2: Verification Query
-- ========================================================================

PRINT '===== VERIFICATION: ALL Audit Columns ====='
SELECT 
    TABLE_NAME,
    COLUMN_NAME,
    DATA_TYPE,
    CHARACTER_MAXIMUM_LENGTH
FROM INFORMATION_SCHEMA.COLUMNS
WHERE (COLUMN_NAME IN ('create_by', 'update_by', 'created_by', 'updated_by'))
  AND TABLE_SCHEMA = 'dbo'
ORDER BY TABLE_NAME, COLUMN_NAME;

-- ========================================================================
-- SUMMARY OF ADDITIONAL CHANGES
-- ========================================================================
-- 
-- TABLES WITH COLUMNS EXTENDED:
-- - tbl_ageing_snapshot: created_by (20 → 35)
--
-- TABLES ALREADY ADEQUATE:
-- - tbl_company: created_by (100), updated_by (100) - Already sufficient
--
-- FINAL STATUS:
-- All audit columns (create_by, update_by, created_by, updated_by) 
-- are now set to 35+ characters across the database
--
-- ========================================================================
