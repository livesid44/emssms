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

-- =============================================
-- Default Master Dispositions
-- =============================================

-- Insert default dispositions if Dispositions table exists and is empty
IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Dispositions')
BEGIN
    IF NOT EXISTS (SELECT 1 FROM [Dispositions] WHERE [Code] = 'INTERESTED')
    BEGIN
        INSERT INTO [Dispositions] ([Id], [ProjectId], [Code], [Name], [ParentId], [IsQualified], [RequiresCallback], [DisplayOrder], [IsActive], [CreatedAt])
        VALUES 
        -- Positive Dispositions
        (NEWID(), NULL, 'INTERESTED', 'Interested', NULL, 1, 0, 1, 1, GETUTCDATE()),
        (NEWID(), NULL, 'HOT_LEAD', 'Hot Lead', NULL, 1, 0, 2, 1, GETUTCDATE()),
        (NEWID(), NULL, 'QUALIFIED', 'Qualified Lead', NULL, 1, 0, 3, 1, GETUTCDATE()),
        (NEWID(), NULL, 'CALLBACK_SCHEDULED', 'Callback Scheduled', NULL, 1, 1, 4, 1, GETUTCDATE()),
        (NEWID(), NULL, 'APPOINTMENT_SET', 'Appointment Set', NULL, 1, 0, 5, 1, GETUTCDATE()),
        (NEWID(), NULL, 'SALE', 'Sale/Conversion', NULL, 1, 0, 6, 1, GETUTCDATE()),
        
        -- Neutral Dispositions
        (NEWID(), NULL, 'NOT_AVAILABLE', 'Not Available', NULL, 0, 1, 10, 1, GETUTCDATE()),
        (NEWID(), NULL, 'VOICEMAIL', 'Left Voicemail', NULL, 0, 1, 11, 1, GETUTCDATE()),
        (NEWID(), NULL, 'NO_ANSWER', 'No Answer', NULL, 0, 1, 12, 1, GETUTCDATE()),
        (NEWID(), NULL, 'BUSY', 'Busy', NULL, 0, 1, 13, 1, GETUTCDATE()),
        (NEWID(), NULL, 'CALLBACK_REQUESTED', 'Callback Requested', NULL, 0, 1, 14, 1, GETUTCDATE()),
        (NEWID(), NULL, 'FOLLOW_UP', 'Follow Up Required', NULL, 0, 1, 15, 1, GETUTCDATE()),
        
        -- Negative Dispositions
        (NEWID(), NULL, 'NOT_INTERESTED', 'Not Interested', NULL, 0, 0, 20, 1, GETUTCDATE()),
        (NEWID(), NULL, 'DNC', 'Do Not Call', NULL, 0, 0, 21, 1, GETUTCDATE()),
        (NEWID(), NULL, 'WRONG_NUMBER', 'Wrong Number', NULL, 0, 0, 22, 1, GETUTCDATE()),
        (NEWID(), NULL, 'DISCONNECTED', 'Disconnected', NULL, 0, 0, 23, 1, GETUTCDATE()),
        (NEWID(), NULL, 'DUPLICATE', 'Duplicate Lead', NULL, 0, 0, 24, 1, GETUTCDATE()),
        (NEWID(), NULL, 'DECEASED', 'Deceased', NULL, 0, 0, 25, 1, GETUTCDATE()),
        (NEWID(), NULL, 'LANGUAGE_BARRIER', 'Language Barrier', NULL, 0, 0, 26, 1, GETUTCDATE()),
        (NEWID(), NULL, 'UNQUALIFIED', 'Unqualified', NULL, 0, 0, 27, 1, GETUTCDATE());
        
        PRINT 'Inserted default master dispositions';
    END
END
GO

PRINT 'DNC, Audit Log, and Dispositions migrations completed successfully!';
GO

