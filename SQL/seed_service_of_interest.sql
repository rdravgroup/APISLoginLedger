-- Idempotent seed for tbl_service_of_interest
-- Inserts the service entries used by the frontend if they do not already exist.
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF NOT EXISTS (SELECT 1 FROM dbo.tbl_service_of_interest WHERE Name = 'IT Consulting')
    INSERT INTO dbo.tbl_service_of_interest (Name, Description, Active, create_ip)
    VALUES ('IT Consulting', 'IT consulting services', 'Y', 'seed');

IF NOT EXISTS (SELECT 1 FROM dbo.tbl_service_of_interest WHERE Name = 'Software Engineering')
    INSERT INTO dbo.tbl_service_of_interest (Name, Description, Active, create_ip)
    VALUES ('Software Engineering', 'Custom software engineering and development', 'Y', 'seed');

IF NOT EXISTS (SELECT 1 FROM dbo.tbl_service_of_interest WHERE Name = 'Cloud & DevOps')
    INSERT INTO dbo.tbl_service_of_interest (Name, Description, Active, create_ip)
    VALUES ('Cloud & DevOps', 'Cloud architecture, migration and DevOps', 'Y', 'seed');

IF NOT EXISTS (SELECT 1 FROM dbo.tbl_service_of_interest WHERE Name = 'ERP Solutions')
    INSERT INTO dbo.tbl_service_of_interest (Name, Description, Active, create_ip)
    VALUES ('ERP Solutions', 'ERP selection and implementation', 'Y', 'seed');

IF NOT EXISTS (SELECT 1 FROM dbo.tbl_service_of_interest WHERE Name = 'Cybersecurity')
    INSERT INTO dbo.tbl_service_of_interest (Name, Description, Active, create_ip)
    VALUES ('Cybersecurity', 'Security assessments and remediation', 'Y', 'seed');

IF NOT EXISTS (SELECT 1 FROM dbo.tbl_service_of_interest WHERE Name = 'Invoice Manager Demo')
    INSERT INTO dbo.tbl_service_of_interest (Name, Description, Active, create_ip)
    VALUES ('Invoice Manager Demo', 'Demo of the Invoice Manager product', 'Y', 'seed');

IF NOT EXISTS (SELECT 1 FROM dbo.tbl_service_of_interest WHERE Name = 'Music App')
    INSERT INTO dbo.tbl_service_of_interest (Name, Description, Active, create_ip)
    VALUES ('Music App', 'Music application enquiries', 'Y', 'seed');

IF NOT EXISTS (SELECT 1 FROM dbo.tbl_service_of_interest WHERE Name = 'Shadi Portal')
    INSERT INTO dbo.tbl_service_of_interest (Name, Description, Active, create_ip)
    VALUES ('Shadi Portal', 'Shadi Portal enquiries', 'Y', 'seed');

IF NOT EXISTS (SELECT 1 FROM dbo.tbl_service_of_interest WHERE Name = 'CX Ride App')
    INSERT INTO dbo.tbl_service_of_interest (Name, Description, Active, create_ip)
    VALUES ('CX Ride App', 'CX Ride App enquiries', 'Y', 'seed');

IF NOT EXISTS (SELECT 1 FROM dbo.tbl_service_of_interest WHERE Name = 'CX Classifieds')
    INSERT INTO dbo.tbl_service_of_interest (Name, Description, Active, create_ip)
    VALUES ('CX Classifieds', 'CX Classifieds enquiries', 'Y', 'seed');

IF NOT EXISTS (SELECT 1 FROM dbo.tbl_service_of_interest WHERE Name = 'CX Housing Portal')
    INSERT INTO dbo.tbl_service_of_interest (Name, Description, Active, create_ip)
    VALUES ('CX Housing Portal', 'CX Housing Portal enquiries', 'Y', 'seed');

IF NOT EXISTS (SELECT 1 FROM dbo.tbl_service_of_interest WHERE Name = 'Other / General Enquiry')
    INSERT INTO dbo.tbl_service_of_interest (Name, Description, Active, create_ip)
    VALUES ('Other / General Enquiry', 'General enquiries and other services', 'Y', 'seed');

COMMIT TRANSACTION;

GO
