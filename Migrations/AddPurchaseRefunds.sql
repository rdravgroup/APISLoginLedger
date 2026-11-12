SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.tbl_purchase_refund', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.tbl_purchase_refund
    (
        refund_id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        refund_no NVARCHAR(30) NOT NULL,
        company_id VARCHAR(20) NOT NULL,
        vendor_id NVARCHAR(20) NOT NULL,
        refund_type NVARCHAR(30) NOT NULL,
        pi_number NVARCHAR(30) NULL,
        return_no NVARCHAR(30) NULL,
        refund_date DATETIME NOT NULL,
        payment_mode NVARCHAR(30) NOT NULL,
        refund_amount DECIMAL(18,2) NOT NULL,
        bank_ref NVARCHAR(100) NULL,
        cheque_no NVARCHAR(50) NULL,
        cheque_date DATETIME NULL,
        bank_name NVARCHAR(100) NULL,
        notes NVARCHAR(500) NULL,
        create_by NVARCHAR(100) NULL,
        create_date DATETIME NOT NULL,
        create_ip NVARCHAR(45) NULL,
        CONSTRAINT CK_purchase_refund_amount CHECK (refund_amount > 0),
        CONSTRAINT CK_purchase_refund_type CHECK (refund_type IN (N'against_invoice', N'against_debit_note', N'advance')),
        CONSTRAINT CK_purchase_refund_reference CHECK (
            (refund_type = N'against_invoice' AND pi_number IS NOT NULL AND return_no IS NULL)
            OR (refund_type = N'against_debit_note' AND return_no IS NOT NULL AND pi_number IS NULL)
            OR (refund_type = N'advance' AND pi_number IS NULL AND return_no IS NULL)
        )
    );

    CREATE UNIQUE INDEX UX_purchase_refund_refund_no
        ON dbo.tbl_purchase_refund(refund_no);

    CREATE INDEX IX_purchase_refund_company_vendor_date
        ON dbo.tbl_purchase_refund(company_id, vendor_id, refund_date);

    CREATE INDEX IX_purchase_refund_company_invoice
        ON dbo.tbl_purchase_refund(company_id, pi_number)
        WHERE pi_number IS NOT NULL;

    CREATE INDEX IX_purchase_refund_company_return
        ON dbo.tbl_purchase_refund(company_id, return_no)
        WHERE return_no IS NOT NULL;
END;

IF OBJECT_ID(N'dbo.tbl_purchase_cash_bank_ledger', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.tbl_purchase_cash_bank_ledger
    (
        ledger_id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        company_id VARCHAR(20) NOT NULL,
        transaction_type NVARCHAR(30) NOT NULL,
        reference_number NVARCHAR(30) NOT NULL,
        transaction_date DATETIME NOT NULL,
        payment_mode NVARCHAR(30) NOT NULL,
        bank_name NVARCHAR(100) NULL,
        account_name NVARCHAR(100) NOT NULL,
        bank_ref NVARCHAR(100) NULL,
        debit_amount DECIMAL(18,2) NOT NULL,
        credit_amount DECIMAL(18,2) NOT NULL,
        description NVARCHAR(500) NULL,
        create_by NVARCHAR(100) NULL,
        create_date DATETIME NOT NULL,
        create_ip NVARCHAR(45) NULL,
        CONSTRAINT CK_purchase_cash_bank_ledger_amounts CHECK (debit_amount >= 0 AND credit_amount >= 0)
    );
END;

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_purchase_cash_bank_ledger_transaction'
      AND object_id = OBJECT_ID(N'dbo.tbl_purchase_cash_bank_ledger')
)
    CREATE UNIQUE INDEX UX_purchase_cash_bank_ledger_transaction
        ON dbo.tbl_purchase_cash_bank_ledger(company_id, transaction_type, reference_number);

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_purchase_cash_bank_ledger_account_date'
      AND object_id = OBJECT_ID(N'dbo.tbl_purchase_cash_bank_ledger')
)
    CREATE INDEX IX_purchase_cash_bank_ledger_account_date
        ON dbo.tbl_purchase_cash_bank_ledger(company_id, payment_mode, bank_name, transaction_date);

INSERT INTO dbo.tbl_purchase_cash_bank_ledger
(
    company_id, transaction_type, reference_number, transaction_date, payment_mode,
    bank_name, account_name, bank_ref, debit_amount, credit_amount, description,
    create_by, create_date, create_ip
)
SELECT
    payment.company_id,
    N'PURCHASE_PAYMENT',
    payment.payment_no,
    payment.payment_date,
    payment.payment_mode,
    payment.bank_name,
    CASE
        WHEN LOWER(payment.payment_mode) = N'cash' THEN N'Cash'
        ELSE COALESCE(NULLIF(LTRIM(RTRIM(payment.bank_name)), N''), payment.payment_mode)
    END,
    payment.bank_ref,
    0,
    payment.net_paid,
    CONCAT(N'Purchase payment ', payment.payment_no),
    payment.create_by,
    payment.create_date,
    payment.create_ip
FROM dbo.tbl_purchase_payment AS payment
WHERE NOT EXISTS
(
    SELECT 1
    FROM dbo.tbl_purchase_cash_bank_ledger AS ledger
    WHERE ledger.company_id = payment.company_id
      AND ledger.transaction_type = N'PURCHASE_PAYMENT'
      AND ledger.reference_number = payment.payment_no
);

COMMIT TRANSACTION;