-- =============================================
-- EmailTemplates Table - Create if not exists, or add missing columns
-- =============================================

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'EmailTemplates')
BEGIN
    CREATE TABLE [EmailTemplates] (
        [Id] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWID(),
        [ProjectId] UNIQUEIDENTIFIER NULL,
        [CampaignId] UNIQUEIDENTIFIER NULL,
        [Name] NVARCHAR(200) NOT NULL DEFAULT '',
        [Subject] NVARCHAR(500) NOT NULL DEFAULT '',
        [Body] NVARCHAR(MAX) NOT NULL DEFAULT '',
        [TemplateType] NVARCHAR(50) NULL DEFAULT 'Campaign',
        [IsDefault] BIT NOT NULL DEFAULT 0,
        [IsActive] BIT NOT NULL DEFAULT 1,
        [CreatedAt] DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        [UpdatedAt] DATETIME2 NULL
    );
    PRINT 'Created EmailTemplates table';
END
GO

-- Add missing columns if table already exists (handle columns that might already exist)
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'EmailTemplates') AND name = 'ProjectId')
BEGIN
    ALTER TABLE [EmailTemplates] ADD [ProjectId] UNIQUEIDENTIFIER NULL;
    PRINT 'Added ProjectId column to EmailTemplates';
END
GO

-- Make ProjectId nullable if it exists but is NOT NULL (required for system templates)
IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'EmailTemplates') AND name = 'ProjectId' AND is_nullable = 0)
BEGIN
    -- Drop foreign key constraint if exists
    DECLARE @fkNameProjectId NVARCHAR(200);
    SELECT @fkNameProjectId = fk.name
    FROM sys.foreign_keys fk
    JOIN sys.foreign_key_columns fkc ON fk.object_id = fkc.constraint_object_id
    JOIN sys.columns c ON fkc.parent_object_id = c.object_id AND fkc.parent_column_id = c.column_id
    WHERE fk.parent_object_id = OBJECT_ID(N'EmailTemplates') AND c.name = 'ProjectId';
    
    IF @fkNameProjectId IS NOT NULL
        EXEC('ALTER TABLE [EmailTemplates] DROP CONSTRAINT ' + @fkNameProjectId);
    
    ALTER TABLE [EmailTemplates] ALTER COLUMN [ProjectId] UNIQUEIDENTIFIER NULL;
    PRINT 'Made ProjectId nullable for system templates';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'EmailTemplates') AND name = 'CampaignId')
BEGIN
    ALTER TABLE [EmailTemplates] ADD [CampaignId] UNIQUEIDENTIFIER NULL;
    PRINT 'Added CampaignId column to EmailTemplates';
END
GO

-- Make CampaignId nullable if it exists but is NOT NULL (required for system templates)
IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'EmailTemplates') AND name = 'CampaignId' AND is_nullable = 0)
BEGIN
    -- Drop foreign key constraint if exists
    DECLARE @fkName NVARCHAR(200);
    SELECT @fkName = fk.name
    FROM sys.foreign_keys fk
    JOIN sys.foreign_key_columns fkc ON fk.object_id = fkc.constraint_object_id
    JOIN sys.columns c ON fkc.parent_object_id = c.object_id AND fkc.parent_column_id = c.column_id
    WHERE fk.parent_object_id = OBJECT_ID(N'EmailTemplates') AND c.name = 'CampaignId';
    
    IF @fkName IS NOT NULL
        EXEC('ALTER TABLE [EmailTemplates] DROP CONSTRAINT ' + @fkName);
    
    ALTER TABLE [EmailTemplates] ALTER COLUMN [CampaignId] UNIQUEIDENTIFIER NULL;
    PRINT 'Made CampaignId nullable for system templates';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'EmailTemplates') AND name = 'TemplateType')
BEGIN
    ALTER TABLE [EmailTemplates] ADD [TemplateType] NVARCHAR(50) NULL DEFAULT 'Campaign';
    PRINT 'Added TemplateType column to EmailTemplates';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'EmailTemplates') AND name = 'IsDefault')
BEGIN
    ALTER TABLE [EmailTemplates] ADD [IsDefault] BIT NOT NULL DEFAULT 0;
    PRINT 'Added IsDefault column to EmailTemplates';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'EmailTemplates') AND name = 'IsActive')
BEGIN
    ALTER TABLE [EmailTemplates] ADD [IsActive] BIT NOT NULL DEFAULT 1;
    PRINT 'Added IsActive column to EmailTemplates';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'EmailTemplates') AND name = 'UpdatedAt')
