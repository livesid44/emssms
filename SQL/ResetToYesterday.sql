-- ============================================
-- SQL Script to Reset Checkpoints to Yesterday
-- Use this to pick up missing emails from yesterday
-- This does NOT delete any existing data
-- ============================================

-- STEP 1: Reset metadata checkpoints to yesterday midnight UTC
-- This will make the console app fetch all emails from yesterday to now

DECLARE @YesterdayMidnightUTC DATETIME2;
SET @YesterdayMidnightUTC = DATEADD(DAY, DATEDIFF(DAY, 0, GETUTCDATE()) - 1, 0);

PRINT 'Resetting checkpoints to: ' + CONVERT(VARCHAR, @YesterdayMidnightUTC, 120) + ' UTC';
PRINT '';

-- Delete all last_run checkpoints
DELETE FROM Metadata WHERE [Key] LIKE 'last_run_config_%';
PRINT 'Deleted all existing config checkpoints';

-- Insert fresh checkpoints for each active config
INSERT INTO Metadata ([Key], [Value])
SELECT 
    'last_run_config_' + CAST(Id AS VARCHAR(10)), 
    CONVERT(VARCHAR, @YesterdayMidnightUTC, 127) + 'Z'
FROM EmailConfiguration
WHERE IsActive = 1;

PRINT 'Created fresh checkpoints for ' + CAST(@@ROWCOUNT AS VARCHAR) + ' active configuration(s)';
PRINT '';

-- STEP 2: Show current checkpoints
SELECT 'Current Metadata Checkpoints:' AS Section;
SELECT 
    ec.Id AS ConfigId,
    ec.MailboxUserPrincipalName AS EmailAddress,
    m.[Key],
    m.[Value] AS CheckpointTime
FROM Metadata m
INNER JOIN EmailConfiguration ec ON m.[Key] = 'last_run_config_' + CAST(ec.Id AS VARCHAR(10))
WHERE m.[Key] LIKE 'last_run_config_%'
ORDER BY ec.Id;

PRINT '';
PRINT '============================================';
PRINT 'CHECKPOINT RESET COMPLETE';
PRINT 'Checkpoints reset to yesterday midnight UTC: ' + CONVERT(VARCHAR, @YesterdayMidnightUTC, 120);
PRINT '';
PRINT 'NEXT STEPS:';
PRINT '1. Run the Console App (mail-graph-sqlite.exe)';
PRINT '2. It will fetch all emails from yesterday to now for ALL active configs';
PRINT '3. Duplicates are automatically skipped based on InternetMessageId';
PRINT '4. All emails (including from donotreply@) will be captured';
PRINT '============================================';
