SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.tbl_sales_return', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.tbl_sales_return
    (
        return_no NVARCHAR(30) NOT NULL CONSTRAINT PK_tbl_sales_return PRIMARY KEY,
        company_id NVARCHAR(20) NOT NULL,
        customer_id NVARCHAR(20) NOT NULL,
        invoice_number NVARCHAR(20) NOT NULL,
        return_date DATETIME NOT NULL,
        return_type NVARCHAR(20) NOT NULL CONSTRAINT DF_tbl_sales_return_type DEFAULT N'credit',
        reason NVARCHAR(500) NULL,
        status NVARCHAR(20) NOT NULL CONSTRAINT DF_tbl_sales_return_status DEFAULT N'approved',
        subtotal DECIMAL(18,2) NOT NULL,
        total_gst_amount DECIMAL(18,2) NOT NULL,
        grand_total DECIMAL(18,2) NOT NULL,
        credit_note_no NVARCHAR(30) NULL,
        remark NVARCHAR(500) NULL,
        create_by NVARCHAR(100) NULL,
        create_date DATETIME NOT NULL,
        create_ip NVARCHAR(45) NULL,
        refund_date DATETIME NULL,
        payment_mode NVARCHAR(30) NULL,
        bank_name NVARCHAR(100) NULL,
        bank_ref NVARCHAR(100) NULL,
        cheque_no NVARCHAR(50) NULL,
        cheque_date DATETIME NULL,
        CONSTRAINT CK_tbl_sales_return_amounts CHECK
            (subtotal >= 0 AND total_gst_amount >= 0 AND grand_total >= 0),
        CONSTRAINT CK_tbl_sales_return_type CHECK
            (return_type IN (N'credit', N'refund'))
    );
END;

IF COL_LENGTH(N'dbo.tbl_sales_return', N'refund_date') IS NULL
    ALTER TABLE dbo.tbl_sales_return ADD refund_date DATETIME NULL;
IF COL_LENGTH(N'dbo.tbl_sales_return', N'payment_mode') IS NULL
    ALTER TABLE dbo.tbl_sales_return ADD payment_mode NVARCHAR(30) NULL;
IF COL_LENGTH(N'dbo.tbl_sales_return', N'bank_name') IS NULL
    ALTER TABLE dbo.tbl_sales_return ADD bank_name NVARCHAR(100) NULL;
IF COL_LENGTH(N'dbo.tbl_sales_return', N'bank_ref') IS NULL
    ALTER TABLE dbo.tbl_sales_return ADD bank_ref NVARCHAR(100) NULL;
IF COL_LENGTH(N'dbo.tbl_sales_return', N'cheque_no') IS NULL
    ALTER TABLE dbo.tbl_sales_return ADD cheque_no NVARCHAR(50) NULL;
IF COL_LENGTH(N'dbo.tbl_sales_return', N'cheque_date') IS NULL
    ALTER TABLE dbo.tbl_sales_return ADD cheque_date DATETIME NULL;

IF OBJECT_ID(N'dbo.tbl_sales_return_item', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.tbl_sales_return_item
    (
        rec_id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_tbl_sales_return_item PRIMARY KEY,
        return_no NVARCHAR(30) NOT NULL,
        product_id NVARCHAR(50) NOT NULL,
        product_name NVARCHAR(300) NULL,
        quantity DECIMAL(18,3) NOT NULL,
        rate DECIMAL(18,4) NOT NULL,
        taxable_amount DECIMAL(18,2) NOT NULL,
        gst_rate DECIMAL(5,2) NOT NULL,
        gst_amount DECIMAL(18,2) NOT NULL,
        total_amount DECIMAL(18,2) NOT NULL,
        CONSTRAINT FK_tbl_sales_return_item_header FOREIGN KEY (return_no)
            REFERENCES dbo.tbl_sales_return(return_no),
        CONSTRAINT CK_tbl_sales_return_item_amounts CHECK
            (quantity > 0 AND rate >= 0 AND taxable_amount >= 0 AND gst_amount >= 0 AND total_amount >= 0)
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_sales_return_company_date'
    AND object_id = OBJECT_ID(N'dbo.tbl_sales_return'))
    CREATE INDEX IX_tbl_sales_return_company_date
        ON dbo.tbl_sales_return(company_id, return_date);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_sales_return_company_invoice'
    AND object_id = OBJECT_ID(N'dbo.tbl_sales_return'))
    CREATE INDEX IX_tbl_sales_return_company_invoice
        ON dbo.tbl_sales_return(company_id, invoice_number);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_sales_return_item_product'
    AND object_id = OBJECT_ID(N'dbo.tbl_sales_return_item'))
    CREATE INDEX IX_tbl_sales_return_item_product
        ON dbo.tbl_sales_return_item(return_no, product_id);

IF OBJECT_ID(N'dbo.tbl_cashbank_ledger', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.tbl_cashbank_ledger
    (
        ledger_id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_tbl_cashbank_ledger PRIMARY KEY,
        company_id NVARCHAR(20) NOT NULL,
        transaction_type NVARCHAR(30) NOT NULL,
        reference_number NVARCHAR(30) NOT NULL,
        transaction_date DATETIME NOT NULL,
        payment_mode NVARCHAR(30) NOT NULL,
        bank_name NVARCHAR(100) NULL,
        account_name NVARCHAR(100) NOT NULL,
        bank_ref NVARCHAR(100) NULL,
        cheque_no NVARCHAR(50) NULL,
        cheque_date DATETIME NULL,
        debit_amount DECIMAL(18,2) NOT NULL,
        credit_amount DECIMAL(18,2) NOT NULL,
        description NVARCHAR(500) NULL,
        create_by NVARCHAR(100) NULL,
        create_date DATETIME NOT NULL,
        create_ip NVARCHAR(45) NULL,
        CONSTRAINT CK_tbl_cashbank_ledger_amounts CHECK
            (debit_amount >= 0 AND credit_amount >= 0)
    );
END;

IF COL_LENGTH(N'dbo.tbl_cashbank_ledger', N'cheque_no') IS NULL
    ALTER TABLE dbo.tbl_cashbank_ledger ADD cheque_no NVARCHAR(50) NULL;
IF COL_LENGTH(N'dbo.tbl_cashbank_ledger', N'cheque_date') IS NULL
    ALTER TABLE dbo.tbl_cashbank_ledger ADD cheque_date DATETIME NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_tbl_cashbank_ledger_transaction'
    AND object_id = OBJECT_ID(N'dbo.tbl_cashbank_ledger'))
    CREATE UNIQUE INDEX UX_tbl_cashbank_ledger_transaction
        ON dbo.tbl_cashbank_ledger(company_id, transaction_type, reference_number);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tbl_cashbank_ledger_account_date'
    AND object_id = OBJECT_ID(N'dbo.tbl_cashbank_ledger'))
    CREATE INDEX IX_tbl_cashbank_ledger_account_date
        ON dbo.tbl_cashbank_ledger(company_id, payment_mode, bank_name, transaction_date);

COMMIT TRANSACTION;
