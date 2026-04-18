-- Create table for contact us submissions
CREATE TABLE dbo.tbl_contact_us (
    Rec_Id INT IDENTITY(1,1) PRIMARY KEY,
    FullName NVARCHAR(50) NULL,
    Email VARCHAR(33) NULL,
    CountryCode VARCHAR(6) NULL,
    PhoneNumber VARCHAR(20) NULL,
    ServiceId INT NULL,
    Message NVARCHAR(2000) NULL,
    Replied VARCHAR(5) NULL DEFAULT 'N',
    ReplyMessage NVARCHAR(2000) NULL,
    ReplyDate DATETIME NULL,
    create_date DATETIME DEFAULT GETDATE(),
    create_ip VARCHAR(20) NULL,
    CONSTRAINT FK_tbl_contact_us_service FOREIGN KEY (ServiceId) REFERENCES dbo.tbl_service_of_interest(Rec_Id)
);
GO
