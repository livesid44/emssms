-- =============================================
-- Email Audit Table - Track ALL emails fetched from Graph API
-- Purpose: Record every email processed for last 7 days to identify gaps
-- Created: 2025-12-23
-- =============================================

-- Create EmailAudit table if it doesn't exist
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[EmailAudit]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[EmailAudit]
    (
        [Id] INT IDENTITY(1,1) PRIMARY KEY,
        [EmailConfigId] INT NULL,  -- Which email configuration was used
        [MessageId] NVARCHAR(500) NULL,  -- Graph API Message ID
        [InternetMessageId] NVARCHAR(500) NULL,  -- RFC 2822 Message-ID (unique identifier)
        [ConversationId] NVARCHAR(500) NULL,
        [FromEmail] NVARCHAR(500) NULL,
        [ToEmail] NVARCHAR(MAX) NULL,
        [Subject] NVARCHAR(MAX) NULL,
        [ReceivedDateTimeUtc] DATETIME2 NULL,  -- When email was received
        [FetchedDateTimeUtc] DATETIME2 NOT NULL DEFAULT GETUTCDATE(),  -- When we fetched it from Graph API
        [ProcessingStatus] NVARCHAR(50) NOT NULL,  -- 'Inserted', 'Duplicate', 'DeliveryFailure', 'Error'
        [InsertedToEmailDump] BIT NOT NULL DEFAULT 0,  -- Was it inserted into EmailDump table?
        [BypassReason] NVARCHAR(500) NULL,  -- If bypassed, why? (e.g., "Delivery failure: postmaster")
        [ErrorMessage] NVARCHAR(MAX) NULL,  -- Any errors during processing
        [PollingSessionId] NVARCHAR(100) NULL,  -- Track which polling session fetched this
        [CreatedAt] DATETIME2 NOT NULL DEFAULT GETUTCDATE()
    );

    -- Index for quick lookups by InternetMessageId
    CREATE NONCLUSTERED INDEX IX_EmailAudit_InternetMessageId 
        ON [dbo].[EmailAudit] ([InternetMessageId]);

    -- Index for cleanup query (delete records older than 7 days)
    CREATE NONCLUSTERED INDEX IX_EmailAudit_CreatedAt 
        ON [dbo].[EmailAudit] ([CreatedAt]);

    -- Index for filtering by EmailConfigId
    CREATE NONCLUSTERED INDEX IX_EmailAudit_EmailConfigId 
        ON [dbo].[EmailAudit] ([EmailConfigId]);

    -- Index for filtering by ProcessingStatus
    CREATE NONCLUSTERED INDEX IX_EmailAudit_ProcessingStatus 
        ON [dbo].[EmailAudit] ([ProcessingStatus]);

    PRINT 'EmailAudit table created successfully with indexes';
END
ELSE
BEGIN
    PRINT 'EmailAudit table already exists';
END
GO

-- =============================================
-- Stored Procedure: Cleanup old EmailAudit records (older than 7 days)
-- =============================================
IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[CleanupEmailAudit]') AND type in (N'P', N'PC'))
    DROP PROCEDURE [dbo].[CleanupEmailAudit]
GO

CREATE PROCEDURE [dbo].[CleanupEmailAudit]
AS
BEGIN
    SET NOCOUNT ON;
    
    DECLARE @CutoffDate DATETIME2 = DATEADD(DAY, -7, GETUTCDATE());
    DECLARE @DeletedCount INT;
    
    DELETE FROM [dbo].[EmailAudit]
    WHERE [CreatedAt] < @CutoffDate;
    
    SET @DeletedCount = @@ROWCOUNT;
    
    PRINT 'Deleted ' + CAST(@DeletedCount AS NVARCHAR(10)) + ' EmailAudit records older than 7 days';
    
    RETURN @DeletedCount;
END
GO

-- =============================================
-- Stored Procedure: Get Email Processing Summary
-- =============================================
IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[GetEmailProcessingSummary]') AND type in (N'P', N'PC'))
    DROP PROCEDURE [dbo].[GetEmailProcessingSummary]
GO

CREATE PROCEDURE [dbo].[GetEmailProcessingSummary]
    @EmailConfigId INT = NULL,
    @StartDate DATETIME2 = NULL,
    @EndDate DATETIME2 = NULL
