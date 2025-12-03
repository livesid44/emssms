-- =============================================
-- SQL Script: Update EmailConfigId for Existing Data
-- Description: Backfills EmailConfigId for all EmailDump and Interactions where it is NULL
-- Run each section separately if running in parts
-- =============================================

USE MailDb
GO

PRINT 'Starting EmailConfigId backfill...'
GO

-- Step 1: Add EmailConfigId column to EmailDump if it doesn't exist
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[EmailDump]') AND name = 'EmailConfigId')
BEGIN
    ALTER TABLE dbo.EmailDump ADD EmailConfigId INT NULL;
    PRINT 'Added EmailConfigId column to EmailDump table';
END
GO

-- Step 2: Update EmailConfigId in EmailDump based on which mailbox the email was sent TO
-- This handles cases like: email to xyz@abc.com, xyz.crm@abc.com, or xyz@abc.com;123@abc.com
UPDATE e 
SET e.EmailConfigId = ec.Id
FROM dbo.EmailDump e
INNER JOIN dbo.EmailConfiguration ec ON 
    -- Check if any part of ToEmailId contains the mailbox address
    -- This handles multiple recipients separated by semicolons
    LOWER(e.ToEmailId) LIKE '%' + LOWER(ec.MailboxUserPrincipalName) + '%'
    OR
    -- Also check if MailboxUserPrincipalName domain matches any email in ToEmailId
    (CHARINDEX('@', ec.MailboxUserPrincipalName) > 0 AND
     LOWER(e.ToEmailId) LIKE '%@' + LOWER(SUBSTRING(ec.MailboxUserPrincipalName, CHARINDEX('@', ec.MailboxUserPrincipalName) + 1, LEN(ec.MailboxUserPrincipalName))) + '%')
WHERE e.EmailConfigId IS NULL
    AND e.Direction = 'Incoming';

PRINT 'Updated ' + CAST(@@ROWCOUNT AS VARCHAR(10)) + ' EmailDump records with EmailConfigId';
GO

-- Step 3: Update EmailConfigId in Interactions from their linked EmailDump
UPDATE i 
SET i.EmailConfigId = e.EmailConfigId
FROM dbo.Interactions i
INNER JOIN dbo.EmailDump e ON e.InteractionId = i.Id
WHERE i.EmailConfigId IS NULL
    AND e.EmailConfigId IS NOT NULL;

PRINT 'Updated ' + CAST(@@ROWCOUNT AS VARCHAR(10)) + ' Interactions with EmailConfigId from EmailDump';

-- Step 4: Show current status
SELECT 
    'EmailDump with EmailConfigId' AS Category,
    COUNT(*) AS Count
FROM dbo.EmailDump
WHERE EmailConfigId IS NOT NULL

UNION ALL

SELECT 
    'EmailDump without EmailConfigId' AS Category,
    COUNT(*) AS Count
FROM dbo.EmailDump
WHERE EmailConfigId IS NULL AND Direction = 'Incoming'

UNION ALL

SELECT 
    'Interactions with EmailConfigId' AS Category,
    COUNT(*) AS Count
FROM dbo.Interactions
WHERE EmailConfigId IS NOT NULL

UNION ALL

SELECT 
    'Interactions without EmailConfigId' AS Category,
    COUNT(*) AS Count
FROM dbo.Interactions
WHERE EmailConfigId IS NULL;

-- Show distribution by EmailConfigId
SELECT 
    ec.EmailId,
    ec.MailboxUserPrincipalName,
    COUNT(DISTINCT e.Id) AS EmailCount,
    COUNT(DISTINCT i.Id) AS InteractionCount
FROM dbo.EmailConfiguration ec
LEFT JOIN dbo.EmailDump e ON e.EmailConfigId = ec.Id
LEFT JOIN dbo.Interactions i ON i.EmailConfigId = ec.Id
GROUP BY ec.Id, ec.EmailId, ec.MailboxUserPrincipalName
ORDER BY InteractionCount DESC;

PRINT 'EmailConfigId backfill completed.'
GO
