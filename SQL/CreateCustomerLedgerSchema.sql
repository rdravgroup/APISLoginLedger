-- =====================================================================
-- CUSTOMER LEDGER MODULE - SQL SCHEMA
-- Accounts Receivable Tracking System
-- Following store-app-apis schema conventions:
-- - snake_case column names
-- - tbl_ prefix for tables
-- - Audit fields: create_date, update_date, create_by, update_by, create_ip, update_ip
-- - Company-level isolation via company_id
-- - Multi-tenancy support
-- =====================================================================

-- =====================================================================
-- TABLE 1: tbl_customer_ledger
-- Main ledger: every transaction (invoice, payment, adjustment)
-- =====================================================================
CREATE TABLE [dbo].[tbl_customer_ledger](
    [ledger_id] [bigint] IDENTITY(1,1) PRIMARY KEY,
    [company_id] [nvarchar](10) NOT NULL,
    [customer_id] [nvarchar](20) NOT NULL,
    [reference_type] [nvarchar](20) NOT NULL,        -- INVOICE, PAYMENT, CREDIT_NOTE, DEBIT_NOTE, ADJUSTMENT
    [reference_number] [nvarchar](50) NOT NULL,      -- INV-001, REC-001, CN-001, etc
    [reference_date] [datetime] NOT NULL,
    
    -- Amount tracking
    [debit_amount] [numeric](18, 2) DEFAULT 0,       -- Amount owed (invoice/debit)
    [credit_amount] [numeric](18, 2) DEFAULT 0,      -- Amount paid (payment/credit)
    [outstanding_amount] [numeric](18, 2) DEFAULT 0, -- Running balance
    
    -- Due date and ageing
    [original_due_date] [datetime] NOT NULL,
    [days_overdue] [int] DEFAULT 0,
    [ageing_bucket] [nvarchar](10) DEFAULT '0-30',   -- 0-30, 31-60, 61-90, 90+
    
    -- Details
    [description] [nvarchar](500) NULL,
    [notes] [nvarchar](500) NULL,
    
    -- Reconciliation
    [is_reconciled] [bit] DEFAULT 0,
    [reconciled_by] [nvarchar](20) NULL,
    [reconciled_date] [datetime] NULL,
    
    -- Audit fields (6 columns - consistent with your pattern)
    [create_date] [datetime] DEFAULT GETUTCDATE(),
    [update_date] [datetime] NULL,
    [create_by] [nvarchar](20) NULL,
    [update_by] [nvarchar](20) NULL,
    [create_ip] [nvarchar](20) NULL,
    [update_ip] [nvarchar](20) NULL,
    
    -- Soft delete
    [isactive] [bit] DEFAULT 1,
    
    -- NOTE: Foreign key relationships maintained at API level for flexibility
    -- Customer and Company validation performed in application layer (CustomerLedgerService)
    -- Allows for audit trail and soft deletes without cascade constraint issues
) ON [PRIMARY]

-- =====================================================================
-- TABLE 2: tbl_customer_outstanding
-- Denormalized summary for fast queries on outstanding balances
-- =====================================================================
CREATE TABLE [dbo].[tbl_customer_outstanding](
    [outstanding_id] [bigint] IDENTITY(1,1) PRIMARY KEY,
    [company_id] [nvarchar](10) NOT NULL,
    [customer_id] [nvarchar](20) NOT NULL,
    
    -- Amount summary
    [total_invoiced] [numeric](18, 2) DEFAULT 0,     -- Sum of all invoices
    [total_paid] [numeric](18, 2) DEFAULT 0,         -- Sum of all payments
    [outstanding_amount] [numeric](18, 2) DEFAULT 0, -- Balance
    
    -- Ageing summary
    [current_0_30] [numeric](18, 2) DEFAULT 0,
    [overdue_31_60] [numeric](18, 2) DEFAULT 0,
    [overdue_61_90] [numeric](18, 2) DEFAULT 0,
    [overdue_90_plus] [numeric](18, 2) DEFAULT 0,
    
    -- Metrics
    [last_transaction_date] [datetime] NULL,
    [last_payment_date] [datetime] NULL,
    [highest_outstanding] [numeric](18, 2) DEFAULT 0,
    [average_days_to_pay] [int] DEFAULT 0,
    
    [update_date] [datetime] DEFAULT GETUTCDATE(),
    
    -- NOTE: Foreign key relationships maintained at API level (see ICustomerLedgerService)
    -- Company and Customer validation in application layer prevents orphaned records
    CONSTRAINT [UQ_outstanding_customer] UNIQUE([company_id], [customer_id])
) ON [PRIMARY]

