/*
  Add Sales Payments to the Sales menu and grant the same roles/rights already
  configured for Sales Returns. Safe to run more than once.
  Source roles: tbl_rolepermission rows where menucode = N'sales-returns'.
*/
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF NOT EXISTS (SELECT 1 FROM dbo.tbl_menu WHERE code = N'sales-payments')
BEGIN
    INSERT INTO dbo.tbl_menu
        (code, name, status, create_date, menuicon, displayorder, parentcode)
    VALUES
        (N'sales-payments', N'Sales Payments', 1, GETDATE(), N'payments', 24, N'sales');
END
ELSE
BEGIN
    UPDATE dbo.tbl_menu
       SET name = N'Sales Payments', status = 1, menuicon = N'payments',
           displayorder = 24, parentcode = N'sales', update_date = GETDATE()
     WHERE code = N'sales-payments';
END;

UPDATE target
   SET target.haveview = source.haveview,
       target.haveadd = source.haveadd,
       target.haveedit = source.haveedit,
       target.havedelete = source.havedelete,
       target.update_date = GETDATE()
FROM dbo.tbl_rolepermission AS target
JOIN dbo.tbl_rolepermission AS source
  ON source.userrole = target.userrole
 AND source.menucode = N'sales-returns'
WHERE target.menucode = N'sales-payments';

INSERT INTO dbo.tbl_rolepermission
    (userrole, menucode, haveview, haveadd, haveedit, havedelete, create_date)
SELECT source.userrole, N'sales-payments', source.haveview,
       source.haveadd, source.haveedit, source.havedelete, GETDATE()
FROM dbo.tbl_rolepermission AS source
WHERE source.menucode = N'sales-returns'
  AND NOT EXISTS
      (SELECT 1 FROM dbo.tbl_rolepermission AS target
       WHERE target.userrole = source.userrole
         AND target.menucode = N'sales-payments');

COMMIT TRANSACTION;

SELECT code, name, status, displayorder, parentcode
FROM dbo.tbl_menu
WHERE code = N'sales-payments';

SELECT userrole, menucode, haveview, haveadd, haveedit, havedelete
FROM dbo.tbl_rolepermission
WHERE menucode = N'sales-payments'
ORDER BY userrole;
