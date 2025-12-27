-- =============================================
-- Email Management System - Complete Production Schema
-- Compatible with SQL Server 2019 and later
-- =============================================
-- 
-- Run this script on a fresh database to create all tables,
-- indexes, stored procedures, and seed data.
--
-- Prerequisites:
--   1. Create database: CREATE DATABASE MailDb;
--   2. Run this script against MailDb
--
-- =============================================

USE [MailDb]
GO

SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

PRINT '=========================================='
PRINT 'Email Management System - Production Setup'
PRINT 'SQL Server 2019 Compatible'
PRINT '=========================================='
PRINT ''

-- =============================================
-- 1. USERS TABLE
-- =============================================
PRINT 'Creating Users table...'
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Users')
BEGIN
    CREATE TABLE [dbo].[Users] (
        [Id] INT IDENTITY(1,1) NOT NULL,
        [Username] NVARCHAR(100) NOT NULL,
        [PasswordHash] NVARCHAR(255) NOT NULL,
        [Email] NVARCHAR(255) NULL,
        [FullName] NVARCHAR(200) NULL,
        [Role] NVARCHAR(50) NOT NULL CONSTRAINT [DF_Users_Role] DEFAULT ('Agent'),
        [IsActive] BIT NOT NULL CONSTRAINT [DF_Users_IsActive] DEFAULT (1),
        [CreatedAt] DATETIME NOT NULL CONSTRAINT [DF_Users_CreatedAt] DEFAULT (GETUTCDATE()),
        [UpdatedAt] DATETIME NULL,
        CONSTRAINT [PK_Users] PRIMARY KEY CLUSTERED ([Id] ASC)
    )
    PRINT '  Created Users table'
END
ELSE
    PRINT '  Users table already exists'
GO

-- Users indexes
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Users_Username' AND object_id = OBJECT_ID('Users'))
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX [IX_Users_Username] ON [dbo].[Users] ([Username])
    PRINT '  Created IX_Users_Username'
END
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Users_Role' AND object_id = OBJECT_ID('Users'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_Users_Role] ON [dbo].[Users] ([Role]) INCLUDE ([Id], [Username], [FullName], [IsActive])
    PRINT '  Created IX_Users_Role'
END
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Users_IsActive' AND object_id = OBJECT_ID('Users'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_Users_IsActive] ON [dbo].[Users] ([IsActive]) INCLUDE ([Id], [Username], [Role])
    PRINT '  Created IX_Users_IsActive'
END
GO

-- Insert default admin user (password: Admin@123)
IF NOT EXISTS (SELECT * FROM Users WHERE Username = 'admin')
BEGIN
    INSERT INTO Users (Username, PasswordHash, Email, FullName, Role, IsActive)
    VALUES ('admin', 'jZae727K08KaOmKSgOaGzww/XVqGr/PKEgIMkjrcbJI=', 'admin@example.com', 'System Administrator', 'Manager', 1)
    PRINT '  Created default admin user (admin / Admin@123)'
END
GO

-- =============================================
-- 2. EMAIL CONFIGURATION TABLE
-- =============================================
PRINT ''
PRINT 'Creating EmailConfiguration table...'
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'EmailConfiguration')
BEGIN
    CREATE TABLE [dbo].[EmailConfiguration] (
        [Id] INT IDENTITY(1,1) NOT NULL,
        [TenantId] NVARCHAR(100) NOT NULL,
        [ClientId] NVARCHAR(100) NOT NULL,
        [ClientSecret] NVARCHAR(500) NOT NULL,
        [EmailId] NVARCHAR(255) NULL,
        [MailboxUserPrincipalName] NVARCHAR(255) NULL,
        [IsActive] BIT NOT NULL CONSTRAINT [DF_EmailConfig_IsActive] DEFAULT (1),
        [CreatedAt] DATETIME NOT NULL CONSTRAINT [DF_EmailConfig_CreatedAt] DEFAULT (GETUTCDATE()),
        [UpdatedAt] DATETIME NULL,
        CONSTRAINT [PK_EmailConfiguration] PRIMARY KEY CLUSTERED ([Id] ASC)
    )
    PRINT '  Created EmailConfiguration table'
END
ELSE
    PRINT '  EmailConfiguration table already exists'
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_EmailConfiguration_IsActive' AND object_id = OBJECT_ID('EmailConfiguration'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_EmailConfiguration_IsActive] ON [dbo].[EmailConfiguration] ([IsActive]) INCLUDE ([Id], [EmailId], [MailboxUserPrincipalName])
    PRINT '  Created IX_EmailConfiguration_IsActive'
