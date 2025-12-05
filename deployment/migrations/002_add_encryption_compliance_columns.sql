-- Migration: Add Encryption and Compliance columns
-- Date: 2024-12-05
-- Description: Adds compliance requirements and encryption fields to Projects and CampaignApiConfigs tables

-- =============================================
-- Projects Table - Add Compliance and Encryption columns
-- =============================================

-- Check if columns exist before adding
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'Projects') AND name = 'ComplianceHipaa')
BEGIN
    ALTER TABLE [Projects] ADD [ComplianceHipaa] BIT NOT NULL DEFAULT 0;
    PRINT 'Added ComplianceHipaa column to Projects';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'Projects') AND name = 'ComplianceGdpr')
BEGIN
    ALTER TABLE [Projects] ADD [ComplianceGdpr] BIT NOT NULL DEFAULT 0;
    PRINT 'Added ComplianceGdpr column to Projects';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'Projects') AND name = 'ComplianceDpdpa')
BEGIN
    ALTER TABLE [Projects] ADD [ComplianceDpdpa] BIT NOT NULL DEFAULT 0;
    PRINT 'Added ComplianceDpdpa column to Projects';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'Projects') AND name = 'ComplianceNotes')
BEGIN
    ALTER TABLE [Projects] ADD [ComplianceNotes] NVARCHAR(2000) NULL;
    PRINT 'Added ComplianceNotes column to Projects';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'Projects') AND name = 'EnableDataEncryption')
BEGIN
    ALTER TABLE [Projects] ADD [EnableDataEncryption] BIT NOT NULL DEFAULT 0;
    PRINT 'Added EnableDataEncryption column to Projects';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'Projects') AND name = 'EncryptionKey')
BEGIN
    ALTER TABLE [Projects] ADD [EncryptionKey] NVARCHAR(500) NULL;
    PRINT 'Added EncryptionKey column to Projects';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'Projects') AND name = 'EncryptionAlgorithm')
BEGIN
    ALTER TABLE [Projects] ADD [EncryptionAlgorithm] NVARCHAR(100) NULL DEFAULT 'AES-256';
    PRINT 'Added EncryptionAlgorithm column to Projects';
END
GO

-- =============================================
-- CampaignApiConfigs Table - Add Encryption columns for delivery
-- =============================================

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'CampaignApiConfigs') AND name = 'EnableDeliveryEncryption')
BEGIN
    ALTER TABLE [CampaignApiConfigs] ADD [EnableDeliveryEncryption] BIT NOT NULL DEFAULT 0;
    PRINT 'Added EnableDeliveryEncryption column to CampaignApiConfigs';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'CampaignApiConfigs') AND name = 'EncryptedFields')
BEGIN
    ALTER TABLE [CampaignApiConfigs] ADD [EncryptedFields] NVARCHAR(2000) NULL;
    PRINT 'Added EncryptedFields column to CampaignApiConfigs';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'CampaignApiConfigs') AND name = 'EncryptEntirePayload')
BEGIN
    ALTER TABLE [CampaignApiConfigs] ADD [EncryptEntirePayload] BIT NOT NULL DEFAULT 0;
    PRINT 'Added EncryptEntirePayload column to CampaignApiConfigs';
END
GO

PRINT 'Migration completed successfully!';
GO

-- =============================================
-- Users Table - Add MustChangePassword column
-- =============================================

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'Users') AND name = 'MustChangePassword')
BEGIN
    ALTER TABLE [Users] ADD [MustChangePassword] BIT NOT NULL DEFAULT 0;
    PRINT 'Added MustChangePassword column to Users';
END
GO

-- =============================================
-- SmtpSettings Table - Create if not exists
-- =============================================

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'SmtpSettings')
BEGIN
    CREATE TABLE [SmtpSettings] (
        [Id] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWID(),
        [ProjectId] UNIQUEIDENTIFIER NOT NULL,
        [Host] NVARCHAR(255) NOT NULL,
        [Port] INT NOT NULL DEFAULT 587,
        [Username] NVARCHAR(255) NULL,
        [Password] NVARCHAR(255) NULL,
        [EnableSsl] BIT NOT NULL DEFAULT 1,
        [FromEmail] NVARCHAR(255) NULL,
        [FromName] NVARCHAR(255) NULL,
        [CreatedAt] DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        [UpdatedAt] DATETIME2 NULL
    );
    PRINT 'Created SmtpSettings table';
