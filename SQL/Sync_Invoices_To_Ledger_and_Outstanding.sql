-- Sync invoices to ledger + refresh outstanding summary
-- README:
-- 1) Test on staging before running on production.
-- 2) Backup the involved tables first (see notes below).
-- 3) This script is idempotent: it links invoices to existing ledger rows, inserts missing ledger rows, and upserts the outstanding summary.

SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @SyncBy nvarchar(50) = 'sync_script';
DECLARE @SyncIp nvarchar(50) = '0.0.0.0';

BEGIN TRANSACTION;
BEGIN TRY

    -- 0) Quick preview counts (run separately if you prefer)
    SELECT COUNT(*) AS InvoiceCountTotal FROM dbo.tbl_Invoice;
    SELECT COUNT(*) AS InvoiceCountWithoutLedger FROM dbo.tbl_Invoice WHERE (ledger_id IS NULL OR ledger_id = 0) AND (is_inactive = 0 OR is_inactive IS NULL);

    -- 1) Attach invoices to any existing active ledger rows (choose the smallest ledger_id if multiple exist)
    ;WITH ExistingLedger AS (
        SELECT company_id, customer_id, reference_number, MIN(ledger_id) AS ledger_id
        FROM dbo.tbl_customer_ledger
        WHERE reference_type = 'INVOICE' AND (isactive = 1 OR isactive IS NULL)
        GROUP BY company_id, customer_id, reference_number
    )
    UPDATE i
    SET i.ledger_id = el.ledger_id
    FROM dbo.tbl_Invoice i
    INNER JOIN ExistingLedger el
        ON ISNULL(el.reference_number, '') = ISNULL(i.invoice_number, '')
       AND ISNULL(el.company_id, '') = ISNULL(i.company_id, '')
       AND ISNULL(el.customer_id, '') = ISNULL(i.customer_id, '')
    WHERE (i.ledger_id IS NULL OR i.ledger_id = 0)
      AND ISNULL(i.is_inactive, 0) = 0;

    -- 2) Insert new ledger rows for invoices STILL missing ledger_id (skip invoices with empty company_id)
    DECLARE @Inserted TABLE (invoice_number nvarchar(50), ledger_id bigint);

    INSERT INTO dbo.tbl_customer_ledger
    (
        company_id, customer_id, reference_type, reference_number, reference_date,
        debit_amount, credit_amount, outstanding_amount, original_due_date, days_overdue, ageing_bucket,
        description, create_date, create_by, create_ip, isactive
    )
    OUTPUT inserted.reference_number, inserted.ledger_id INTO @Inserted(invoice_number, ledger_id)
    SELECT
        i.company_id,
        i.customer_id,
        'INVOICE',
        i.invoice_number,
        ISNULL(i.invoice_date, GETUTCDATE()) AS reference_date,
        ISNULL(i.totalamount, 0) AS debit_amount,
        0 AS credit_amount,
        ISNULL(i.totalamount, 0) AS outstanding_amount,
        DATEADD(DAY, 30, ISNULL(i.invoice_date, GETUTCDATE())) AS original_due_date,
        CASE WHEN DATEDIFF(day, DATEADD(DAY, 30, ISNULL(i.invoice_date, GETUTCDATE())), GETUTCDATE()) > 0 
             THEN DATEDIFF(day, DATEADD(DAY, 30, ISNULL(i.invoice_date, GETUTCDATE())), GETUTCDATE()) ELSE 0 END AS days_overdue,
        CASE
            WHEN DATEDIFF(day, DATEADD(DAY, 30, ISNULL(i.invoice_date, GETUTCDATE())), GETUTCDATE()) <= 30 THEN '0-30'
            WHEN DATEDIFF(day, DATEADD(DAY, 30, ISNULL(i.invoice_date, GETUTCDATE())), GETUTCDATE()) <= 60 THEN '31-60'
            WHEN DATEDIFF(day, DATEADD(DAY, 30, ISNULL(i.invoice_date, GETUTCDATE())), GETUTCDATE()) <= 90 THEN '61-90'
            ELSE '90+'
        END AS ageing_bucket,
        'Invoice ' + ISNULL(i.invoice_number, '') AS description,
        GETUTCDATE() AS create_date,
        @SyncBy AS create_by,
        @SyncIp AS create_ip,
        1 AS isactive
    FROM dbo.tbl_Invoice i
    WHERE (i.ledger_id IS NULL OR i.ledger_id = 0)
      AND ISNULL(i.company_id, '') <> ''
      AND ISNULL(i.is_inactive, 0) = 0
      AND NOT EXISTS (
            SELECT 1 FROM dbo.tbl_customer_ledger l
            WHERE l.reference_type = 'INVOICE'
              AND ISNULL(l.reference_number, '') = ISNULL(i.invoice_number, '')
              AND ISNULL(l.company_id, '') = ISNULL(i.company_id, '')
              AND (l.isactive = 1 OR l.isactive IS NULL)
        );

    -- 3) Update invoice header with newly created ledger ids
    UPDATE i
    SET i.ledger_id = ins.ledger_id
    FROM dbo.tbl_Invoice i
    INNER JOIN @Inserted ins ON ISNULL(ins.invoice_number, '') = ISNULL(i.invoice_number, '')
    WHERE (i.ledger_id IS NULL OR i.ledger_id = 0);

    -- 4) Upsert tbl_customer_outstanding from aggregated ledger data
    MERGE dbo.tbl_customer_outstanding AS target
    USING
    (
        SELECT
            l.company_id,
            l.customer_id,
            SUM(CASE WHEN l.reference_type = 'INVOICE' THEN l.debit_amount ELSE 0 END) AS total_invoiced,
            SUM(CASE WHEN l.reference_type = 'PAYMENT' THEN l.credit_amount ELSE 0 END) AS total_paid,
            SUM(l.outstanding_amount) AS total_outstanding,
            SUM(CASE WHEN l.ageing_bucket = '0-30' THEN l.outstanding_amount ELSE 0 END) AS current_0_30,
            SUM(CASE WHEN l.ageing_bucket = '31-60' THEN l.outstanding_amount ELSE 0 END) AS overdue_31_60,
            SUM(CASE WHEN l.ageing_bucket = '61-90' THEN l.outstanding_amount ELSE 0 END) AS overdue_61_90,
            SUM(CASE WHEN l.ageing_bucket = '90+' THEN l.outstanding_amount ELSE 0 END) AS overdue_90_plus,
            MAX(l.reference_date) AS last_transaction_date,
            MAX(CASE WHEN l.reference_type = 'PAYMENT' THEN l.reference_date ELSE NULL END) AS last_payment_date
        FROM dbo.tbl_customer_ledger l
        WHERE (l.isactive = 1 OR l.isactive IS NULL)
        GROUP BY l.company_id, l.customer_id
    ) AS src
    ON target.company_id = src.company_id AND target.customer_id = src.customer_id
    WHEN MATCHED THEN
        UPDATE SET
            total_invoiced = src.total_invoiced,
            total_paid = src.total_paid,
            outstanding_amount = src.total_outstanding,
            current_0_30 = src.current_0_30,
            overdue_31_60 = src.overdue_31_60,
            overdue_61_90 = src.overdue_61_90,
            overdue_90_plus = src.overdue_90_plus,
            last_transaction_date = src.last_transaction_date,
            last_payment_date = src.last_payment_date,
            update_date = GETUTCDATE()
    WHEN NOT MATCHED BY TARGET THEN
        INSERT (company_id, customer_id, total_invoiced, total_paid, outstanding_amount, current_0_30, overdue_31_60, overdue_61_90, overdue_90_plus, last_transaction_date, last_payment_date, update_date)
        VALUES (src.company_id, src.customer_id, src.total_invoiced, src.total_paid, src.total_outstanding, src.current_0_30, src.overdue_31_60, src.overdue_61_90, src.overdue_90_plus, src.last_transaction_date, src.last_payment_date, GETUTCDATE());

    -- Commit
    COMMIT TRANSACTION;

    PRINT 'Sync completed successfully.';
    SELECT TOP 100 i.invoice_number, i.company_id, i.customer_id, i.ledger_id, i.totalamount
    FROM dbo.tbl_Invoice i
    WHERE i.ledger_id IS NOT NULL
    ORDER BY i.invoice_date DESC;

END TRY
BEGIN CATCH
    DECLARE @ErrMsg NVARCHAR(4000) = ERROR_MESSAGE();
    DECLARE @ErrNo INT = ERROR_NUMBER();
    ROLLBACK TRANSACTION;
    RAISERROR('Error during sync: %d - %s', 16, 1, @ErrNo, @ErrMsg);
END CATCH;