BEGIN
    ALTER TABLE [EmailTemplates] ADD [UpdatedAt] DATETIME2 NULL;
    PRINT 'Added UpdatedAt column to EmailTemplates';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'EmailTemplates') AND name = 'CreatedAt')
BEGIN
    ALTER TABLE [EmailTemplates] ADD [CreatedAt] DATETIME2 NULL;
    PRINT 'Added CreatedAt column to EmailTemplates';
END
GO

-- Update any NULL CreatedAt values to GETUTCDATE()
UPDATE [EmailTemplates] SET [CreatedAt] = GETUTCDATE() WHERE [CreatedAt] IS NULL;
GO

-- Now make CreatedAt NOT NULL if it isn't already
IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'EmailTemplates') AND name = 'CreatedAt' AND is_nullable = 1)
BEGIN
    -- Need to drop and recreate default constraint if exists
    DECLARE @constraintName NVARCHAR(200);
    SELECT @constraintName = dc.name
    FROM sys.default_constraints dc
    JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
    WHERE c.object_id = OBJECT_ID(N'EmailTemplates') AND c.name = 'CreatedAt';
    
    IF @constraintName IS NOT NULL
        EXEC('ALTER TABLE [EmailTemplates] DROP CONSTRAINT ' + @constraintName);
    
    ALTER TABLE [EmailTemplates] ALTER COLUMN [CreatedAt] DATETIME2 NOT NULL;
    ALTER TABLE [EmailTemplates] ADD DEFAULT GETUTCDATE() FOR [CreatedAt];
    PRINT 'Made CreatedAt NOT NULL';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'EmailTemplates') AND name = 'Name')
BEGIN
    ALTER TABLE [EmailTemplates] ADD [Name] NVARCHAR(200) NULL;
    PRINT 'Added Name column to EmailTemplates';
END
GO

-- Update any NULL Name values
UPDATE [EmailTemplates] SET [Name] = ISNULL([TemplateType], 'Template') WHERE [Name] IS NULL OR [Name] = '';
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'EmailTemplates') AND name = 'Subject')
BEGIN
    ALTER TABLE [EmailTemplates] ADD [Subject] NVARCHAR(500) NULL;
    PRINT 'Added Subject column to EmailTemplates';
END
GO

-- Update any NULL Subject values
UPDATE [EmailTemplates] SET [Subject] = '' WHERE [Subject] IS NULL;
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'EmailTemplates') AND name = 'Body')
BEGIN
    ALTER TABLE [EmailTemplates] ADD [Body] NVARCHAR(MAX) NULL;
    PRINT 'Added Body column to EmailTemplates';
END
GO

-- Update any NULL Body values
UPDATE [EmailTemplates] SET [Body] = '' WHERE [Body] IS NULL;
GO

PRINT 'EmailTemplates migration completed successfully!';

-- =============================================
-- CampaignApiConfigs Table - Add Voice API columns
-- =============================================

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'CampaignApiConfigs') AND name = 'VoiceRequestTemplate')
BEGIN
    ALTER TABLE [CampaignApiConfigs] ADD [VoiceRequestTemplate] NVARCHAR(MAX) NULL;
    PRINT 'Added VoiceRequestTemplate column to CampaignApiConfigs';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'CampaignApiConfigs') AND name = 'VoiceHttpMethod')
BEGIN
    ALTER TABLE [CampaignApiConfigs] ADD [VoiceHttpMethod] NVARCHAR(10) NULL DEFAULT 'POST';
    PRINT 'Added VoiceHttpMethod column to CampaignApiConfigs';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'CampaignApiConfigs') AND name = 'VoiceHeaders')
BEGIN
    ALTER TABLE [CampaignApiConfigs] ADD [VoiceHeaders] NVARCHAR(MAX) NULL;
    PRINT 'Added VoiceHeaders column to CampaignApiConfigs';
END
GO

-- =============================================
-- CampaignApiConfigs Table - Add DialerMode column
-- =============================================

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'CampaignApiConfigs') AND name = 'DialerMode')
BEGIN
    ALTER TABLE [CampaignApiConfigs] ADD [DialerMode] NVARCHAR(20) NULL DEFAULT 'Manual';
    PRINT 'Added DialerMode column to CampaignApiConfigs';