END
GO

-- =============================================
-- 3. USER EMAIL ACCESS TABLE
-- =============================================
PRINT ''
PRINT 'Creating UserEmailAccess table...'
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'UserEmailAccess')
BEGIN
    CREATE TABLE [dbo].[UserEmailAccess] (
        [Id] INT IDENTITY(1,1) NOT NULL,
        [UserId] INT NOT NULL,
        [EmailConfigId] INT NOT NULL,
        [CreatedAt] DATETIME NOT NULL CONSTRAINT [DF_UserEmailAccess_CreatedAt] DEFAULT (GETUTCDATE()),
        CONSTRAINT [PK_UserEmailAccess] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_UserEmailAccess_Users] FOREIGN KEY ([UserId]) REFERENCES [dbo].[Users]([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_UserEmailAccess_EmailConfig] FOREIGN KEY ([EmailConfigId]) REFERENCES [dbo].[EmailConfiguration]([Id]) ON DELETE CASCADE,
        CONSTRAINT [UQ_UserEmailAccess] UNIQUE ([UserId], [EmailConfigId])
    )
    PRINT '  Created UserEmailAccess table'
END
ELSE
    PRINT '  UserEmailAccess table already exists'
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_UserEmailAccess_UserId' AND object_id = OBJECT_ID('UserEmailAccess'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_UserEmailAccess_UserId] ON [dbo].[UserEmailAccess] ([UserId]) INCLUDE ([EmailConfigId])
    PRINT '  Created IX_UserEmailAccess_UserId'
END
GO

-- =============================================
-- 4. INTERACTIONS TABLE
-- =============================================
PRINT ''
PRINT 'Creating Interactions table...'
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Interactions')
BEGIN
    CREATE TABLE [dbo].[Interactions] (
        [Id] INT IDENTITY(1,1) NOT NULL,
        [TicketId] NVARCHAR(50) NOT NULL,
        [Name] NVARCHAR(200) NULL,
        [Email] NVARCHAR(255) NULL,
        [Subject] NVARCHAR(500) NULL,
        [Status] NVARCHAR(50) NOT NULL CONSTRAINT [DF_Interactions_Status] DEFAULT ('Open'),
        [AssignedTo] INT NULL,
        [CreatedAt] DATETIME NOT NULL CONSTRAINT [DF_Interactions_CreatedAt] DEFAULT (GETUTCDATE()),
        [UpdatedAt] DATETIME NULL,
        [AssignedAt] DATETIME NULL,
        [ResolvedAt] DATETIME NULL,
        [ClosedAt] DATETIME NULL,
        [EmailConfigId] INT NULL,
        CONSTRAINT [PK_Interactions] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_Interactions_AssignedTo] FOREIGN KEY ([AssignedTo]) REFERENCES [dbo].[Users]([Id])
    )
    PRINT '  Created Interactions table'
END
ELSE
BEGIN
    -- Add columns if they don't exist
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Interactions') AND name = 'AssignedAt')
    BEGIN
        ALTER TABLE [dbo].[Interactions] ADD [AssignedAt] DATETIME NULL
        PRINT '  Added AssignedAt column'
    END
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Interactions') AND name = 'ResolvedAt')
    BEGIN
        ALTER TABLE [dbo].[Interactions] ADD [ResolvedAt] DATETIME NULL
        PRINT '  Added ResolvedAt column'
    END
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Interactions') AND name = 'ClosedAt')
    BEGIN
        ALTER TABLE [dbo].[Interactions] ADD [ClosedAt] DATETIME NULL
        PRINT '  Added ClosedAt column'
    END
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Interactions') AND name = 'EmailConfigId')
    BEGIN
        ALTER TABLE [dbo].[Interactions] ADD [EmailConfigId] INT NULL
        PRINT '  Added EmailConfigId column'
    END
    PRINT '  Interactions table already exists'
END
GO

-- Interactions indexes
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Interactions_TicketId' AND object_id = OBJECT_ID('Interactions'))
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX [IX_Interactions_TicketId] ON [dbo].[Interactions] ([TicketId])
    PRINT '  Created IX_Interactions_TicketId'
END
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Interactions_Status' AND object_id = OBJECT_ID('Interactions'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_Interactions_Status] ON [dbo].[Interactions] ([Status]) INCLUDE ([Id], [TicketId], [Name], [AssignedTo], [CreatedAt])
    PRINT '  Created IX_Interactions_Status'
