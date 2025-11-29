-- =================================================================
-- CLEANUP ORPHANED INTERACTIONS
-- =================================================================
-- This script DELETES interactions that have no linked emails
-- This is for the situation where Interactions were created but 
-- the email was a duplicate or wasn't actually inserted
-- =================================================================
-- WARNING: This script DELETES data. Make a backup first!
-- =================================================================

USE MailDb
GO

SET NOCOUNT ON;

PRINT '=================================================='
PRINT 'Cleanup Orphaned Interactions Script'
PRINT 'Started: ' + CONVERT(VARCHAR, GETDATE(), 120)
PRINT '=================================================='

-- Step 1: Show current counts
PRINT ''
PRINT 'Step 1: Current Data Summary'
SELECT 'EmailDump Records' AS TableName, COUNT(*) AS RecordCount FROM dbo.EmailDump
UNION ALL
SELECT 'Interaction Records' AS TableName, COUNT(*) AS RecordCount FROM dbo.Interactions
UNION ALL
SELECT 'Attachments Records' AS TableName, COUNT(*) AS RecordCount FROM dbo.Attachments;

-- Step 2: Find orphaned interactions (interactions with no linked emails)
PRINT ''
PRINT 'Step 2: Checking for orphaned interactions (no linked emails)...'
SELECT 
    'Orphaned Interactions' AS Status,
    COUNT(*) AS Count
FROM dbo.Interactions i
WHERE NOT EXISTS (SELECT 1 FROM dbo.EmailDump e WHERE e.InteractionId = i.Id);

-- Step 3: Show sample orphaned interactions before deleting
PRINT ''
PRINT 'Step 3: Sample orphaned interactions (first 10)...'
SELECT TOP 10 
    i.Id, 
    i.TicketId, 
    i.Name, 
    i.EmailId, 
    i.Status,
    i.CreatedAt,
    'No Email Linked' AS Reason
FROM dbo.Interactions i
WHERE NOT EXISTS (SELECT 1 FROM dbo.EmailDump e WHERE e.InteractionId = i.Id)
ORDER BY i.CreatedAt DESC;

-- Step 4: Delete action logs for orphaned interactions first
PRINT ''
PRINT 'Step 4: Deleting action logs for orphaned interactions...'
DELETE FROM dbo.ActionLogs 
WHERE InteractionId IN (
    SELECT i.Id FROM dbo.Interactions i
    WHERE NOT EXISTS (SELECT 1 FROM dbo.EmailDump e WHERE e.InteractionId = i.Id)
);
PRINT 'Deleted ' + CAST(@@ROWCOUNT AS VARCHAR) + ' action log records.';

-- Step 5: Delete orphaned interactions
PRINT ''
PRINT 'Step 5: Deleting orphaned interactions...'
DELETE FROM dbo.Interactions 
WHERE NOT EXISTS (SELECT 1 FROM dbo.EmailDump e WHERE e.InteractionId = Interactions.Id);
PRINT 'Deleted ' + CAST(@@ROWCOUNT AS VARCHAR) + ' orphaned interaction records.';

-- Step 6: Verify the cleanup
PRINT ''
PRINT 'Step 6: Verifying cleanup...'
SELECT 'EmailDump Records' AS TableName, COUNT(*) AS RecordCount FROM dbo.EmailDump
UNION ALL
SELECT 'Interaction Records' AS TableName, COUNT(*) AS RecordCount FROM dbo.Interactions
UNION ALL
SELECT 'Attachments Records' AS TableName, COUNT(*) AS RecordCount FROM dbo.Attachments;

-- Step 7: Check remaining orphaned interactions (should be 0)
SELECT 
    'Remaining Orphaned Interactions' AS Status,
    COUNT(*) AS Count
FROM dbo.Interactions i
WHERE NOT EXISTS (SELECT 1 FROM dbo.EmailDump e WHERE e.InteractionId = i.Id);

-- Step 8: Check emails without interactions (if any need fixing)
SELECT 
    'Emails Without Interactions' AS Status,
    COUNT(*) AS Count
FROM dbo.EmailDump e
WHERE e.InteractionId IS NULL;

PRINT ''
PRINT '=================================================='
PRINT 'Cleanup Complete!'
PRINT 'Expected: EmailDump count = Interaction count'
PRINT 'Completed: ' + CONVERT(VARCHAR, GETDATE(), 120)
PRINT '=================================================='
GO
