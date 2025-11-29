-- =================================================================
-- FIX ORPHANED EMAILS - Link EmailDump records to Interactions
-- =================================================================
-- This script fixes emails that have been inserted into EmailDump
-- but do not have an InteractionId linked
-- =================================================================

USE MailDb
GO

SET NOCOUNT ON;

PRINT '=================================================='
PRINT 'Fix Orphaned Emails Script'
PRINT 'Started: ' + CONVERT(VARCHAR, GETDATE(), 120)
PRINT '=================================================='

-- Step 1: Show current orphaned emails count
PRINT ''
PRINT 'Step 1: Checking for orphaned emails...'
SELECT 
    'Orphaned Emails (no InteractionId)' AS Status,
    COUNT(*) AS Count
FROM dbo.EmailDump 
WHERE InteractionId IS NULL 
AND Direction = 'Incoming';

-- Step 2: Show interactions without linked emails
PRINT ''
PRINT 'Step 2: Checking for interactions without emails...'
SELECT 
    'Interactions without emails' AS Status,
    COUNT(*) AS Count
FROM dbo.Interactions i
LEFT JOIN dbo.EmailDump e ON e.InteractionId = i.Id
WHERE e.Id IS NULL;

-- Step 3: Create interactions for orphaned emails
PRINT ''
PRINT 'Step 3: Creating interactions for orphaned emails...'

DECLARE @EmailId NVARCHAR(50)
DECLARE @FromEmail NVARCHAR(500)
DECLARE @Subject NVARCHAR(1000)
DECLARE @ReceivedAt DATETIME2
DECLARE @NewInteractionId NVARCHAR(50)
DECLARE @NewTicketId NVARCHAR(50)
DECLARE @CreatedCount INT = 0

-- Cursor for orphaned incoming emails
DECLARE orphan_cursor CURSOR FOR
SELECT Id, FromEmailId, Subject, ReceivedDateTimeUtc
FROM dbo.EmailDump 
WHERE InteractionId IS NULL 
AND Direction = 'Incoming'
ORDER BY ReceivedDateTimeUtc ASC;

OPEN orphan_cursor;
FETCH NEXT FROM orphan_cursor INTO @EmailId, @FromEmail, @Subject, @ReceivedAt;

WHILE @@FETCH_STATUS = 0
BEGIN
    SET @NewInteractionId = NEWID();
    SET @NewTicketId = 'TKT-' + FORMAT(COALESCE(@ReceivedAt, GETUTCDATE()), 'yyyyMMdd') + '-' + UPPER(LEFT(REPLACE(NEWID(), '-', ''), 5));
    
    BEGIN TRY
        BEGIN TRANSACTION;
        
        -- Create the interaction
        INSERT INTO dbo.Interactions (Id, TicketId, Name, EmailId, Status, Subject, CreatedAt, CreatedBy)
        VALUES (@NewInteractionId, @NewTicketId, COALESCE(@FromEmail, 'Unknown'), COALESCE(@FromEmail, ''), 'Open', @Subject, COALESCE(@ReceivedAt, GETUTCDATE()), 'FixScript');
        
        -- Link the email to the interaction
        UPDATE dbo.EmailDump 
        SET InteractionId = @NewInteractionId 
        WHERE Id = @EmailId;
        
        COMMIT TRANSACTION;
        SET @CreatedCount = @CreatedCount + 1;
        
        IF @CreatedCount % 100 = 0
            PRINT 'Processed ' + CAST(@CreatedCount AS VARCHAR) + ' orphaned emails...';
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        PRINT 'Error processing email ' + @EmailId + ': ' + ERROR_MESSAGE();
    END CATCH
    
    FETCH NEXT FROM orphan_cursor INTO @EmailId, @FromEmail, @Subject, @ReceivedAt;
END

CLOSE orphan_cursor;
DEALLOCATE orphan_cursor;

PRINT 'Created ' + CAST(@CreatedCount AS VARCHAR) + ' new interactions for orphaned emails.';

-- Step 4: Delete interactions with no emails (optional, uncomment if needed)
-- PRINT ''
-- PRINT 'Step 4: Removing empty interactions...'
-- DELETE FROM dbo.Interactions 
-- WHERE Id NOT IN (SELECT DISTINCT ISNULL(InteractionId, '') FROM dbo.EmailDump WHERE InteractionId IS NOT NULL);
-- PRINT 'Deleted ' + CAST(@@ROWCOUNT AS VARCHAR) + ' empty interactions.';

-- Step 5: Verify the fix
PRINT ''
PRINT 'Step 5: Verifying fix...'
SELECT 
    'After Fix - Orphaned Emails' AS Status,
    COUNT(*) AS Count
FROM dbo.EmailDump 
WHERE InteractionId IS NULL 
AND Direction = 'Incoming';

SELECT 
    'After Fix - Total EmailDump Records' AS Status,
    COUNT(*) AS Count
FROM dbo.EmailDump;

SELECT 
    'After Fix - Total Interactions' AS Status,
    COUNT(*) AS Count
FROM dbo.Interactions;

SELECT 
    'After Fix - Properly Linked' AS Status,
    COUNT(*) AS Count
FROM dbo.EmailDump e
INNER JOIN dbo.Interactions i ON e.InteractionId = i.Id;

PRINT ''
PRINT '=================================================='
PRINT 'Fix Orphaned Emails Script Complete'
PRINT 'Completed: ' + CONVERT(VARCHAR, GETDATE(), 120)
PRINT '=================================================='
GO