AS
BEGIN
    SET NOCOUNT ON;
    
    -- Default to last 24 hours if not specified
    IF @StartDate IS NULL
        SET @StartDate = DATEADD(HOUR, -24, GETUTCDATE());
    
    IF @EndDate IS NULL
        SET @EndDate = GETUTCDATE();
    
    -- Summary by ProcessingStatus
    SELECT 
        ISNULL(ec.MailboxUserPrincipalName, 'Unknown') AS EmailConfiguration,
        ea.ProcessingStatus,
        COUNT(*) AS EmailCount,
        MIN(ea.ReceivedDateTimeUtc) AS OldestEmailReceived,
        MAX(ea.ReceivedDateTimeUtc) AS NewestEmailReceived,
        MIN(ea.FetchedDateTimeUtc) AS FirstFetched,
        MAX(ea.FetchedDateTimeUtc) AS LastFetched
    FROM [dbo].[EmailAudit] ea
    LEFT JOIN [dbo].[EmailConfiguration] ec ON ea.EmailConfigId = ec.Id
    WHERE ea.CreatedAt BETWEEN @StartDate AND @EndDate
        AND (@EmailConfigId IS NULL OR ea.EmailConfigId = @EmailConfigId)
    GROUP BY ec.MailboxUserPrincipalName, ea.ProcessingStatus
    ORDER BY EmailConfiguration, ProcessingStatus;
    
    -- Bypass reasons summary
    SELECT 
        ISNULL(ec.MailboxUserPrincipalName, 'Unknown') AS EmailConfiguration,
        ea.BypassReason,
        COUNT(*) AS BypassCount
    FROM [dbo].[EmailAudit] ea
    LEFT JOIN [dbo].[EmailConfiguration] ec ON ea.EmailConfigId = ec.Id
    WHERE ea.CreatedAt BETWEEN @StartDate AND @EndDate
        AND (@EmailConfigId IS NULL OR ea.EmailConfigId = @EmailConfigId)
        AND ea.BypassReason IS NOT NULL
    GROUP BY ec.MailboxUserPrincipalName, ea.BypassReason
    ORDER BY BypassCount DESC;
    
    -- Errors summary
    SELECT 
        ISNULL(ec.MailboxUserPrincipalName, 'Unknown') AS EmailConfiguration,
        LEFT(ea.ErrorMessage, 200) AS ErrorPreview,
        COUNT(*) AS ErrorCount
    FROM [dbo].[EmailAudit] ea
    LEFT JOIN [dbo].[EmailConfiguration] ec ON ea.EmailConfigId = ec.Id
    WHERE ea.CreatedAt BETWEEN @StartDate AND @EndDate
        AND (@EmailConfigId IS NULL OR ea.EmailConfigId = @EmailConfigId)
        AND ea.ErrorMessage IS NOT NULL
    GROUP BY ec.MailboxUserPrincipalName, LEFT(ea.ErrorMessage, 200)
    ORDER BY ErrorCount DESC;
END
GO

-- =============================================
-- Stored Procedure: Find Missing Emails
-- Compares emails in EmailAudit vs EmailDump to find gaps
-- =============================================
IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[FindMissingEmails]') AND type in (N'P', N'PC'))
    DROP PROCEDURE [dbo].[FindMissingEmails]
GO

CREATE PROCEDURE [dbo].[FindMissingEmails]
    @EmailConfigId INT = NULL,
    @StartDate DATETIME2 = NULL,
    @EndDate DATETIME2 = NULL
AS
BEGIN
    SET NOCOUNT ON;
    
    -- Default to last 24 hours if not specified
    IF @StartDate IS NULL
        SET @StartDate = DATEADD(HOUR, -24, GETUTCDATE());
    
    IF @EndDate IS NULL
        SET @EndDate = GETUTCDATE();
    
    -- Find emails that were marked as 'Inserted' in EmailAudit but don't exist in EmailDump
    SELECT 
        ISNULL(ec.MailboxUserPrincipalName, 'Unknown') AS EmailConfiguration,
        ea.MessageId,
        ea.InternetMessageId,
        ea.FromEmail,
        ea.Subject,
        ea.ReceivedDateTimeUtc,
        ea.FetchedDateTimeUtc,
        ea.ProcessingStatus,
        ea.ErrorMessage,
        CASE 
            WHEN ed.InternetMessageId IS NOT NULL THEN 'Found in EmailDump'
            ELSE 'MISSING from EmailDump'
        END AS Status
    FROM [dbo].[EmailAudit] ea
    LEFT JOIN [dbo].[EmailConfiguration] ec ON ea.EmailConfigId = ec.Id
    LEFT JOIN [dbo].[EmailDump] ed ON ea.InternetMessageId = ed.InternetMessageId
    WHERE ea.CreatedAt BETWEEN @StartDate AND @EndDate
        AND (@EmailConfigId IS NULL OR ea.EmailConfigId = @EmailConfigId)
        AND ea.ProcessingStatus = 'Inserted'
        AND ed.InternetMessageId IS NULL  -- Not found in EmailDump
    ORDER BY ea.ReceivedDateTimeUtc DESC;
    
    -- Summary count
    SELECT 
        COUNT(*) AS TotalMissingEmails
    FROM [dbo].[EmailAudit] ea
    LEFT JOIN [dbo].[EmailDump] ed ON ea.InternetMessageId = ed.InternetMessageId
    WHERE ea.CreatedAt BETWEEN @StartDate AND @EndDate
        AND (@EmailConfigId IS NULL OR ea.EmailConfigId = @EmailConfigId)
        AND ea.ProcessingStatus = 'Inserted'
        AND ed.InternetMessageId IS NULL;
END
GO

PRINT '=============================================';
PRINT 'EmailAudit table and stored procedures created successfully';
PRINT '=============================================';
PRINT '';
PRINT 'Usage Examples:';
PRINT '1. Get processing summary for last 24 hours:';
PRINT '   EXEC GetEmailProcessingSummary';
PRINT '';
PRINT '2. Get processing summary for specific config:';
PRINT '   EXEC GetEmailProcessingSummary @EmailConfigId = 1';
PRINT '';
PRINT '3. Find missing emails:';
PRINT '   EXEC FindMissingEmails';
PRINT '';
PRINT '4. Cleanup old records (run daily):';
PRINT '   EXEC CleanupEmailAudit';
PRINT '=============================================';
GO
