-- =============================================
-- SQL Script: Update EmailConfigId for Outgoing Emails
-- Description: Updates EmailConfigId for outgoing emails where it's NULL
--              by looking up the EmailConfigId from the associated Interaction
-- Usage: Run this in SSMS to backfill EmailConfigId for pending outgoing emails
-- =============================================

USE MailDb
GO

PRINT 'Starting EmailConfigId update for outgoing emails...'
GO

-- Update EmailConfigId for outgoing emails based on their Interaction's EmailConfigId
UPDATE e
SET e.EmailConfigId = i.EmailConfigId
FROM dbo.EmailDump e
INNER JOIN dbo.Interactions i ON e.InteractionId = i.Id
WHERE e.Direction = 'Outgoing'
    AND e.EmailConfigId IS NULL
    AND i.EmailConfigId IS NOT NULL;

PRINT 'Updated ' + CAST(@@ROWCOUNT AS VARCHAR(10)) + ' outgoing email records with EmailConfigId from Interaction'
GO

-- Alternative: Update from the first incoming email in the same interaction
-- This is a fallback if the Interaction doesn't have EmailConfigId set
UPDATE e_out
SET e_out.EmailConfigId = e_in.EmailConfigId
FROM dbo.EmailDump e_out
INNER JOIN dbo.Interactions i ON e_out.InteractionId = i.Id
CROSS APPLY (
    -- Get the EmailConfigId from the first incoming email in this interaction
    SELECT TOP 1 EmailConfigId
    FROM dbo.EmailDump
    WHERE InteractionId = i.Id
        AND Direction = 'Incoming'
        AND EmailConfigId IS NOT NULL
    ORDER BY ReceivedDateTime ASC
) e_in
WHERE e_out.Direction = 'Outgoing'
    AND e_out.EmailConfigId IS NULL;

PRINT 'Updated ' + CAST(@@ROWCOUNT AS VARCHAR(10)) + ' outgoing email records with EmailConfigId from first incoming email'
GO

-- Show summary of results
SELECT 
    'Outgoing emails with EmailConfigId' AS Category,
    COUNT(*) AS Count
FROM dbo.EmailDump
WHERE Direction = 'Outgoing' AND EmailConfigId IS NOT NULL

UNION ALL

SELECT 
    'Outgoing emails without EmailConfigId' AS Category,
    COUNT(*) AS Count
FROM dbo.EmailDump
WHERE Direction = 'Outgoing' AND EmailConfigId IS NULL

UNION ALL

SELECT 
    'Pending outgoing emails (IsPendingSend=1) with EmailConfigId' AS Category,
    COUNT(*) AS Count
FROM dbo.EmailDump
WHERE Direction = 'Outgoing' 
    AND IsPendingSend = 1 
    AND EmailConfigId IS NOT NULL

UNION ALL

SELECT 
    'Pending outgoing emails (IsPendingSend=1) without EmailConfigId' AS Category,
    COUNT(*) AS Count
FROM dbo.EmailDump
WHERE Direction = 'Outgoing' 
    AND IsPendingSend = 1 
    AND EmailConfigId IS NULL;

GO

-- Show distribution by EmailConfigId for outgoing emails
SELECT 
    ec.Id AS EmailConfigId,
    ec.EmailId,
    ec.MailboxUserPrincipalName,
    COUNT(CASE WHEN e.IsPendingSend = 1 THEN 1 END) AS PendingSendCount,
    COUNT(*) AS TotalOutgoingCount
FROM dbo.EmailConfiguration ec
LEFT JOIN dbo.EmailDump e ON e.EmailConfigId = ec.Id AND e.Direction = 'Outgoing'
WHERE ec.IsActive = 1
GROUP BY ec.Id, ec.EmailId, ec.MailboxUserPrincipalName
ORDER BY PendingSendCount DESC, TotalOutgoingCount DESC;

GO

PRINT 'EmailConfigId update for outgoing emails completed.'
GO
