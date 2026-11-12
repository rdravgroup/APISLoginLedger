/* Repair stale balance for the canceled duplicate invoice in the supplied dump.
   COMP1 / PI00000027 / vendor invoice 101. Review rows first. */
SET XACT_ABORT ON;
BEGIN TRANSACTION;
SELECT pi_number, company_id, status, grand_total, paid_amount, outstanding_amount
FROM dbo.tbl_purchase_invoice WHERE company_id=N'COMP1' AND pi_number=N'PI00000027';
SELECT ledger_id, reference_type, reference_number, is_active, outstanding_amount
FROM dbo.tbl_purchase_ledger WHERE company_id=N'COMP1' AND reference_type=N'PURCHASE_INVOICE' AND reference_number=N'PI00000027';
UPDATE dbo.tbl_purchase_invoice SET outstanding_amount=0, update_date=SYSUTCDATETIME()
WHERE company_id=N'COMP1' AND pi_number=N'PI00000027' AND LOWER(status)=N'cancelled' AND outstanding_amount=36639.00;
UPDATE dbo.tbl_purchase_ledger SET outstanding_amount=0
WHERE company_id=N'COMP1' AND reference_type=N'PURCHASE_INVOICE' AND reference_number=N'PI00000027' AND is_active=0 AND outstanding_amount=36639.00;
SELECT pi_number,status,outstanding_amount FROM dbo.tbl_purchase_invoice WHERE company_id=N'COMP1' AND pi_number=N'PI00000027';
SELECT reference_type,reference_number,is_active,outstanding_amount FROM dbo.tbl_purchase_ledger WHERE company_id=N'COMP1' AND reference_type=N'PURCHASE_INVOICE' AND reference_number=N'PI00000027';
-- This file defaults to rollback. Replace with COMMIT after the preview matches expectations.
ROLLBACK TRANSACTION;