END
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Interactions_AssignedTo' AND object_id = OBJECT_ID('Interactions'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_Interactions_AssignedTo] ON [dbo].[Interactions] ([AssignedTo]) INCLUDE ([Id], [TicketId], [Status], [CreatedAt])
    PRINT '  Created IX_Interactions_AssignedTo'
END
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Interactions_CreatedAt' AND object_id = OBJECT_ID('Interactions'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_Interactions_CreatedAt] ON [dbo].[Interactions] ([CreatedAt] DESC) INCLUDE ([Id], [TicketId], [Status], [AssignedTo])
    PRINT '  Created IX_Interactions_CreatedAt'
END
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Interactions_Status_CreatedAt' AND object_id = OBJECT_ID('Interactions'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_Interactions_Status_CreatedAt] ON [dbo].[Interactions] ([Status], [CreatedAt] DESC) INCLUDE ([Id], [TicketId], [AssignedTo])
    PRINT '  Created IX_Interactions_Status_CreatedAt'
END
GO

-- =============================================
-- 5. EMAIL DUMP TABLE
-- =============================================
PRINT ''
PRINT 'Creating EmailDump table...'
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'EmailDump')
BEGIN
    CREATE TABLE [dbo].[EmailDump] (
        [Id] INT IDENTITY(1,1) NOT NULL,
        [MessageId] NVARCHAR(500) NULL,
        [InternetMessageId] NVARCHAR(500) NULL,
        [ConversationId] NVARCHAR(500) NULL,
        [Subject] NVARCHAR(1000) NULL,
        [FromEmailId] NVARCHAR(255) NULL,
        [ToEmailId] NVARCHAR(MAX) NULL,
        [CcEmailId] NVARCHAR(MAX) NULL,
        [Body] NVARCHAR(MAX) NULL,
        [BodyPreview] NVARCHAR(1000) NULL,
        [ReceivedDateTime] DATETIME NULL,
        [SentDateTime] DATETIME NULL,
        [HasAttachments] BIT NULL CONSTRAINT [DF_EmailDump_HasAttachments] DEFAULT (0),
        [IsRead] BIT NULL CONSTRAINT [DF_EmailDump_IsRead] DEFAULT (0),
        [Importance] NVARCHAR(50) NULL,
        [Direction] NVARCHAR(20) NULL CONSTRAINT [DF_EmailDump_Direction] DEFAULT ('Incoming'),
        [InteractionId] INT NULL,
        [IsPendingSend] BIT NULL CONSTRAINT [DF_EmailDump_IsPendingSend] DEFAULT (0),
        [CreatedAt] DATETIME NOT NULL CONSTRAINT [DF_EmailDump_CreatedAt] DEFAULT (GETUTCDATE()),
        CONSTRAINT [PK_EmailDump] PRIMARY KEY CLUSTERED ([Id] ASC)
    )
    PRINT '  Created EmailDump table'
END
ELSE
BEGIN
    -- Add IsPendingSend column if it doesn't exist
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('EmailDump') AND name = 'IsPendingSend')
    BEGIN
        ALTER TABLE [dbo].[EmailDump] ADD [IsPendingSend] BIT NULL CONSTRAINT [DF_EmailDump_IsPendingSend] DEFAULT (0)
        PRINT '  Added IsPendingSend column'
    END
    PRINT '  EmailDump table already exists'
END
GO

-- EmailDump indexes
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_EmailDump_MessageId' AND object_id = OBJECT_ID('EmailDump'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_EmailDump_MessageId] ON [dbo].[EmailDump] ([MessageId])
    PRINT '  Created IX_EmailDump_MessageId'
END
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_EmailDump_InteractionId' AND object_id = OBJECT_ID('EmailDump'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_EmailDump_InteractionId] ON [dbo].[EmailDump] ([InteractionId]) INCLUDE ([Id], [Subject], [FromEmailId], [Direction], [ReceivedDateTime])
    PRINT '  Created IX_EmailDump_InteractionId'
END
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_EmailDump_Direction' AND object_id = OBJECT_ID('EmailDump'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_EmailDump_Direction] ON [dbo].[EmailDump] ([Direction])
    PRINT '  Created IX_EmailDump_Direction'
END
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_EmailDump_IsPendingSend' AND object_id = OBJECT_ID('EmailDump'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_EmailDump_IsPendingSend] ON [dbo].[EmailDump] ([IsPendingSend]) WHERE [IsPendingSend] = 1
    PRINT '  Created IX_EmailDump_IsPendingSend'
