-- =============================================
-- SQL Script: Fix EmailConfigId Mismatch
-- Description: Comprehensive fix for EmailConfigId mismatches between EmailDump and Interactions
-- Run this script in SSMS to fix existing data
-- =============================================

USE MailDb
GO

PRINT '========================================='
PRINT 'Starting EmailConfigId Mismatch Fix'
PRINT 'Date: ' + CONVERT(VARCHAR, GETDATE(), 120)
PRINT '========================================='

-- Step 1: Add EmailConfigId column to EmailDump if it doesn't exist
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[EmailDump]') AND name = 'EmailConfigId')
BEGIN
    ALTER TABLE dbo.EmailDump ADD EmailConfigId INT NULL;
    PRINT '✓ Added EmailConfigId column to EmailDump table';
END
ELSE
BEGIN
    PRINT '✓ EmailConfigId column already exists in EmailDump table';
END

-- Step 2: Add EmailConfigId column to Interactions if it doesn't exist
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Interactions]') AND name = 'EmailConfigId')
BEGIN
    ALTER TABLE dbo.Interactions ADD EmailConfigId INT NULL;
    PRINT '✓ Added EmailConfigId column to Interactions table';
END
ELSE
BEGIN
    PRINT '✓ EmailConfigId column already exists in Interactions table';
END
GO

-- Step 3: Update EmailConfigId in EmailDump for incoming emails
-- Match based on ToEmailId (the mailbox that received the email)
PRINT ''
PRINT 'Step 3: Updating EmailConfigId in EmailDump (Incoming emails)...'

DECLARE @UpdatedEmailDump INT = 0;

-- Update using exact match first
UPDATE e 
SET e.EmailConfigId = ec.Id
FROM dbo.EmailDump e
INNER JOIN dbo.EmailConfiguration ec ON 
    LOWER(e.ToEmailId) = LOWER(ec.MailboxUserPrincipalName)
WHERE e.EmailConfigId IS NULL
    AND e.Direction = 'Incoming'
    AND ec.IsActive = 1;

SET @UpdatedEmailDump = @@ROWCOUNT;
PRINT '  Updated ' + CAST(@UpdatedEmailDump AS VARCHAR(10)) + ' records (exact match)';

-- Update using domain match for cases like "user@domain.com" in ToEmailId
UPDATE e 
SET e.EmailConfigId = ec.Id
FROM dbo.EmailDump e
INNER JOIN dbo.EmailConfiguration ec ON 
    (
        -- Match if ToEmailId contains the full email address
        LOWER(e.ToEmailId) LIKE '%' + LOWER(ec.MailboxUserPrincipalName) + '%'
        OR
        -- Match if ToEmailId contains the domain part
        (CHARINDEX('@', ec.MailboxUserPrincipalName) > 0 AND
         LOWER(e.ToEmailId) LIKE '%@' + LOWER(SUBSTRING(ec.MailboxUserPrincipalName, CHARINDEX('@', ec.MailboxUserPrincipalName) + 1, LEN(ec.MailboxUserPrincipalName))) + '%')
    )
WHERE e.EmailConfigId IS NULL
    AND e.Direction = 'Incoming'
    AND ec.IsActive = 1;

SET @UpdatedEmailDump = @UpdatedEmailDump + @@ROWCOUNT;
PRINT '  Total updated in EmailDump: ' + CAST(@UpdatedEmailDump AS VARCHAR(10)) + ' records';

-- Step 4: Update EmailConfigId in EmailDump for outgoing emails
-- For outgoing emails, use FromEmailId to match
PRINT ''
PRINT 'Step 4: Updating EmailConfigId in EmailDump (Outgoing emails)...'

UPDATE e 
SET e.EmailConfigId = ec.Id
FROM dbo.EmailDump e
INNER JOIN dbo.EmailConfiguration ec ON 
    (
        LOWER(e.FromEmailId) = LOWER(ec.MailboxUserPrincipalName)
        OR
        LOWER(e.FromEmailId) LIKE '%' + LOWER(ec.MailboxUserPrincipalName) + '%'
    )
WHERE e.EmailConfigId IS NULL
    AND e.Direction = 'Outgoing'
    AND ec.IsActive = 1;

PRINT '  Updated ' + CAST(@@ROWCOUNT AS VARCHAR(10)) + ' outgoing email records';

-- Step 5: Update EmailConfigId in Interactions from their linked EmailDump
PRINT ''
PRINT 'Step 5: Updating EmailConfigId in Interactions from EmailDump...'

