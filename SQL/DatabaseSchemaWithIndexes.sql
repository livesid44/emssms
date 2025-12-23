-- =============================================================================
-- Email Management System - Complete Database Schema
-- With Foreign Keys, Indexes, and Performance Optimizations
-- =============================================================================

-- Run this script to ensure all tables have proper relationships and indexes
-- This script is idempotent - safe to run multiple times

USE [MailDb]
GO

-- =============================================================================
-- 1. USERS TABLE - Core user management
-- =============================================================================

-- Create Users table if not exists
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Users')
BEGIN
    CREATE TABLE [dbo].[Users] (
        [Id] INT IDENTITY(1,1) PRIMARY KEY,
        [Username] NVARCHAR(100) NOT NULL,
        [PasswordHash] NVARCHAR(255) NOT NULL,
        [Email] NVARCHAR(255) NULL,
        [FullName] NVARCHAR(200) NULL,
        [Role] NVARCHAR(50) NOT NULL DEFAULT 'Agent',
        [IsActive] BIT NOT NULL DEFAULT 1,
        [CreatedAt] DATETIME NOT NULL DEFAULT GETDATE(),
        [UpdatedAt] DATETIME NULL
    )
END
GO

-- Unique index on Username
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Users_Username' AND object_id = OBJECT_ID('Users'))
    CREATE UNIQUE NONCLUSTERED INDEX [IX_Users_Username] ON [dbo].[Users] ([Username])
GO

-- Index on Role for filtering
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Users_Role' AND object_id = OBJECT_ID('Users'))
    CREATE NONCLUSTERED INDEX [IX_Users_Role] ON [dbo].[Users] ([Role]) INCLUDE ([Id], [Username], [FullName], [IsActive])
GO

-- Index on IsActive for active user queries
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Users_IsActive' AND object_id = OBJECT_ID('Users'))
    CREATE NONCLUSTERED INDEX [IX_Users_IsActive] ON [dbo].[Users] ([IsActive]) INCLUDE ([Id], [Username], [Role])
GO

-- =============================================================================
-- 2. EMAIL CONFIGURATION TABLE - Graph API settings
-- =============================================================================

-- EmailConfiguration table should already exist
-- Add indexes if missing
IF EXISTS (SELECT * FROM sys.tables WHERE name = 'EmailConfiguration')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_EmailConfiguration_IsActive' AND object_id = OBJECT_ID('EmailConfiguration'))
        CREATE NONCLUSTERED INDEX [IX_EmailConfiguration_IsActive] ON [dbo].[EmailConfiguration] ([IsActive]) INCLUDE ([Id], [EmailId], [MailboxUserPrincipalName])

    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_EmailConfiguration_EmailId' AND object_id = OBJECT_ID('EmailConfiguration'))
        CREATE NONCLUSTERED INDEX [IX_EmailConfiguration_EmailId] ON [dbo].[EmailConfiguration] ([EmailId])
END
GO

