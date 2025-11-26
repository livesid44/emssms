-- SQL Script to add Email Access Mapping for Users
-- Run this script to add the UserEmailAccess table

-- Create UserEmailAccess table for mapping users to email configurations
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'UserEmailAccess')
BEGIN
    CREATE TABLE dbo.UserEmailAccess (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        UserId INT NOT NULL,
        EmailConfigId INT NOT NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CreatedBy NVARCHAR(100),
        CONSTRAINT FK_UserEmailAccess_Users FOREIGN KEY (UserId) REFERENCES dbo.Users(Id),
        CONSTRAINT FK_UserEmailAccess_EmailConfig FOREIGN KEY (EmailConfigId) REFERENCES dbo.EmailConfiguration(Id),
        CONSTRAINT UQ_UserEmailAccess UNIQUE (UserId, EmailConfigId)
    );
    PRINT 'Created UserEmailAccess table';
END
GO

-- Create EmailConfiguration table if it doesn't exist
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'EmailConfiguration')
BEGIN
    CREATE TABLE dbo.EmailConfiguration (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        EmailAddress NVARCHAR(255) NOT NULL UNIQUE,
        DisplayName NVARCHAR(255),
        Description NVARCHAR(500),
        IsActive BIT NOT NULL DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CreatedBy NVARCHAR(100),
        UpdatedAt DATETIME2,
        UpdatedBy NVARCHAR(100)
    );
    PRINT 'Created EmailConfiguration table';
END
GO

-- Add EmailConfigId column to Interactions if it doesn't exist
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Interactions') AND name = 'EmailConfigId')
BEGIN
    ALTER TABLE dbo.Interactions ADD EmailConfigId INT NULL;
    PRINT 'Added EmailConfigId column to Interactions table';
END
GO

-- Create index on EmailConfigId for performance
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Interactions_EmailConfigId')
BEGIN
    CREATE INDEX IX_Interactions_EmailConfigId ON dbo.Interactions(EmailConfigId);
    PRINT 'Created index on Interactions.EmailConfigId';
END
GO

-- Insert sample email configurations if table is empty
IF NOT EXISTS (SELECT * FROM dbo.EmailConfiguration)
BEGIN
    INSERT INTO dbo.EmailConfiguration (EmailAddress, DisplayName, Description, IsActive, CreatedAt, CreatedBy)
    VALUES 
        ('support@company.com', 'Support Team', 'Main support email', 1, GETUTCDATE(), 'System'),
        ('sales@company.com', 'Sales Team', 'Sales inquiries', 1, GETUTCDATE(), 'System'),
        ('info@company.com', 'General Info', 'General information', 1, GETUTCDATE(), 'System');
    PRINT 'Inserted sample email configurations';
END
GO

PRINT 'Email Access Mapping setup complete!';
