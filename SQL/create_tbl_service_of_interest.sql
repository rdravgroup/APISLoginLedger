-- Create table for service of interest
CREATE TABLE dbo.tbl_service_of_interest (
    Rec_Id INT IDENTITY(1,1) PRIMARY KEY,
    Name NVARCHAR(200) NULL,
    Description NVARCHAR(1000) NULL,
    Active VARCHAR(5) NULL DEFAULT 'Y',
    create_date DATETIME DEFAULT GETDATE(),
    update_date DATETIME NULL,
    create_ip VARCHAR(20) NULL,
    update_ip VARCHAR(20) NULL
);
GO