-- =====================================================================
-- TABLE 3: tbl_customer_payment
-- Payment receipt tracking with allocation status
-- =====================================================================
CREATE TABLE [dbo].[tbl_customer_payment](
    [payment_id] [bigint] IDENTITY(1,1) PRIMARY KEY,
    [company_id] [nvarchar](10) NOT NULL,
    [customer_id] [nvarchar](20) NOT NULL,
    [payment_number] [nvarchar](50) NOT NULL UNIQUE, -- REC-20260328-001
    [receipt_date] [datetime] NOT NULL,
    [payment_amount] [numeric](18, 2) NOT NULL,
    [payment_method] [nvarchar](20) NOT NULL,        -- CASH, CHEQUE, BANK_TRANSFER, CREDIT_CARD
    
    -- Cheque details (if applicable)
    [cheque_number] [nvarchar](50) NULL,
    [cheque_bank] [nvarchar](100) NULL,
    [cheque_branch] [nvarchar](100) NULL,
    [cheque_date] [datetime] NULL,
    [cheque_cleared_date] [datetime] NULL,
    
    -- Bank transfer details
    [transaction_id] [nvarchar](100) NULL,
    [transaction_date] [datetime] NULL,
    
    -- Allocation tracking
    [allocated_amount] [numeric](18, 2) DEFAULT 0,
    [unallocated_amount] [numeric](18, 2) DEFAULT 0,
    [status] [nvarchar](20) DEFAULT 'PENDING',       -- PENDING, PARTIALLY_ALLOCATED, FULLY_ALLOCATED, CANCELLED
    
    [notes] [nvarchar](500) NULL,
    
    -- Audit fields
    [create_date] [datetime] DEFAULT GETUTCDATE(),
    [update_date] [datetime] NULL,
    [create_by] [nvarchar](20) NULL,
    [update_by] [nvarchar](20) NULL,
    [create_ip] [nvarchar](20) NULL,
    [update_ip] [nvarchar](20) NULL,
    
    [isactive] [bit] DEFAULT 1,
    
    -- NOTE: Relationship validation performed in API (CustomerLedgerService)
    -- Allows payment records to persist even if customer status changes
) ON [PRIMARY]

-- =====================================================================
-- TABLE 4: tbl_payment_allocation
-- Maps payments to invoices (one payment can be split across invoices)
-- =====================================================================
CREATE TABLE [dbo].[tbl_payment_allocation](
    [allocation_id] [bigint] IDENTITY(1,1) PRIMARY KEY,
    [company_id] [nvarchar](10) NOT NULL,
    [customer_id] [nvarchar](20) NOT NULL,
    [payment_number] [nvarchar](50) NOT NULL,        -- FK to tbl_customer_payment
    [invoice_number] [nvarchar](50) NOT NULL,        -- FK to invoice (via tbl_invoice_header)
    [allocated_amount] [numeric](18, 2) NOT NULL,
    [allocation_notes] [nvarchar](255) NULL,
    
    [create_date] [datetime] DEFAULT GETUTCDATE(),
    [create_by] [nvarchar](20) NULL,
    [create_ip] [nvarchar](20) NULL,
    
    -- NOTE: Relationship to payment_number maintained at API level
    -- Allows audit trail preservation without cascade delete issues
) ON [PRIMARY]

-- =====================================================================
-- TABLE 5: tbl_ageing_snapshot
-- Historical ageing report snapshots for trend analysis
-- =====================================================================
CREATE TABLE [dbo].[tbl_ageing_snapshot](
    [snapshot_id] [bigint] IDENTITY(1,1) PRIMARY KEY,
    [company_id] [nvarchar](10) NOT NULL,
    [customer_id] [nvarchar](20) NOT NULL,
    [snapshot_date] [datetime] DEFAULT GETUTCDATE(),
    
    -- Ageing buckets at snapshot date
    [total_current_0_30] [numeric](18, 2),
    [total_overdue_31_60] [numeric](18, 2),
    [total_overdue_61_90] [numeric](18, 2),
    [total_overdue_90_plus] [numeric](18, 2),
    [grand_total] [numeric](18, 2),
    
    [created_by] [nvarchar](20),
    
    -- NOTE: Company reference maintained at API level for historical accuracy
) ON [PRIMARY]

-- =====================================================================
-- INDEXES for Performance Optimization
-- =====================================================================

-- Ledger indexes
CREATE INDEX [IX_tbl_ledger_customer] 
    ON [dbo].[tbl_customer_ledger]([company_id], [customer_id])

CREATE INDEX [IX_tbl_ledger_ref_type] 
    ON [dbo].[tbl_customer_ledger]([reference_type], [isactive])

