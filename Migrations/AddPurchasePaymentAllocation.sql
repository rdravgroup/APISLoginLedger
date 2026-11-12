SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.tbl_purchase_payment_allocation', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.tbl_purchase_payment_allocation
    (
        allocation_id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        company_id VARCHAR(20) NOT NULL,
        payment_id BIGINT NOT NULL,
        payment_no NVARCHAR(30) NOT NULL,
        vendor_id NVARCHAR(20) NOT NULL,
        pi_number NVARCHAR(30) NOT NULL,
        allocated_amount DECIMAL(18,2) NOT NULL,
        create_date DATETIME NOT NULL,
        create_by NVARCHAR(100) NULL,
        create_ip NVARCHAR(45) NULL,
        CONSTRAINT CK_purchase_payment_allocation_amount CHECK (allocated_amount > 0)
    );

    CREATE INDEX IX_purchase_payment_allocation_payment
        ON dbo.tbl_purchase_payment_allocation(company_id, payment_id);

    CREATE UNIQUE INDEX UX_purchase_payment_allocation_invoice
        ON dbo.tbl_purchase_payment_allocation(company_id, payment_id, pi_number);
END;

COMMIT TRANSACTION;
