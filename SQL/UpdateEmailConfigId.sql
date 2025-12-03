-- =============================================
-- SQL Script: Update EmailConfigId for Existing Interactions
-- Description: Backfills EmailConfigId for all interactions where it is NULL
-- =============================================

USE MailDb
GO

PRINT 'Starting EmailConfigId backfill...'

-- Query 1: Update EmailConfigId for interactions where it is NULL
-- This matches the ToEmailId from EmailDump with MailboxUserPrincipalName in EmailConfiguration
UPDATE i 
SET i.EmailConfigId = ec.Id
FROM dbo.Interactions i
INNER JOIN dbo.EmailDump e ON e.InteractionId = i.Id
INNER JOIN dbo.EmailConfiguration ec ON LOWER(e.ToEmailId) LIKE '%' + LOWER(ec.MailboxUserPrincipalName) + '%'
WHERE i.EmailConfigId IS NULL;

PRINT 'Updated ' + CAST(@@ROWCOUNT AS VARCHAR(10)) + ' interactions with EmailConfigId';

-- Show current status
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
    COUNT(i.Id) AS InteractionCount
FROM dbo.EmailConfiguration ec
LEFT JOIN dbo.Interactions i ON i.EmailConfigId = ec.Id
GROUP BY ec.Id, ec.EmailId, ec.MailboxUserPrincipalName
ORDER BY InteractionCount DESC;

PRINT 'EmailConfigId backfill completed.'
GO