-- =============================================================================
-- 3. USER EMAIL ACCESS TABLE - User to Email Config mapping
-- =============================================================================

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'UserEmailAccess')
BEGIN
    CREATE TABLE [dbo].[UserEmailAccess] (
        [Id] INT IDENTITY(1,1) PRIMARY KEY,
        [UserId] INT NOT NULL,
        [EmailConfigId] INT NOT NULL,
        [CreatedAt] DATETIME NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT [FK_UserEmailAccess_Users] FOREIGN KEY ([UserId]) REFERENCES [dbo].[Users]([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_UserEmailAccess_EmailConfig] FOREIGN KEY ([EmailConfigId]) REFERENCES [dbo].[EmailConfiguration]([Id]) ON DELETE CASCADE,
        CONSTRAINT [UQ_UserEmailAccess] UNIQUE ([UserId], [EmailConfigId])
    )
END
GO

-- Index for user lookup
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_UserEmailAccess_UserId' AND object_id = OBJECT_ID('UserEmailAccess'))
    CREATE NONCLUSTERED INDEX [IX_UserEmailAccess_UserId] ON [dbo].[UserEmailAccess] ([UserId]) INCLUDE ([EmailConfigId])
GO

-- =============================================================================
-- 4. INTERACTIONS TABLE - Tickets/Cases
-- =============================================================================

-- Add indexes to Interactions table
IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Interactions')
BEGIN
    -- Index on Status for filtering
    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Interactions_Status' AND object_id = OBJECT_ID('Interactions'))
        CREATE NONCLUSTERED INDEX [IX_Interactions_Status] ON [dbo].[Interactions] ([Status]) INCLUDE ([Id], [TicketId], [Name], [AssignedTo], [CreatedAt])

    -- Index on AssignedTo for agent workload queries
    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Interactions_AssignedTo' AND object_id = OBJECT_ID('Interactions'))
        CREATE NONCLUSTERED INDEX [IX_Interactions_AssignedTo] ON [dbo].[Interactions] ([AssignedTo]) INCLUDE ([Id], [TicketId], [Status], [CreatedAt])

    -- Index on CreatedAt for date range queries
    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Interactions_CreatedAt' AND object_id = OBJECT_ID('Interactions'))
        CREATE NONCLUSTERED INDEX [IX_Interactions_CreatedAt] ON [dbo].[Interactions] ([CreatedAt] DESC) INCLUDE ([Id], [TicketId], [Status], [AssignedTo])

    -- Composite index for dashboard queries
    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Interactions_Status_CreatedAt' AND object_id = OBJECT_ID('Interactions'))
        CREATE NONCLUSTERED INDEX [IX_Interactions_Status_CreatedAt] ON [dbo].[Interactions] ([Status], [CreatedAt] DESC) INCLUDE ([Id], [TicketId], [AssignedTo])
END
GO

-- =============================================================================
-- 5. EMAIL DUMP TABLE - Raw email storage
-- =============================================================================

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'EmailDump')
BEGIN
    -- Index on MessageId for duplicate detection
    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_EmailDump_MessageId' AND object_id = OBJECT_ID('EmailDump'))
        CREATE NONCLUSTERED INDEX [IX_EmailDump_MessageId] ON [dbo].[EmailDump] ([MessageId])

    -- Index on InteractionId for conversation lookup
    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_EmailDump_InteractionId' AND object_id = OBJECT_ID('EmailDump'))
        CREATE NONCLUSTERED INDEX [IX_EmailDump_InteractionId] ON [dbo].[EmailDump] ([InteractionId]) INCLUDE ([Id], [Subject], [FromEmailId], [Direction], [ReceivedDateTime])

    -- Index on Direction for filtering incoming/outgoing
    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_EmailDump_Direction' AND object_id = OBJECT_ID('EmailDump'))
        CREATE NONCLUSTERED INDEX [IX_EmailDump_Direction] ON [dbo].[EmailDump] ([Direction])

    -- Index for pending send emails
    IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('EmailDump') AND name = 'IsPendingSend')
    BEGIN
        IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_EmailDump_IsPendingSend' AND object_id = OBJECT_ID('EmailDump'))
            CREATE NONCLUSTERED INDEX [IX_EmailDump_IsPendingSend] ON [dbo].[EmailDump] ([IsPendingSend]) WHERE [IsPendingSend] = 1
    END
END
GO

-- =============================================================================
-- 6. ATTACHMENTS TABLE
-- =============================================================================

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Attachments')
BEGIN
    -- Index on EmailDumpId for attachment lookup
    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Attachments_EmailDumpId' AND object_id = OBJECT_ID('Attachments'))
        CREATE NONCLUSTERED INDEX [IX_Attachments_EmailDumpId] ON [dbo].[Attachments] ([EmailDumpId]) INCLUDE ([Id], [FileName], [FilePath])
END
GO