END
GO

-- Unique constraint on MessageId to prevent duplicates
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'UQ_EmailDump_MessageId' AND object_id = OBJECT_ID('EmailDump'))
BEGIN
    -- Only add unique constraint if there are no duplicates
    IF NOT EXISTS (SELECT MessageId FROM EmailDump GROUP BY MessageId HAVING COUNT(*) > 1 AND MessageId IS NOT NULL)
    BEGIN
        CREATE UNIQUE NONCLUSTERED INDEX [UQ_EmailDump_MessageId] ON [dbo].[EmailDump] ([MessageId]) WHERE [MessageId] IS NOT NULL
        PRINT '  Created UQ_EmailDump_MessageId'
    END
END
GO

-- =============================================
-- 6. ATTACHMENTS TABLE
-- =============================================
PRINT ''
PRINT 'Creating Attachments table...'
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Attachments')
BEGIN
    CREATE TABLE [dbo].[Attachments] (
        [Id] INT IDENTITY(1,1) NOT NULL,
        [EmailDumpId] INT NOT NULL,
        [FileName] NVARCHAR(500) NOT NULL,
        [FilePath] NVARCHAR(1000) NOT NULL,
        [ContentType] NVARCHAR(200) NULL,
        [FileSize] BIGINT NULL,
        [CreatedAt] DATETIME NOT NULL CONSTRAINT [DF_Attachments_CreatedAt] DEFAULT (GETUTCDATE()),
        CONSTRAINT [PK_Attachments] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_Attachments_EmailDump] FOREIGN KEY ([EmailDumpId]) REFERENCES [dbo].[EmailDump]([Id]) ON DELETE CASCADE
    )
    PRINT '  Created Attachments table'
END
ELSE
    PRINT '  Attachments table already exists'
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Attachments_EmailDumpId' AND object_id = OBJECT_ID('Attachments'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_Attachments_EmailDumpId] ON [dbo].[Attachments] ([EmailDumpId]) INCLUDE ([Id], [FileName], [FilePath])
    PRINT '  Created IX_Attachments_EmailDumpId'
END
GO

-- =============================================
-- 7. DISPOSITIONS TABLE
-- =============================================
PRINT ''
PRINT 'Creating Dispositions table...'
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Dispositions')
BEGIN
    CREATE TABLE [dbo].[Dispositions] (
        [Id] INT IDENTITY(1,1) NOT NULL,
        [Name] NVARCHAR(100) NOT NULL,
        [Description] NVARCHAR(500) NULL,
        [IsActive] BIT NOT NULL CONSTRAINT [DF_Dispositions_IsActive] DEFAULT (1),
        [CreatedAt] DATETIME NOT NULL CONSTRAINT [DF_Dispositions_CreatedAt] DEFAULT (GETUTCDATE()),
        [CreatedBy] NVARCHAR(100) NULL,
        [UpdatedAt] DATETIME NULL,
        [UpdatedBy] NVARCHAR(100) NULL,
        CONSTRAINT [PK_Dispositions] PRIMARY KEY CLUSTERED ([Id] ASC)
    )
    
    -- Insert default dispositions
    INSERT INTO [dbo].[Dispositions] ([Name], [Description]) VALUES
    ('Resolved', 'Issue has been resolved'),
    ('Pending Customer', 'Waiting for customer response'),
    ('Escalated', 'Issue escalated to higher level'),
    ('Duplicate', 'Duplicate ticket'),
    ('Not Applicable', 'Not applicable or spam')
    
    PRINT '  Created Dispositions table with seed data'
END
ELSE
    PRINT '  Dispositions table already exists'
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Dispositions_IsActive' AND object_id = OBJECT_ID('Dispositions'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_Dispositions_IsActive] ON [dbo].[Dispositions] ([IsActive])
    PRINT '  Created IX_Dispositions_IsActive'
END
GO