END
GO

-- =============================================
-- SavedReports Table - Create if not exists
-- =============================================

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'SavedReports')
BEGIN
    CREATE TABLE [SavedReports] (
        [Id] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWID(),
        [UserId] UNIQUEIDENTIFIER NOT NULL,
        [ProjectId] UNIQUEIDENTIFIER NOT NULL,
        [Name] NVARCHAR(255) NOT NULL,
        [Description] NVARCHAR(500) NULL,
        [Configuration] NVARCHAR(MAX) NULL DEFAULT '{}',
        [SelectedTables] NVARCHAR(1000) NULL,
        [SelectedColumns] NVARCHAR(MAX) NULL DEFAULT '{}',
        [Filters] NVARCHAR(MAX) NULL DEFAULT '{}',
        [ScheduleEnabled] BIT NOT NULL DEFAULT 0,
        [ScheduleFrequency] NVARCHAR(50) NULL,
        [ScheduleEmails] NVARCHAR(1000) NULL,
        [NextRunAt] DATETIME2 NULL,
        [LastRunAt] DATETIME2 NULL,
        [CreatedAt] DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        [UpdatedAt] DATETIME2 NULL
    );
    PRINT 'Created SavedReports table';
END
GO

PRINT 'All migrations completed successfully!';

-- =============================================
-- DncEntries Table - Create if not exists
-- =============================================

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'DncEntries')
BEGIN
    CREATE TABLE [DncEntries] (
        [Id] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWID(),
        [ProjectId] UNIQUEIDENTIFIER NOT NULL,
        [CampaignId] UNIQUEIDENTIFIER NULL,
        [Value] NVARCHAR(255) NOT NULL,
        [Type] NVARCHAR(20) NOT NULL DEFAULT 'Email',
        [Scope] NVARCHAR(20) NOT NULL DEFAULT 'Tenant',
        [Source] NVARCHAR(100) NULL,
        [Reason] NVARCHAR(500) NULL,
        [CreatedAt] DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        [CreatedBy] UNIQUEIDENTIFIER NULL,
        [IsActive] BIT NOT NULL DEFAULT 1
    );
    
    CREATE INDEX [IX_DncEntries_ProjectId] ON [DncEntries]([ProjectId]);
    CREATE INDEX [IX_DncEntries_Value] ON [DncEntries]([Value]);
    CREATE INDEX [IX_DncEntries_CampaignId] ON [DncEntries]([CampaignId]);
    
    PRINT 'Created DncEntries table';
END
GO

-- =============================================
-- AuditLogs Table - Create if not exists
-- =============================================

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'AuditLogs')
BEGIN
    CREATE TABLE [AuditLogs] (
        [Id] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWID(),
        [ProjectId] UNIQUEIDENTIFIER NOT NULL,
        [UserId] UNIQUEIDENTIFIER NULL,
        [UserEmail] NVARCHAR(100) NULL,
        [UserRole] NVARCHAR(50) NULL,
        [Action] NVARCHAR(50) NOT NULL,
        [EntityType] NVARCHAR(100) NOT NULL,
        [EntityId] UNIQUEIDENTIFIER NULL,
        [EntityName] NVARCHAR(255) NULL,
        [OldValues] NVARCHAR(MAX) NULL,
        [NewValues] NVARCHAR(MAX) NULL,
        [IpAddress] NVARCHAR(50) NULL,
        [UserAgent] NVARCHAR(500) NULL,
        [Timestamp] DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        [Description] NVARCHAR(500) NULL
    );
    
    CREATE INDEX [IX_AuditLogs_ProjectId] ON [AuditLogs]([ProjectId]);
    CREATE INDEX [IX_AuditLogs_UserId] ON [AuditLogs]([UserId]);
    CREATE INDEX [IX_AuditLogs_Timestamp] ON [AuditLogs]([Timestamp]);
    CREATE INDEX [IX_AuditLogs_Action] ON [AuditLogs]([Action]);
    CREATE INDEX [IX_AuditLogs_EntityType] ON [AuditLogs]([EntityType]);
    
    PRINT 'Created AuditLogs table';
END
GO

PRINT 'DNC and Audit Log migrations completed successfully!';