-- =============================================================================
-- 7. DISPOSITIONS TABLE - Ticket resolution categories
-- =============================================================================

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Dispositions')
BEGIN
    CREATE TABLE [dbo].[Dispositions] (
        [Id] INT IDENTITY(1,1) PRIMARY KEY,
        [Name] NVARCHAR(100) NOT NULL,
        [Description] NVARCHAR(500) NULL,
        [IsActive] BIT NOT NULL DEFAULT 1,
        [DisplayOrder] INT NOT NULL DEFAULT 0,
        [CreatedAt] DATETIME NOT NULL DEFAULT GETUTCDATE(),
        [CreatedBy] NVARCHAR(100) NULL,
        [UpdatedAt] DATETIME NULL,
        [UpdatedBy] NVARCHAR(100) NULL
    )
    
    -- Insert default dispositions
    INSERT INTO [dbo].[Dispositions] ([Name], [Description], [DisplayOrder]) VALUES
    ('Resolved', 'Issue has been resolved', 1),
    ('Pending Customer', 'Waiting for customer response', 2),
    ('Escalated', 'Issue escalated to higher level', 3),
    ('Duplicate', 'Duplicate ticket', 4),
    ('Not Applicable', 'Not applicable or spam', 5)
END
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Dispositions_IsActive' AND object_id = OBJECT_ID('Dispositions'))
    CREATE NONCLUSTERED INDEX [IX_Dispositions_IsActive] ON [dbo].[Dispositions] ([IsActive], [DisplayOrder])
GO

-- =============================================================================
-- 8. SUB-DISPOSITIONS TABLE
-- =============================================================================

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'SubDispositions')
BEGIN
    CREATE TABLE [dbo].[SubDispositions] (
        [Id] INT IDENTITY(1,1) PRIMARY KEY,
        [DispositionId] INT NOT NULL,
        [Name] NVARCHAR(100) NOT NULL,
        [Description] NVARCHAR(500) NULL,
        [IsActive] BIT NOT NULL DEFAULT 1,
        [DisplayOrder] INT NOT NULL DEFAULT 0,
        [CreatedAt] DATETIME NOT NULL DEFAULT GETUTCDATE(),
        [CreatedBy] NVARCHAR(100) NULL,
        [UpdatedAt] DATETIME NULL,
        [UpdatedBy] NVARCHAR(100) NULL,
        CONSTRAINT [FK_SubDispositions_Dispositions] FOREIGN KEY ([DispositionId]) REFERENCES [dbo].[Dispositions]([Id]) ON DELETE CASCADE
    )
    
    -- Insert default sub-dispositions
    INSERT INTO [dbo].[SubDispositions] ([DispositionId], [Name], [Description], [DisplayOrder])
    SELECT d.Id, 'First Contact Resolution', 'Resolved on first contact', 1 FROM Dispositions d WHERE d.Name = 'Resolved'
    UNION ALL
    SELECT d.Id, 'Follow-up Required', 'Required follow-up', 2 FROM Dispositions d WHERE d.Name = 'Resolved'
    UNION ALL
    SELECT d.Id, 'Awaiting Documents', 'Waiting for customer documents', 1 FROM Dispositions d WHERE d.Name = 'Pending Customer'
    UNION ALL
    SELECT d.Id, 'Awaiting Confirmation', 'Waiting for customer confirmation', 2 FROM Dispositions d WHERE d.Name = 'Pending Customer'
END
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_SubDispositions_DispositionId' AND object_id = OBJECT_ID('SubDispositions'))
    CREATE NONCLUSTERED INDEX [IX_SubDispositions_DispositionId] ON [dbo].[SubDispositions] ([DispositionId], [IsActive], [DisplayOrder])
GO