-- =============================================
-- 8. SUB-DISPOSITIONS TABLE
-- =============================================
PRINT ''
PRINT 'Creating SubDispositions table...'
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'SubDispositions')
BEGIN
    CREATE TABLE [dbo].[SubDispositions] (
        [Id] INT IDENTITY(1,1) NOT NULL,
        [DispositionId] INT NOT NULL,
        [Name] NVARCHAR(100) NOT NULL,
        [Description] NVARCHAR(500) NULL,
        [IsActive] BIT NOT NULL CONSTRAINT [DF_SubDispositions_IsActive] DEFAULT (1),
        [CreatedAt] DATETIME NOT NULL CONSTRAINT [DF_SubDispositions_CreatedAt] DEFAULT (GETUTCDATE()),
        [CreatedBy] NVARCHAR(100) NULL,
        [UpdatedAt] DATETIME NULL,
        [UpdatedBy] NVARCHAR(100) NULL,
        CONSTRAINT [PK_SubDispositions] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_SubDispositions_Dispositions] FOREIGN KEY ([DispositionId]) REFERENCES [dbo].[Dispositions]([Id]) ON DELETE CASCADE
    )
    
    -- Insert default sub-dispositions
    INSERT INTO [dbo].[SubDispositions] ([DispositionId], [Name], [Description])
    SELECT d.Id, 'First Contact Resolution', 'Resolved on first contact' FROM Dispositions d WHERE d.Name = 'Resolved'
    UNION ALL
    SELECT d.Id, 'Follow-up Required', 'Required follow-up' FROM Dispositions d WHERE d.Name = 'Resolved'
    UNION ALL
    SELECT d.Id, 'Awaiting Documents', 'Waiting for customer documents' FROM Dispositions d WHERE d.Name = 'Pending Customer'
    UNION ALL
    SELECT d.Id, 'Awaiting Confirmation', 'Waiting for customer confirmation' FROM Dispositions d WHERE d.Name = 'Pending Customer'
    
    PRINT '  Created SubDispositions table with seed data'
END
ELSE
    PRINT '  SubDispositions table already exists'
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_SubDispositions_DispositionId' AND object_id = OBJECT_ID('SubDispositions'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_SubDispositions_DispositionId] ON [dbo].[SubDispositions] ([DispositionId], [IsActive])
    PRINT '  Created IX_SubDispositions_DispositionId'
END
GO

