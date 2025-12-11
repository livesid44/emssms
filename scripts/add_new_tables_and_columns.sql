-- Add Script column to Campaigns table
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Campaigns]') AND name = 'Script')
BEGIN
    ALTER TABLE [Campaigns] ADD [Script] NVARCHAR(MAX) NULL;
    PRINT 'Added Script column to Campaigns table';
END
GO

-- Create CampaignDispositions table if not exists
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'CampaignDispositions')
BEGIN
    CREATE TABLE [CampaignDispositions] (
        [Id] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWID(),
        [CampaignId] UNIQUEIDENTIFIER NOT NULL,
        [Code] NVARCHAR(100) NOT NULL,
        [Name] NVARCHAR(200) NOT NULL,
        [ParentId] UNIQUEIDENTIFIER NULL,
        [IsQualified] BIT NOT NULL DEFAULT 0,
        [RequiresCallback] BIT NOT NULL DEFAULT 0,
        [ClosesLead] BIT NOT NULL DEFAULT 0,
        [DisplayOrder] INT NOT NULL DEFAULT 0,
        [IsActive] BIT NOT NULL DEFAULT 1,
        [CreatedAt] DATETIME2 NOT NULL DEFAULT GETUTCDATE()
    );
    PRINT 'Created CampaignDispositions table';
END
GO

-- Create EmailTemplates table if not exists
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'EmailTemplates')
BEGIN
    CREATE TABLE [EmailTemplates] (
        [Id] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWID(),
        [CampaignId] UNIQUEIDENTIFIER NOT NULL,
        [Name] NVARCHAR(200) NOT NULL,
        [Subject] NVARCHAR(500) NOT NULL,
        [Body] NVARCHAR(MAX) NOT NULL,
        [IsDefault] BIT NOT NULL DEFAULT 0,
        [IsActive] BIT NOT NULL DEFAULT 1,
        [CreatedAt] DATETIME2 NOT NULL DEFAULT GETUTCDATE()
    );
    PRINT 'Created EmailTemplates table';
END
GO

PRINT 'Schema update complete. All new tables and columns have been added.';