END
GO

-- =============================================
-- CampaignStrategies Table - Add Working Window columns
-- =============================================

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'CampaignStrategies') AND name = 'WorkingWindowStart')
BEGIN
    ALTER TABLE [CampaignStrategies] ADD [WorkingWindowStart] TIME NULL;
    PRINT 'Added WorkingWindowStart column to CampaignStrategies';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'CampaignStrategies') AND name = 'WorkingWindowEnd')
BEGIN
    ALTER TABLE [CampaignStrategies] ADD [WorkingWindowEnd] TIME NULL;
    PRINT 'Added WorkingWindowEnd column to CampaignStrategies';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'CampaignStrategies') AND name = 'AutoStartScheduler')
BEGIN
    ALTER TABLE [CampaignStrategies] ADD [AutoStartScheduler] BIT NOT NULL DEFAULT 1;
    PRINT 'Added AutoStartScheduler column to CampaignStrategies';
END
GO

PRINT 'DialerMode and Working Window columns migration completed!';

-- =============================================
-- PlatformSettings Table - For storing platform-level configurations
-- =============================================

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'PlatformSettings')
BEGIN
    CREATE TABLE [PlatformSettings] (
        [Id] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWID(),
        [Key] NVARCHAR(100) NOT NULL,
        [Value] NVARCHAR(MAX) NULL,
        [Description] NVARCHAR(500) NULL,
        [CreatedAt] DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        [UpdatedAt] DATETIME2 NULL
    );
    
    CREATE UNIQUE INDEX [IX_PlatformSettings_Key] ON [PlatformSettings]([Key]);
    PRINT 'Created PlatformSettings table';
END
GO

PRINT 'PlatformSettings table migration completed!';

-- =============================================
-- Dispositions Table - Add new columns for email linking and datetime picker
-- =============================================

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'Dispositions') AND name = 'CampaignId')
BEGIN
    ALTER TABLE [Dispositions] ADD [CampaignId] UNIQUEIDENTIFIER NULL;
    PRINT 'Added CampaignId column to Dispositions';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'Dispositions') AND name = 'RequiresDateTime')
BEGIN
    ALTER TABLE [Dispositions] ADD [RequiresDateTime] BIT NOT NULL DEFAULT 0;
    PRINT 'Added RequiresDateTime column to Dispositions';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'Dispositions') AND name = 'LinkedEmailTemplateId')
BEGIN
    ALTER TABLE [Dispositions] ADD [LinkedEmailTemplateId] UNIQUEIDENTIFIER NULL;
    PRINT 'Added LinkedEmailTemplateId column to Dispositions';
END
GO

PRINT 'Dispositions columns migration completed!';

-- =============================================
-- Stored Procedure: Add Collection Campaign Dispositions
-- Usage: EXEC sp_AddCollectionDispositions @CampaignId = 'YOUR-CAMPAIGN-GUID'
-- =============================================

IF EXISTS (SELECT * FROM sys.procedures WHERE name = 'sp_AddCollectionDispositions')
    DROP PROCEDURE sp_AddCollectionDispositions;
GO