-- =============================================
-- 9. ACTIONS TABLE
-- =============================================
PRINT ''
PRINT 'Creating Actions table...'
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Actions')
BEGIN
    CREATE TABLE [dbo].[Actions] (
        [Id] INT IDENTITY(1,1) NOT NULL,
        [InteractionId] INT NOT NULL,
        [ActionType] NVARCHAR(50) NOT NULL,
        [DispositionId] INT NULL,
        [SubDispositionId] INT NULL,
        [Remarks] NVARCHAR(MAX) NULL,
        [PerformedBy] NVARCHAR(100) NULL,
        [PerformedAt] DATETIME NOT NULL CONSTRAINT [DF_Actions_PerformedAt] DEFAULT (GETUTCDATE()),
        CONSTRAINT [PK_Actions] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [FK_Actions_Interactions] FOREIGN KEY ([InteractionId]) REFERENCES [dbo].[Interactions]([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_Actions_Dispositions] FOREIGN KEY ([DispositionId]) REFERENCES [dbo].[Dispositions]([Id]),
        CONSTRAINT [FK_Actions_SubDispositions] FOREIGN KEY ([SubDispositionId]) REFERENCES [dbo].[SubDispositions]([Id])
    )
    PRINT '  Created Actions table'
END
ELSE
    PRINT '  Actions table already exists'
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Actions_InteractionId' AND object_id = OBJECT_ID('Actions'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_Actions_InteractionId] ON [dbo].[Actions] ([InteractionId], [PerformedAt] DESC)
    PRINT '  Created IX_Actions_InteractionId'
END
GO

-- =============================================
-- 10. METADATA TABLE
-- =============================================
PRINT ''
PRINT 'Creating Metadata table...'
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Metadata')
BEGIN
    CREATE TABLE [dbo].[Metadata] (
        [Id] INT IDENTITY(1,1) NOT NULL,
        [Key] NVARCHAR(100) NOT NULL,
        [Value] NVARCHAR(MAX) NULL,
        [UpdatedAt] DATETIME NOT NULL CONSTRAINT [DF_Metadata_UpdatedAt] DEFAULT (GETUTCDATE()),
        CONSTRAINT [PK_Metadata] PRIMARY KEY CLUSTERED ([Id] ASC),
        CONSTRAINT [UQ_Metadata_Key] UNIQUE ([Key])
    )
    PRINT '  Created Metadata table'
END
ELSE
    PRINT '  Metadata table already exists'
GO

-- =============================================
-- 11. TEMPLATES TABLE
-- =============================================
PRINT ''
PRINT 'Creating Templates table...'
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Templates')
BEGIN
    CREATE TABLE [dbo].[Templates] (
        [Id] INT IDENTITY(1,1) NOT NULL,
        [Title] NVARCHAR(200) NOT NULL,
        [HtmlContent] NVARCHAR(MAX) NOT NULL,
        [IsActive] BIT NOT NULL CONSTRAINT [DF_Templates_IsActive] DEFAULT (1),
        [CreatedAt] DATETIME NOT NULL CONSTRAINT [DF_Templates_CreatedAt] DEFAULT (GETUTCDATE()),
        [CreatedBy] INT NULL,
        [UpdatedAt] DATETIME NULL,
        [UpdatedBy] INT NULL,
        CONSTRAINT [PK_Templates] PRIMARY KEY CLUSTERED ([Id] ASC)
    )
    
    -- Insert sample templates
    INSERT INTO [dbo].[Templates] ([Title], [HtmlContent], [IsActive])
    VALUES 
    ('Acknowledgment', '<p>Dear Customer,</p><p>Thank you for reaching out to us. We have received your query and our team is looking into it. We will get back to you within 24-48 hours.</p><p>Best Regards,<br>Bank of Baroda Support Team</p>', 1),
    ('Resolution', '<p>Dear Customer,</p><p>We are pleased to inform you that your query has been resolved. Please find the details below:</p><p>[Add resolution details here]</p><p>If you have any further questions, please feel free to contact us.</p><p>Best Regards,<br>Bank of Baroda Support Team</p>', 1),
    ('Follow Up', '<p>Dear Customer,</p><p>We are following up on your previous query. Could you please provide the following additional information:</p><ul><li>[Information needed]</li></ul><p>This will help us resolve your issue faster.</p><p>Best Regards,<br>Bank of Baroda Support Team</p>', 1),
    ('Escalation Notice', '<p>Dear Customer,</p><p>Your query has been escalated to our senior team for further review. We understand the importance of your concern and are working diligently to resolve it.</p><p>You will receive an update within 24 hours.</p><p>Best Regards,<br>Bank of Baroda Support Team</p>', 1)
    
    PRINT '  Created Templates table with sample data'
END
ELSE
    PRINT '  Templates table already exists'
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Templates_IsActive' AND object_id = OBJECT_ID('Templates'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_Templates_IsActive] ON [dbo].[Templates] ([IsActive])
    PRINT '  Created IX_Templates_IsActive'
END
GO

-- =============================================
-- 12. INTERACTION LOGS TABLE
-- =============================================
PRINT ''
PRINT 'Creating InteractionLogs table...'
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'InteractionLogs')
BEGIN
    CREATE TABLE [dbo].[InteractionLogs] (
        [Id] INT IDENTITY(1,1) NOT NULL,
        [InteractionId] INT NOT NULL,
        [Action] NVARCHAR(100) NOT NULL,
        [OldValue] NVARCHAR(500) NULL,
        [NewValue] NVARCHAR(500) NULL,
        [PerformedBy] INT NULL,
        [PerformedAt] DATETIME NOT NULL CONSTRAINT [DF_InteractionLogs_PerformedAt] DEFAULT (GETUTCDATE()),
        [Remarks] NVARCHAR(500) NULL,
        CONSTRAINT [PK_InteractionLogs] PRIMARY KEY CLUSTERED ([Id] ASC)
    )
    PRINT '  Created InteractionLogs table'
END
ELSE
    PRINT '  InteractionLogs table already exists'
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_InteractionLogs_InteractionId' AND object_id = OBJECT_ID('InteractionLogs'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_InteractionLogs_InteractionId] ON [dbo].[InteractionLogs] ([InteractionId])
    PRINT '  Created IX_InteractionLogs_InteractionId'
END
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_InteractionLogs_PerformedAt' AND object_id = OBJECT_ID('InteractionLogs'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_InteractionLogs_PerformedAt] ON [dbo].[InteractionLogs] ([PerformedAt])
    PRINT '  Created IX_InteractionLogs_PerformedAt'
END
GO