-- =============================================================================
-- 9. ACTIONS TABLE - Activity log for interactions
-- =============================================================================

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Actions')
BEGIN
    CREATE TABLE [dbo].[Actions] (
        [Id] INT IDENTITY(1,1) PRIMARY KEY,
        [InteractionId] INT NOT NULL,
        [ActionType] NVARCHAR(50) NOT NULL,
        [DispositionId] INT NULL,
        [SubDispositionId] INT NULL,
        [Remarks] NVARCHAR(MAX) NULL,
        [PerformedBy] NVARCHAR(100) NULL,
        [PerformedAt] DATETIME NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT [FK_Actions_Interactions] FOREIGN KEY ([InteractionId]) REFERENCES [dbo].[Interactions]([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_Actions_Dispositions] FOREIGN KEY ([DispositionId]) REFERENCES [dbo].[Dispositions]([Id]),
        CONSTRAINT [FK_Actions_SubDispositions] FOREIGN KEY ([SubDispositionId]) REFERENCES [dbo].[SubDispositions]([Id])
    )
END
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Actions_InteractionId' AND object_id = OBJECT_ID('Actions'))
    CREATE NONCLUSTERED INDEX [IX_Actions_InteractionId] ON [dbo].[Actions] ([InteractionId], [PerformedAt] DESC)
GO

-- =============================================================================
-- 10. METADATA TABLE - System settings
-- =============================================================================

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Metadata')
BEGIN
    CREATE TABLE [dbo].[Metadata] (
        [Id] INT IDENTITY(1,1) PRIMARY KEY,
        [Key] NVARCHAR(100) NOT NULL,
        [Value] NVARCHAR(MAX) NULL,
        [UpdatedAt] DATETIME NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT [UQ_Metadata_Key] UNIQUE ([Key])
    )
END
GO

-- =============================================================================
-- INDEX MAINTENANCE - Rebuild fragmented indexes
-- =============================================================================

-- Create stored procedure to rebuild indexes
IF EXISTS (SELECT * FROM sys.procedures WHERE name = 'sp_RebuildAllIndexes')
    DROP PROCEDURE sp_RebuildAllIndexes
GO

CREATE PROCEDURE [dbo].[sp_RebuildAllIndexes]
    @FragmentationThreshold FLOAT = 30.0
AS
BEGIN
    SET NOCOUNT ON;
    
    DECLARE @sql NVARCHAR(MAX) = ''
    
    SELECT @sql = @sql + 
        'ALTER INDEX [' + i.name + '] ON [' + SCHEMA_NAME(t.schema_id) + '].[' + t.name + '] REBUILD; '
    FROM sys.dm_db_index_physical_stats(DB_ID(), NULL, NULL, NULL, 'LIMITED') ps
    INNER JOIN sys.indexes i ON ps.object_id = i.object_id AND ps.index_id = i.index_id
    INNER JOIN sys.tables t ON i.object_id = t.object_id
    WHERE ps.avg_fragmentation_in_percent > @FragmentationThreshold
        AND i.name IS NOT NULL
        AND ps.page_count > 1000
    
    IF LEN(@sql) > 0
        EXEC sp_executesql @sql
    
    PRINT 'Index rebuild complete'
END
GO

-- =============================================================================
-- UPDATE STATISTICS
-- =============================================================================

IF EXISTS (SELECT * FROM sys.procedures WHERE name = 'sp_UpdateAllStatistics')
    DROP PROCEDURE sp_UpdateAllStatistics
GO

CREATE PROCEDURE [dbo].[sp_UpdateAllStatistics]
AS
BEGIN
    SET NOCOUNT ON;
    EXEC sp_updatestats
    PRINT 'Statistics update complete'
END
GO

-- =============================================================================
-- SUMMARY
-- =============================================================================

PRINT '==================================================================='
PRINT 'Database Schema Setup Complete!'
PRINT '==================================================================='
PRINT ''
PRINT 'Tables created/verified:'
PRINT '  - Users (with indexes)'
PRINT '  - EmailConfiguration (with indexes)'
PRINT '  - UserEmailAccess (with FK constraints)'
PRINT '  - Interactions (with performance indexes)'
PRINT '  - EmailDump (with indexes)'
PRINT '  - Attachments (with indexes)'
PRINT '  - Dispositions (with seed data)'
PRINT '  - SubDispositions (with FK and seed data)'
PRINT '  - Actions (with FK constraints)'
PRINT '  - Metadata'
PRINT ''
PRINT 'Stored Procedures created:'
PRINT '  - sp_RebuildAllIndexes'
PRINT '  - sp_UpdateAllStatistics'
PRINT ''
PRINT 'To maintain performance, schedule these procedures:'
PRINT '  EXEC sp_RebuildAllIndexes  -- Weekly'
PRINT '  EXEC sp_UpdateAllStatistics  -- Daily'
PRINT '==================================================================='
GO
