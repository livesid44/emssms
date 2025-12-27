-- Create ForwardEmails table for master data of forward email addresses by department
-- Run this script in your database (MailDb)

USE MailDb
GO

-- Create ForwardEmails table if it doesn't exist
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ForwardEmails')
BEGIN
    CREATE TABLE dbo.ForwardEmails (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        EmailAddress NVARCHAR(256) NOT NULL,
        Department NVARCHAR(100) NOT NULL,
        Description NVARCHAR(500) NULL,
        IsActive BIT NOT NULL DEFAULT 1,
        CreatedAt DATETIME NOT NULL DEFAULT GETUTCDATE(),
        UpdatedAt DATETIME NULL,
        CreatedBy NVARCHAR(100) NULL,
        UpdatedBy NVARCHAR(100) NULL
    );

    -- Create indexes
    CREATE INDEX IX_ForwardEmails_Department ON dbo.ForwardEmails(Department);
    CREATE INDEX IX_ForwardEmails_IsActive ON dbo.ForwardEmails(IsActive);

    PRINT 'ForwardEmails table created successfully.';
END
ELSE
BEGIN
    PRINT 'ForwardEmails table already exists.';
END
GO

-- Insert sample data (optional - comment out if not needed)
IF NOT EXISTS (SELECT 1 FROM dbo.ForwardEmails)
BEGIN
    INSERT INTO dbo.ForwardEmails (EmailAddress, Department, Description, IsActive, CreatedAt, CreatedBy)
    VALUES 
    ('it.support@company.com', 'IT', 'IT Support Team', 1, GETUTCDATE(), 'System'),
    ('hr@company.com', 'HR', 'Human Resources Department', 1, GETUTCDATE(), 'System'),
    ('finance@company.com', 'Finance', 'Finance Department', 1, GETUTCDATE(), 'System'),
    ('operations@company.com', 'Operations', 'Operations Team', 1, GETUTCDATE(), 'System'),
    ('legal@company.com', 'Legal', 'Legal Department', 1, GETUTCDATE(), 'System'),
    ('sales@company.com', 'Sales', 'Sales Team', 1, GETUTCDATE(), 'System');

    PRINT 'Sample data inserted into ForwardEmails table.';
END
GO

-- Verify
SELECT * FROM dbo.ForwardEmails;
GO

PRINT 'ForwardEmails setup complete!';
GO