-- =============================================
-- 13. AUTO ASSIGNMENT SETTINGS TABLE
-- =============================================
PRINT ''
PRINT 'Creating AutoAssignmentSettings table...'
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'AutoAssignmentSettings')
BEGIN
    CREATE TABLE [dbo].[AutoAssignmentSettings] (
        [Id] INT IDENTITY(1,1) NOT NULL,
        [MaxTicketsPerAgent] INT NOT NULL CONSTRAINT [DF_AutoAssign_MaxTickets] DEFAULT (50),
        [ExcludedAgentIds] NVARCHAR(500) NULL,
        [AssignmentLogic] NVARCHAR(20) NOT NULL CONSTRAINT [DF_AutoAssign_Logic] DEFAULT ('ROUND_ROBIN'),
        [IsEnabled] BIT NOT NULL CONSTRAINT [DF_AutoAssign_IsEnabled] DEFAULT (0),
        [LastRunAt] DATETIME NULL,
        [LastRunStatus] NVARCHAR(500) NULL,
        [IntervalSeconds] INT NOT NULL CONSTRAINT [DF_AutoAssign_Interval] DEFAULT (300),
        [UpdatedAt] DATETIME NULL,
        [UpdatedBy] INT NULL,
        CONSTRAINT [PK_AutoAssignmentSettings] PRIMARY KEY CLUSTERED ([Id] ASC)
    )
    
    -- Insert default settings
    INSERT INTO [dbo].[AutoAssignmentSettings] ([MaxTicketsPerAgent], [AssignmentLogic], [IsEnabled], [IntervalSeconds])
    VALUES (50, 'ROUND_ROBIN', 0, 300)
    
    PRINT '  Created AutoAssignmentSettings table with default values'
END
ELSE
    PRINT '  AutoAssignmentSettings table already exists'
GO

-- =============================================
-- STORED PROCEDURES
-- =============================================
PRINT ''
PRINT 'Creating stored procedures...'

-- sp_RebuildAllIndexes
IF EXISTS (SELECT * FROM sys.procedures WHERE name = 'sp_RebuildAllIndexes')
    DROP PROCEDURE [dbo].[sp_RebuildAllIndexes]
GO

CREATE PROCEDURE [dbo].[sp_RebuildAllIndexes]
    @FragmentationThreshold FLOAT = 30.0
AS
BEGIN
    SET NOCOUNT ON;
    
    DECLARE @sql NVARCHAR(MAX) = ''
    DECLARE @tableName NVARCHAR(256)
    DECLARE @indexName NVARCHAR(256)
    DECLARE @schemaName NVARCHAR(256)
    
    DECLARE index_cursor CURSOR FOR
    SELECT 
        SCHEMA_NAME(t.schema_id) AS SchemaName,
        t.name AS TableName,
        i.name AS IndexName
    FROM sys.dm_db_index_physical_stats(DB_ID(), NULL, NULL, NULL, 'LIMITED') ps
    INNER JOIN sys.indexes i ON ps.object_id = i.object_id AND ps.index_id = i.index_id
    INNER JOIN sys.tables t ON i.object_id = t.object_id
    WHERE ps.avg_fragmentation_in_percent > @FragmentationThreshold
        AND i.name IS NOT NULL
        AND ps.page_count > 1000
    
    OPEN index_cursor
    FETCH NEXT FROM index_cursor INTO @schemaName, @tableName, @indexName
    
    WHILE @@FETCH_STATUS = 0
    BEGIN
        SET @sql = 'ALTER INDEX [' + @indexName + '] ON [' + @schemaName + '].[' + @tableName + '] REBUILD'
        PRINT '  Rebuilding: ' + @indexName
        EXEC sp_executesql @sql
        
        FETCH NEXT FROM index_cursor INTO @schemaName, @tableName, @indexName
    END
    
    CLOSE index_cursor
    DEALLOCATE index_cursor
    
    PRINT 'Index rebuild complete'
END
GO
PRINT '  Created sp_RebuildAllIndexes'
GO

-- sp_UpdateAllStatistics
IF EXISTS (SELECT * FROM sys.procedures WHERE name = 'sp_UpdateAllStatistics')
    DROP PROCEDURE [dbo].[sp_UpdateAllStatistics]
GO

CREATE PROCEDURE [dbo].[sp_UpdateAllStatistics]
AS
BEGIN
    SET NOCOUNT ON;
    EXEC sp_updatestats
    PRINT 'Statistics update complete'
END
GO
PRINT '  Created sp_UpdateAllStatistics'
GO

-- sp_GetAgeingReport
IF EXISTS (SELECT * FROM sys.procedures WHERE name = 'sp_GetAgeingReport')
    DROP PROCEDURE [dbo].[sp_GetAgeingReport]
GO

CREATE PROCEDURE [dbo].[sp_GetAgeingReport]
    @StartDate DATETIME = NULL,
    @EndDate DATETIME = NULL