CREATE PROCEDURE sp_AddCollectionDispositions
    @CampaignId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;
    
    -- Get ProjectId from Campaign
    DECLARE @ProjectId UNIQUEIDENTIFIER;
    SELECT @ProjectId = ProjectId FROM Campaigns WHERE Id = @CampaignId;
    
    IF @ProjectId IS NULL
    BEGIN
        PRINT 'Campaign not found!';
        RETURN;
    END
    
    -- Delete existing dispositions for this campaign
    DELETE FROM Dispositions WHERE CampaignId = @CampaignId;
    
    -- Main Dispositions
    DECLARE @ConnectedId UNIQUEIDENTIFIER = NEWID();
    DECLARE @NotConnectedId UNIQUEIDENTIFIER = NEWID();
    DECLARE @PTPId UNIQUEIDENTIFIER = NEWID();
    DECLARE @RefuseToPayId UNIQUEIDENTIFIER = NEWID();
    DECLARE @DisputeId UNIQUEIDENTIFIER = NEWID();
    DECLARE @InvalidId UNIQUEIDENTIFIER = NEWID();
    
    -- Insert Main Dispositions
    INSERT INTO Dispositions (Id, ProjectId, CampaignId, Code, Name, ParentId, IsQualified, RequiresCallback, RequiresDateTime, DisplayOrder, IsActive, CreatedAt)
    VALUES 
        (@ConnectedId, @ProjectId, @CampaignId, 'CONNECTED', 'Connected', NULL, 0, 0, 0, 1, 1, GETUTCDATE()),
        (@NotConnectedId, @ProjectId, @CampaignId, 'NOT_CONNECTED', 'Not Connected', NULL, 0, 0, 0, 2, 1, GETUTCDATE()),
        (@PTPId, @ProjectId, @CampaignId, 'PTP', 'Promise to Pay', NULL, 1, 0, 0, 3, 1, GETUTCDATE()),
        (@RefuseToPayId, @ProjectId, @CampaignId, 'REFUSE_TO_PAY', 'Refuse to Pay', NULL, 0, 0, 0, 4, 1, GETUTCDATE()),
        (@DisputeId, @ProjectId, @CampaignId, 'DISPUTE', 'Dispute', NULL, 0, 0, 0, 5, 1, GETUTCDATE()),
        (@InvalidId, @ProjectId, @CampaignId, 'INVALID', 'Invalid/Wrong Contact', NULL, 0, 0, 0, 6, 1, GETUTCDATE());
    
    -- Sub-Dispositions for Connected
    INSERT INTO Dispositions (Id, ProjectId, CampaignId, Code, Name, ParentId, IsQualified, RequiresCallback, RequiresDateTime, DisplayOrder, IsActive, CreatedAt)
    VALUES 
        (NEWID(), @ProjectId, @CampaignId, 'CONNECTED_SPOKE_DEBTOR', 'Spoke to Debtor', @ConnectedId, 0, 0, 0, 1, 1, GETUTCDATE()),
        (NEWID(), @ProjectId, @CampaignId, 'CONNECTED_LEFT_MESSAGE', 'Left Message', @ConnectedId, 0, 0, 0, 2, 1, GETUTCDATE()),
        (NEWID(), @ProjectId, @CampaignId, 'CONNECTED_CALLBACK_REQ', 'Callback Requested', @ConnectedId, 0, 1, 1, 3, 1, GETUTCDATE()),
        (NEWID(), @ProjectId, @CampaignId, 'CONNECTED_THIRD_PARTY', 'Spoke to Third Party', @ConnectedId, 0, 0, 0, 4, 1, GETUTCDATE());
    
    -- Sub-Dispositions for Not Connected
    INSERT INTO Dispositions (Id, ProjectId, CampaignId, Code, Name, ParentId, IsQualified, RequiresCallback, RequiresDateTime, DisplayOrder, IsActive, CreatedAt)
    VALUES 
        (NEWID(), @ProjectId, @CampaignId, 'NC_NO_ANSWER', 'No Answer', @NotConnectedId, 0, 0, 0, 1, 1, GETUTCDATE()),
        (NEWID(), @ProjectId, @CampaignId, 'NC_BUSY', 'Busy', @NotConnectedId, 0, 0, 0, 2, 1, GETUTCDATE()),
        (NEWID(), @ProjectId, @CampaignId, 'NC_VOICEMAIL', 'Voicemail', @NotConnectedId, 0, 0, 0, 3, 1, GETUTCDATE()),
        (NEWID(), @ProjectId, @CampaignId, 'NC_CALL_BACK_LATER', 'Call Back Later', @NotConnectedId, 0, 1, 1, 4, 1, GETUTCDATE()),
        (NEWID(), @ProjectId, @CampaignId, 'NC_DISCONNECTED', 'Disconnected', @NotConnectedId, 0, 0, 0, 5, 1, GETUTCDATE());
    
    -- Sub-Dispositions for PTP
    INSERT INTO Dispositions (Id, ProjectId, CampaignId, Code, Name, ParentId, IsQualified, RequiresCallback, RequiresDateTime, DisplayOrder, IsActive, CreatedAt)
    VALUES 
        (NEWID(), @ProjectId, @CampaignId, 'PTP_FULL', 'PTP - Full Amount', @PTPId, 1, 0, 1, 1, 1, GETUTCDATE()),
        (NEWID(), @ProjectId, @CampaignId, 'PTP_PARTIAL', 'PTP - Partial Amount', @PTPId, 1, 0, 1, 2, 1, GETUTCDATE()),
        (NEWID(), @ProjectId, @CampaignId, 'PTP_INSTALLMENT', 'PTP - Installment Plan', @PTPId, 1, 0, 1, 3, 1, GETUTCDATE()),
        (NEWID(), @ProjectId, @CampaignId, 'PTP_ALREADY_PAID', 'Already Paid', @PTPId, 1, 0, 0, 4, 1, GETUTCDATE());
    
    -- Sub-Dispositions for Refuse to Pay
    INSERT INTO Dispositions (Id, ProjectId, CampaignId, Code, Name, ParentId, IsQualified, RequiresCallback, RequiresDateTime, DisplayOrder, IsActive, CreatedAt)
    VALUES 
        (NEWID(), @ProjectId, @CampaignId, 'RTP_NO_MONEY', 'No Money', @RefuseToPayId, 0, 0, 0, 1, 1, GETUTCDATE()),
        (NEWID(), @ProjectId, @CampaignId, 'RTP_HARDSHIP', 'Financial Hardship', @RefuseToPayId, 0, 0, 0, 2, 1, GETUTCDATE()),
        (NEWID(), @ProjectId, @CampaignId, 'RTP_NOT_RESPONSIBLE', 'Not Responsible', @RefuseToPayId, 0, 0, 0, 3, 1, GETUTCDATE()),
        (NEWID(), @ProjectId, @CampaignId, 'RTP_CEASE_DESIST', 'Cease and Desist', @RefuseToPayId, 0, 0, 0, 4, 1, GETUTCDATE());
    
    -- Sub-Dispositions for Dispute
    INSERT INTO Dispositions (Id, ProjectId, CampaignId, Code, Name, ParentId, IsQualified, RequiresCallback, RequiresDateTime, DisplayOrder, IsActive, CreatedAt)
    VALUES 
        (NEWID(), @ProjectId, @CampaignId, 'DISPUTE_AMOUNT', 'Disputes Amount', @DisputeId, 0, 0, 0, 1, 1, GETUTCDATE()),
        (NEWID(), @ProjectId, @CampaignId, 'DISPUTE_NOT_OWED', 'Disputes Debt - Not Owed', @DisputeId, 0, 0, 0, 2, 1, GETUTCDATE()),
        (NEWID(), @ProjectId, @CampaignId, 'DISPUTE_FRAUD', 'Disputes - Fraud/Identity Theft', @DisputeId, 0, 0, 0, 3, 1, GETUTCDATE()),
        (NEWID(), @ProjectId, @CampaignId, 'DISPUTE_VALIDATION_REQ', 'Validation Required', @DisputeId, 0, 0, 0, 4, 1, GETUTCDATE());
    
    -- Sub-Dispositions for Invalid
    INSERT INTO Dispositions (Id, ProjectId, CampaignId, Code, Name, ParentId, IsQualified, RequiresCallback, RequiresDateTime, DisplayOrder, IsActive, CreatedAt)
    VALUES 
        (NEWID(), @ProjectId, @CampaignId, 'INVALID_WRONG_NUMBER', 'Wrong Number', @InvalidId, 0, 0, 0, 1, 1, GETUTCDATE()),
        (NEWID(), @ProjectId, @CampaignId, 'INVALID_WRONG_PERSON', 'Wrong Person', @InvalidId, 0, 0, 0, 2, 1, GETUTCDATE()),
        (NEWID(), @ProjectId, @CampaignId, 'INVALID_DECEASED', 'Deceased', @InvalidId, 0, 0, 0, 3, 1, GETUTCDATE()),
        (NEWID(), @ProjectId, @CampaignId, 'INVALID_BANKRUPTCY', 'Bankruptcy', @InvalidId, 0, 0, 0, 4, 1, GETUTCDATE()),
        (NEWID(), @ProjectId, @CampaignId, 'INVALID_DNC', 'Do Not Call', @InvalidId, 0, 0, 0, 5, 1, GETUTCDATE());
    
    PRINT 'Collection campaign dispositions added successfully!';
    
    -- Return count of inserted dispositions
    SELECT COUNT(*) AS DispositionsCreated FROM Dispositions WHERE CampaignId = @CampaignId;