UPDATE i 
SET i.EmailConfigId = e.EmailConfigId
FROM dbo.Interactions i
INNER JOIN dbo.EmailDump e ON e.InteractionId = i.Id
WHERE i.EmailConfigId IS NULL
    AND e.EmailConfigId IS NOT NULL
    AND e.Direction = 'Incoming'; -- Only use incoming emails for Interactions

PRINT '  Updated ' + CAST(@@ROWCOUNT AS VARCHAR(10)) + ' interaction records';

-- Step 6: For Interactions still missing EmailConfigId, try to get from any related email
PRINT ''
PRINT 'Step 6: Fixing remaining Interactions without EmailConfigId...'

UPDATE i 
SET i.EmailConfigId = (
    SELECT TOP 1 e2.EmailConfigId 
    FROM dbo.EmailDump e2 
    WHERE e2.InteractionId = i.Id 
        AND e2.EmailConfigId IS NOT NULL
        AND e2.Direction = 'Incoming'
    ORDER BY e2.ReceivedDateTimeUtc ASC
)
FROM dbo.Interactions i
WHERE i.EmailConfigId IS NULL
    AND EXISTS (
        SELECT 1 FROM dbo.EmailDump e3 
        WHERE e3.InteractionId = i.Id AND e3.EmailConfigId IS NOT NULL
    );

PRINT '  Updated ' + CAST(@@ROWCOUNT AS VARCHAR(10)) + ' interaction records (from related emails)';

-- Step 7: Show current status
PRINT ''
PRINT '========================================='
PRINT 'Current Status Report'
PRINT '========================================='

SELECT 
    'EmailDump with EmailConfigId (Incoming)' AS Category,
    COUNT(*) AS Count,
    CAST(COUNT(*) * 100.0 / NULLIF((SELECT COUNT(*) FROM dbo.EmailDump WHERE Direction = 'Incoming'), 0) AS DECIMAL(5,2)) AS Percentage
FROM dbo.EmailDump
WHERE EmailConfigId IS NOT NULL AND Direction = 'Incoming'

UNION ALL

SELECT 
    'EmailDump without EmailConfigId (Incoming)' AS Category,
    COUNT(*) AS Count,
    CAST(COUNT(*) * 100.0 / NULLIF((SELECT COUNT(*) FROM dbo.EmailDump WHERE Direction = 'Incoming'), 0) AS DECIMAL(5,2)) AS Percentage
FROM dbo.EmailDump
WHERE EmailConfigId IS NULL AND Direction = 'Incoming'

UNION ALL

SELECT 
    'EmailDump with EmailConfigId (Outgoing)' AS Category,
    COUNT(*) AS Count,
    CAST(COUNT(*) * 100.0 / NULLIF((SELECT COUNT(*) FROM dbo.EmailDump WHERE Direction = 'Outgoing'), 0) AS DECIMAL(5,2)) AS Percentage
FROM dbo.EmailDump
WHERE EmailConfigId IS NOT NULL AND Direction = 'Outgoing'

UNION ALL

SELECT 
    'Interactions with EmailConfigId' AS Category,
    COUNT(*) AS Count,
    CAST(COUNT(*) * 100.0 / NULLIF((SELECT COUNT(*) FROM dbo.Interactions), 0) AS DECIMAL(5,2)) AS Percentage
FROM dbo.Interactions
WHERE EmailConfigId IS NOT NULL

UNION ALL

SELECT 
    'Interactions without EmailConfigId' AS Category,
    COUNT(*) AS Count,
    CAST(COUNT(*) * 100.0 / NULLIF((SELECT COUNT(*) FROM dbo.Interactions), 0) AS DECIMAL(5,2)) AS Percentage
FROM dbo.Interactions
WHERE EmailConfigId IS NULL;

-- Step 8: Show distribution by EmailConfigId
PRINT ''
PRINT 'Distribution by Email Configuration:'

SELECT 
    ec.Id AS ConfigId,
    ec.EmailId,
    ec.MailboxUserPrincipalName,
    COUNT(DISTINCT e.Id) AS EmailCount,
    COUNT(DISTINCT i.Id) AS InteractionCount,
    ec.IsActive
FROM dbo.EmailConfiguration ec
LEFT JOIN dbo.EmailDump e ON e.EmailConfigId = ec.Id
LEFT JOIN dbo.Interactions i ON i.EmailConfigId = ec.Id
GROUP BY ec.Id, ec.EmailId, ec.MailboxUserPrincipalName, ec.IsActive
ORDER BY InteractionCount DESC, EmailCount DESC;

PRINT ''
PRINT '========================================='
PRINT 'EmailConfigId Mismatch Fix Completed'
PRINT '========================================='
GO
