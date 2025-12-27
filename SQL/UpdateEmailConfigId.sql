-- =============================================
-- SQL Script: Update EmailConfigId for Existing Data
-- Description: Backfills EmailConfigId for all EmailDump and Interactions where it is NULL
-- IMPORTANT: Run this script in SSMS - it uses dynamic SQL to avoid parse errors
-- =============================================

USE MailDb
GO

PRINT 'Starting EmailConfigId backfill...'

-- Step 1: Add EmailConfigId column to EmailDump if it doesn't exist
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[EmailDump]') AND name = 'EmailConfigId')
BEGIN
    ALTER TABLE dbo.EmailDump ADD EmailConfigId INT NULL;
    PRINT 'Added EmailConfigId column to EmailDump table';
END
ELSE
BEGIN
    PRINT 'EmailConfigId column already exists in EmailDump table';
END

-- Step 2: Update EmailConfigId in EmailDump using dynamic SQL
-- Dynamic SQL avoids the "Invalid column name" parse error
EXEC sp_executesql N'
UPDATE e 
SET e.EmailConfigId = ec.Id
FROM dbo.EmailDump e
INNER JOIN dbo.EmailConfiguration ec ON 
    LOWER(e.ToEmailId) LIKE ''%'' + LOWER(ec.MailboxUserPrincipalName) + ''%''
    OR
    (CHARINDEX(''@'', ec.MailboxUserPrincipalName) > 0 AND
     LOWER(e.ToEmailId) LIKE ''%@'' + LOWER(SUBSTRING(ec.MailboxUserPrincipalName, CHARINDEX(''@'', ec.MailboxUserPrincipalName) + 1, LEN(ec.MailboxUserPrincipalName))) + ''%'')
WHERE e.EmailConfigId IS NULL
    AND e.Direction = ''Incoming'';

PRINT ''Updated EmailDump records with EmailConfigId: '' + CAST(@@ROWCOUNT AS VARCHAR(10));
';

-- Step 3: Update EmailConfigId in Interactions from their linked EmailDump
EXEC sp_executesql N'
UPDATE i 
SET i.EmailConfigId = e.EmailConfigId
FROM dbo.Interactions i
INNER JOIN dbo.EmailDump e ON e.InteractionId = i.Id
WHERE i.EmailConfigId IS NULL
    AND e.EmailConfigId IS NOT NULL;

PRINT ''Updated Interactions with EmailConfigId: '' + CAST(@@ROWCOUNT AS VARCHAR(10));
';

-- Step 4: Show current status using dynamic SQL
EXEC sp_executesql N'
SELECT 
    ''EmailDump with EmailConfigId'' AS Category,
    COUNT(*) AS Count
FROM dbo.EmailDump
WHERE EmailConfigId IS NOT NULL

UNION ALL

SELECT 
    ''EmailDump without EmailConfigId'' AS Category,
    COUNT(*) AS Count
FROM dbo.EmailDump
WHERE EmailConfigId IS NULL AND Direction = ''Incoming''

UNION ALL

SELECT 
    ''Interactions with EmailConfigId'' AS Category,
    COUNT(*) AS Count
FROM dbo.Interactions
WHERE EmailConfigId IS NOT NULL

UNION ALL

SELECT 
    ''Interactions without EmailConfigId'' AS Category,
    COUNT(*) AS Count
FROM dbo.Interactions
WHERE EmailConfigId IS NULL;
';

-- Show distribution by EmailConfigId
EXEC sp_executesql N'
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
';

PRINT 'EmailConfigId backfill completed.'
GO