END
GO

PRINT 'Stored procedure sp_AddCollectionDispositions created successfully!';
PRINT 'Usage: EXEC sp_AddCollectionDispositions @CampaignId = ''YOUR-CAMPAIGN-GUID-HERE''';

-- =============================================
-- UserCampaignMappings Table - RBAC Campaign-Level Access
-- =============================================

IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[UserCampaignMappings]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[UserCampaignMappings](
        [Id] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWID(),
        [UserId] UNIQUEIDENTIFIER NOT NULL,
        [CampaignId] UNIQUEIDENTIFIER NOT NULL,
        [AccessLevel] INT NOT NULL DEFAULT 1, -- 0=ReadOnly, 1=Manager, 2=Admin
        [CreatedAt] DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        [CreatedBy] UNIQUEIDENTIFIER NULL,
        CONSTRAINT [FK_UserCampaignMappings_Users] FOREIGN KEY([UserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_UserCampaignMappings_Campaigns] FOREIGN KEY([CampaignId]) REFERENCES [dbo].[Campaigns] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [UQ_UserCampaignMappings_UserCampaign] UNIQUE ([UserId], [CampaignId])
    );
    PRINT 'Created UserCampaignMappings table';
END
GO

-- Create index for faster lookups
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_UserCampaignMappings_UserId' AND object_id = OBJECT_ID('UserCampaignMappings'))
BEGIN
    CREATE INDEX [IX_UserCampaignMappings_UserId] ON [dbo].[UserCampaignMappings] ([UserId]);
    PRINT 'Created index IX_UserCampaignMappings_UserId';
END
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_UserCampaignMappings_CampaignId' AND object_id = OBJECT_ID('UserCampaignMappings'))
BEGIN
    CREATE INDEX [IX_UserCampaignMappings_CampaignId] ON [dbo].[UserCampaignMappings] ([CampaignId]);
    PRINT 'Created index IX_UserCampaignMappings_CampaignId';
END
GO

PRINT 'RBAC UserCampaignMappings table setup complete!';
PRINT 'Access Levels: 0=ReadOnly, 1=Manager, 2=Admin';


-- =============================================
-- LeadDispositions Table - Add CampaignId and Channel columns
-- =============================================

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'LeadDispositions') AND name = 'CampaignId')
BEGIN
    ALTER TABLE [LeadDispositions] ADD [CampaignId] UNIQUEIDENTIFIER NULL;
    PRINT 'Added CampaignId column to LeadDispositions';
