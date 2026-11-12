IF COL_LENGTH('dbo.tbl_company', 'currency_number_format') IS NULL
BEGIN
    ALTER TABLE dbo.tbl_company
        ADD currency_number_format varchar(10) NOT NULL
            CONSTRAINT DF_tbl_company_currency_number_format DEFAULT ('en-IN');
END;
