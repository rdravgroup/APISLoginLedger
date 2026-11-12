IF COL_LENGTH('dbo.tbl_company', 'invoice_pdf_file_name_format') IS NULL
BEGIN
    ALTER TABLE dbo.tbl_company
        ADD invoice_pdf_file_name_format varchar(30) NOT NULL
            CONSTRAINT DF_tbl_company_invoice_pdf_file_name_format
            DEFAULT ('company_year_display');
END;
