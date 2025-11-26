-- SQL Script to add User Email Access Mapping
-- This creates a mapping table to link users to email configurations
-- The EmailConfiguration table already exists with Graph API settings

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

-- Add EmailConfigId column to Interactions if it doesn't exist (to link tickets to email configs)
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

PRINT 'User Email Access Mapping setup complete!';