END
GO

-- Update CampaignId from Lead's CampaignId if null
UPDATE ld
SET ld.CampaignId = cl.CampaignId
FROM LeadDispositions ld
INNER JOIN CampaignLeads cl ON ld.LeadId = cl.Id
WHERE ld.CampaignId IS NULL;
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'LeadDispositions') AND name = 'Channel')
BEGIN
    ALTER TABLE [LeadDispositions] ADD [Channel] NVARCHAR(50) NULL;
    PRINT 'Added Channel column to LeadDispositions';
END
GO

-- Create index for faster lookups
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_LeadDispositions_CampaignId' AND object_id = OBJECT_ID('LeadDispositions'))
BEGIN
    CREATE INDEX [IX_LeadDispositions_CampaignId] ON [dbo].[LeadDispositions] ([CampaignId]);
    PRINT 'Created index IX_LeadDispositions_CampaignId';
END
GO

PRINT 'LeadDispositions CampaignId and Channel columns added!';
GO

-- =============================================
-- CampaignStrategies Table - Add DayWiseScheduleJson column
-- =============================================

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'CampaignStrategies') AND name = 'DayWiseScheduleJson')
BEGIN
    ALTER TABLE [CampaignStrategies] ADD [DayWiseScheduleJson] NVARCHAR(MAX) NULL;
    PRINT 'Added DayWiseScheduleJson column to CampaignStrategies';
END
GO

PRINT 'Day-wise scheduler column added!';
GO
