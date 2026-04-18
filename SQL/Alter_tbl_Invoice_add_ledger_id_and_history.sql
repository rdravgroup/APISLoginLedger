-- Add ledger_id to tbl_Invoice and create ledger history table

-- 1) Add ledger_id column to tbl_Invoice if not present
IF NOT EXISTS (
    SELECT * FROM sys.columns 
    WHERE Name = N'ledger_id' AND Object_ID = Object_ID(N'dbo.tbl_Invoice')
)
BEGIN
    ALTER TABLE dbo.tbl_Invoice ADD ledger_id bigint NULL;
    CREATE INDEX IX_tbl_Invoice_ledger_id ON dbo.tbl_Invoice(ledger_id);
END

-- 2) Create tbl_customer_ledger_history to archive deleted/rotated ledger rows
IF NOT EXISTS (
    SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[tbl_customer_ledger_history]') AND type in (N'U')
)
BEGIN
    CREATE TABLE [dbo].[tbl_customer_ledger_history](
        [history_id] [bigint] IDENTITY(1,1) PRIMARY KEY,
        [ledger_id] [bigint] NULL,
        [company_id] [nvarchar](10) NULL,
        [customer_id] [nvarchar](20) NULL,
        [reference_type] [nvarchar](20) NULL,
        [reference_number] [nvarchar](50) NULL,
        [reference_date] [datetime] NULL,
        [debit_amount] [numeric](18,2) NULL,
        [credit_amount] [numeric](18,2) NULL,
        [outstanding_amount] [numeric](18,2) NULL,
        [original_due_date] [datetime] NULL,
        [days_overdue] [int] NULL,
        [ageing_bucket] [nvarchar](10) NULL,
        [description] [nvarchar](500) NULL,
        [notes] [nvarchar](500) NULL,
        [create_date] [datetime] DEFAULT GETUTCDATE(),
        [deleted_date] [datetime] NULL,
        [deleted_by] [nvarchar](20) NULL
    ) ON [PRIMARY];

    CREATE INDEX IX_tbl_customer_ledger_history_ledger_id ON dbo.tbl_customer_ledger_history(ledger_id);
END