CREATE INDEX [IX_tbl_ledger_date] 
    ON [dbo].[tbl_customer_ledger]([reference_date])

CREATE INDEX [IX_tbl_ledger_outstanding] 
    ON [dbo].[tbl_customer_ledger]([outstanding_amount]) 
    WHERE [outstanding_amount] > 0

-- Outstanding indexes
CREATE INDEX [IX_tbl_outstanding_company] 
    ON [dbo].[tbl_customer_outstanding]([company_id])

CREATE INDEX [IX_tbl_outstanding_balance] 
    ON [dbo].[tbl_customer_outstanding]([outstanding_amount]) 
    WHERE [outstanding_amount] > 0

-- Payment indexes
CREATE INDEX [IX_tbl_payment_customer] 
    ON [dbo].[tbl_customer_payment]([company_id], [customer_id])

CREATE INDEX [IX_tbl_payment_status] 
    ON [dbo].[tbl_customer_payment]([status], [isactive])

-- Allocation index
CREATE INDEX [IX_tbl_allocation_payment] 
    ON [dbo].[tbl_payment_allocation]([payment_number])

-- =====================================================================
-- VIEWS for Reporting
-- =====================================================================

-- Customer Statement View
CREATE VIEW [dbo].[vw_customer_statement] AS
SELECT 
    L.[ledger_id],
    L.[company_id],
    L.[customer_id],
    C.[Name] AS [customer_name],
    C.[Email] AS [email_id],
    L.[reference_type],
    L.[reference_number],
    L.[reference_date],
    L.[debit_amount],
    L.[credit_amount],
    L.[outstanding_amount],
    L.[original_due_date],
    L.[days_overdue],
    L.[ageing_bucket],
    L.[create_date]
FROM [dbo].[tbl_customer_ledger] L
LEFT JOIN [dbo].[tbl_customer] C ON L.[customer_id] = C.[UniqueKeyID]
WHERE L.[isactive] = 1

-- Ageing Report View
CREATE VIEW [dbo].[vw_ageing_report] AS
SELECT 
    [company_id],
    [customer_id],
    SUM(CASE WHEN [ageing_bucket] = '0-30' THEN [outstanding_amount] ELSE 0 END) AS [current_0_30],
    SUM(CASE WHEN [ageing_bucket] = '31-60' THEN [outstanding_amount] ELSE 0 END) AS [overdue_31_60],
    SUM(CASE WHEN [ageing_bucket] = '61-90' THEN [outstanding_amount] ELSE 0 END) AS [overdue_61_90],
    SUM(CASE WHEN [ageing_bucket] = '90+' THEN [outstanding_amount] ELSE 0 END) AS [overdue_90_plus],
    SUM([outstanding_amount]) AS [total_outstanding],
    MAX([reference_date]) AS [last_transaction_date]
FROM [dbo].[tbl_customer_ledger]
WHERE [isactive] = 1 AND [outstanding_amount] > 0
GROUP BY [company_id], [customer_id]

-- Payment Aging View
CREATE VIEW [dbo].[vw_payment_aging] AS
SELECT 
    CP.[payment_id],
    CP.[company_id],
    CP.[customer_id],
    C.[Name] AS [customer_name],
    CP.[payment_number],
    CP.[receipt_date],
    CP.[payment_amount],
    CP.[payment_method],
    CP.[status],
    DATEDIFF(DAY, CP.[receipt_date], GETUTCDATE()) AS [days_in_system],
    CASE 
        WHEN CP.[status] = 'PENDING' THEN 'Action Required'
        WHEN CP.[status] = 'PARTIALLY_ALLOCATED' THEN 'Partial'
        WHEN CP.[status] = 'FULLY_ALLOCATED' THEN 'Complete'
        ELSE 'Cancelled'
    END AS [status_label]
FROM [dbo].[tbl_customer_payment] CP
LEFT JOIN [dbo].[tbl_customer] C ON CP.[customer_id] = C.[UniqueKeyID]
WHERE CP.[isactive] = 1

-- =====================================================================
-- SETUP SCRIPT - Run if creating new database
-- =====================================================================

-- Insert initial company if needed
-- INSERT INTO [dbo].[tbl_company] (company_id, company_name) VALUES ('COMP1', 'Company 1')

-- Sample data for testing (optional)
-- INSERT INTO [dbo].[tbl_customer_ledger] (
--     company_id, customer_id, reference_type, reference_number, reference_date, 
--     debit_amount, original_due_date, isactive, create_by
-- ) VALUES 
-- ('COMP1', 'CUST001', 'INVOICE', 'INV-2026-001', GETUTCDATE(), 50000.00, 
--  DATEADD(DAY, 30, GETUTCDATE()), 1, 'system')
