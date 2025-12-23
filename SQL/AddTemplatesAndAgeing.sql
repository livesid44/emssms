-- =============================================
-- Templates and Ageing Tables
-- Run this script to add Template Master, Ageing tracking, and Auto-Assignment support
-- =============================================

USE MailDb;
GO

-- =============================================
-- 1. Templates Table
-- =============================================
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Templates')
BEGIN
    CREATE TABLE Templates (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        Title NVARCHAR(200) NOT NULL,
        HtmlContent NVARCHAR(MAX) NOT NULL,
        IsActive BIT NOT NULL DEFAULT 1,
        CreatedAt DATETIME NOT NULL DEFAULT GETUTCDATE(),
        CreatedBy INT NULL,
        UpdatedAt DATETIME NULL,
        UpdatedBy INT NULL
    );
    
    PRINT 'Created Templates table';
END
GO

-- Add index on Templates
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Templates_IsActive')
BEGIN
    CREATE INDEX IX_Templates_IsActive ON Templates(IsActive);
    PRINT 'Created index IX_Templates_IsActive';
END
GO

-- =============================================
-- 2. Add Ageing columns to Interactions table
-- =============================================
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Interactions') AND name = 'AssignedAt')
BEGIN
    ALTER TABLE Interactions ADD AssignedAt DATETIME NULL;
    PRINT 'Added AssignedAt column to Interactions';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Interactions') AND name = 'ResolvedAt')
BEGIN
    ALTER TABLE Interactions ADD ResolvedAt DATETIME NULL;
    PRINT 'Added ResolvedAt column to Interactions';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Interactions') AND name = 'ClosedAt')
BEGIN
    ALTER TABLE Interactions ADD ClosedAt DATETIME NULL;
    PRINT 'Added ClosedAt column to Interactions';
END
GO

-- =============================================
-- 3. InteractionLogs Table for detailed tracking
-- =============================================
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'InteractionLogs')
BEGIN
    CREATE TABLE InteractionLogs (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        InteractionId INT NOT NULL,
        Action NVARCHAR(100) NOT NULL,
        OldValue NVARCHAR(500) NULL,
        NewValue NVARCHAR(500) NULL,
        PerformedBy INT NULL,
        PerformedAt DATETIME NOT NULL DEFAULT GETUTCDATE(),
        Remarks NVARCHAR(500) NULL
    );
    
    PRINT 'Created InteractionLogs table';
END
GO

-- Add indexes on InteractionLogs
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_InteractionLogs_InteractionId')
BEGIN
    CREATE INDEX IX_InteractionLogs_InteractionId ON InteractionLogs(InteractionId);
    PRINT 'Created index IX_InteractionLogs_InteractionId';
END
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_InteractionLogs_PerformedAt')
BEGIN
    CREATE INDEX IX_InteractionLogs_PerformedAt ON InteractionLogs(PerformedAt);
    PRINT 'Created index IX_InteractionLogs_PerformedAt';
END
GO

-- =============================================
-- 4. AutoAssignmentSettings Table
-- =============================================
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'AutoAssignmentSettings')
BEGIN
    CREATE TABLE AutoAssignmentSettings (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        MaxTicketsPerAgent INT NOT NULL DEFAULT 50,
        ExcludedAgentIds NVARCHAR(500) NULL,  -- Comma-separated user IDs
        AssignmentLogic NVARCHAR(20) NOT NULL DEFAULT 'ROUND_ROBIN', -- FIFO, LIFO, ROUND_ROBIN
        IsEnabled BIT NOT NULL DEFAULT 0,
        LastRunAt DATETIME NULL,
        LastRunStatus NVARCHAR(500) NULL,
        IntervalSeconds INT NOT NULL DEFAULT 300, -- 5 minutes default
        UpdatedAt DATETIME NULL,
        UpdatedBy INT NULL
    );
    
    -- Insert default settings row
    INSERT INTO AutoAssignmentSettings (MaxTicketsPerAgent, AssignmentLogic, IsEnabled, IntervalSeconds)
    VALUES (50, 'ROUND_ROBIN', 0, 300);
    
    PRINT 'Created AutoAssignmentSettings table with default values';
END
GO

-- =============================================
-- 5. Seed some sample templates
-- =============================================
IF NOT EXISTS (SELECT * FROM Templates WHERE Title = 'Acknowledgment')
BEGIN
    INSERT INTO Templates (Title, HtmlContent, IsActive, CreatedAt)
    VALUES 
    ('Acknowledgment', '<p>Dear Customer,</p><p>Thank you for reaching out to us. We have received your query and our team is looking into it. We will get back to you within 24-48 hours.</p><p>Best Regards,<br>Bank of Baroda Support Team</p>', 1, GETUTCDATE()),
    ('Resolution', '<p>Dear Customer,</p><p>We are pleased to inform you that your query has been resolved. Please find the details below:</p><p>[Add resolution details here]</p><p>If you have any further questions, please feel free to contact us.</p><p>Best Regards,<br>Bank of Baroda Support Team</p>', 1, GETUTCDATE()),
    ('Follow Up', '<p>Dear Customer,</p><p>We are following up on your previous query. Could you please provide the following additional information:</p><ul><li>[Information needed]</li></ul><p>This will help us resolve your issue faster.</p><p>Best Regards,<br>Bank of Baroda Support Team</p>', 1, GETUTCDATE()),
    ('Escalation Notice', '<p>Dear Customer,</p><p>Your query has been escalated to our senior team for further review. We understand the importance of your concern and are working diligently to resolve it.</p><p>You will receive an update within 24 hours.</p><p>Best Regards,<br>Bank of Baroda Support Team</p>', 1, GETUTCDATE());
    
    PRINT 'Inserted sample templates';
END
GO

-- =============================================
-- 6. Update existing interactions with IST timestamps
-- Convert existing UTC timestamps to IST (UTC + 5:30)
-- =============================================
-- Note: Run this only once to convert existing data
-- UPDATE Interactions SET CreatedAt = DATEADD(MINUTE, 330, CreatedAt) WHERE CreatedAt IS NOT NULL;
-- UPDATE EmailDump SET ReceivedAt = DATEADD(MINUTE, 330, ReceivedAt) WHERE ReceivedAt IS NOT NULL;

PRINT 'Templates and Ageing tables setup complete!';
PRINT 'Note: To convert existing UTC data to IST, uncomment and run the UPDATE statements in section 6.';
GO