AS
BEGIN
    SET NOCOUNT ON;
    
    IF @StartDate IS NULL SET @StartDate = DATEADD(DAY, -30, GETUTCDATE())
    IF @EndDate IS NULL SET @EndDate = GETUTCDATE()
    
    -- Summary by ageing bucket
    SELECT 
        CASE 
            WHEN DATEDIFF(HOUR, CreatedAt, ISNULL(AssignedAt, GETUTCDATE())) <= 24 THEN 'Green (< 24h)'
            WHEN DATEDIFF(HOUR, CreatedAt, ISNULL(AssignedAt, GETUTCDATE())) <= 48 THEN 'Yellow (24-48h)'
            ELSE 'Red (> 48h)'
        END AS AgeingBucket,
        COUNT(*) AS TicketCount,
        AVG(DATEDIFF(HOUR, CreatedAt, ISNULL(AssignedAt, GETUTCDATE()))) AS AvgHoursToAssign
    FROM Interactions
    WHERE CreatedAt BETWEEN @StartDate AND @EndDate
    GROUP BY 
        CASE 
            WHEN DATEDIFF(HOUR, CreatedAt, ISNULL(AssignedAt, GETUTCDATE())) <= 24 THEN 'Green (< 24h)'
            WHEN DATEDIFF(HOUR, CreatedAt, ISNULL(AssignedAt, GETUTCDATE())) <= 48 THEN 'Yellow (24-48h)'
            ELSE 'Red (> 48h)'
        END
    ORDER BY 
        CASE AgeingBucket 
            WHEN 'Green (< 24h)' THEN 1 
            WHEN 'Yellow (24-48h)' THEN 2 
            ELSE 3 
        END
END
GO
PRINT '  Created sp_GetAgeingReport'
GO

-- sp_GetAgentPerformance
IF EXISTS (SELECT * FROM sys.procedures WHERE name = 'sp_GetAgentPerformance')
    DROP PROCEDURE [dbo].[sp_GetAgentPerformance]
GO

CREATE PROCEDURE [dbo].[sp_GetAgentPerformance]
    @StartDate DATETIME = NULL,
    @EndDate DATETIME = NULL
AS
BEGIN
    SET NOCOUNT ON;
    
    IF @StartDate IS NULL SET @StartDate = DATEADD(DAY, -30, GETDATE())
    IF @EndDate IS NULL SET @EndDate = GETDATE()
    
    SELECT 
        u.Id AS AgentId,
        u.FullName AS AgentName,
        COUNT(i.Id) AS TotalAssigned,
        SUM(CASE WHEN i.Status = 'Resolved' THEN 1 ELSE 0 END) AS Resolved,
        SUM(CASE WHEN i.Status = 'Open' THEN 1 ELSE 0 END) AS OpenTickets,
        AVG(DATEDIFF(HOUR, i.CreatedAt, ISNULL(i.ResolvedAt, GETUTCDATE()))) AS AvgResolutionHours
    FROM Users u
    LEFT JOIN Interactions i ON u.Id = i.AssignedTo AND i.CreatedAt BETWEEN @StartDate AND @EndDate
    WHERE u.Role = 'Agent' AND u.IsActive = 1
    GROUP BY u.Id, u.FullName
    ORDER BY TotalAssigned DESC
END
GO
PRINT '  Created sp_GetAgentPerformance'
GO

-- =============================================
-- SUMMARY
-- =============================================
PRINT ''
PRINT '=========================================='
PRINT 'Production Schema Setup Complete!'
PRINT '=========================================='
PRINT ''
PRINT 'Tables created:'
PRINT '  - Users (with admin user: admin / Admin@123)'
PRINT '  - EmailConfiguration'
PRINT '  - UserEmailAccess'
PRINT '  - Interactions'
PRINT '  - EmailDump'
PRINT '  - Attachments'
PRINT '  - Dispositions (with seed data)'
PRINT '  - SubDispositions (with seed data)'
PRINT '  - Actions'
PRINT '  - Metadata'
PRINT '  - Templates (with sample templates)'
PRINT '  - InteractionLogs'
PRINT '  - AutoAssignmentSettings'
PRINT ''
PRINT 'Stored Procedures created:'
PRINT '  - sp_RebuildAllIndexes'
PRINT '  - sp_UpdateAllStatistics'
PRINT '  - sp_GetAgeingReport'
PRINT '  - sp_GetAgentPerformance'
PRINT ''
PRINT 'Performance Indexes created on all tables'
PRINT ''
PRINT 'Maintenance Schedule:'
PRINT '  Weekly: EXEC sp_RebuildAllIndexes'
PRINT '  Daily:  EXEC sp_UpdateAllStatistics'
PRINT '=========================================='
GO
