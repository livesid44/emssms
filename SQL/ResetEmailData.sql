-- ============================================
-- SQL Script to Reset Email Data and Start Fresh
-- Use this to clean all existing data and reset
-- metadata to start from Nov 28, 2025 midnight IST
-- ============================================

-- STEP 1: Clean all email-related data (CASCADE)
-- WARNING: This will delete ALL email and ticket data!

-- Delete all attachments first (FK constraint)
DELETE FROM Attachments;
PRINT 'Deleted all attachments';

-- Delete all action logs for interactions
DELETE FROM InteractionActionLog;
PRINT 'Deleted all interaction action logs';

-- Delete all email dumps
DELETE FROM EmailDump;
PRINT 'Deleted all email dumps';

-- Delete all interactions (tickets)
DELETE FROM Interactions;
PRINT 'Deleted all interactions';

-- Delete all polling logs
DELETE FROM PollingLogs;
PRINT 'Deleted all polling logs';

-- STEP 2: Reset metadata to start from Nov 28, 2025 midnight IST
-- IST is UTC+5:30, so midnight IST = 18:30 UTC previous day (Nov 27, 2025)

-- Delete all last_run checkpoints
DELETE FROM Metadata WHERE [Key] LIKE 'last_run_config_%';
PRINT 'Deleted all config checkpoints';

-- Insert fresh checkpoints for each config
-- This sets the checkpoint to Nov 28, 2025 00:00:00 IST = Nov 27, 2025 18:30:00 UTC
INSERT INTO Metadata ([Key], [Value])
SELECT 'last_run_config_' + CAST(Id AS VARCHAR(10)), '2025-11-27T18:30:00Z'
FROM EmailConfiguration
WHERE IsActive = 1;

PRINT 'Created fresh checkpoints for all active configurations starting from Nov 28, 2025 midnight IST';

-- STEP 3: Verify the reset
SELECT 'VERIFICATION' AS Section;

SELECT 'EmailDump Count: ' + CAST(COUNT(*) AS VARCHAR) AS Result FROM EmailDump
UNION ALL
SELECT 'Interactions Count: ' + CAST(COUNT(*) AS VARCHAR) FROM Interactions
UNION ALL
SELECT 'Attachments Count: ' + CAST(COUNT(*) AS VARCHAR) FROM Attachments
UNION ALL
SELECT 'PollingLogs Count: ' + CAST(COUNT(*) AS VARCHAR) FROM PollingLogs;

SELECT 'Metadata Checkpoints:' AS Section;
SELECT [Key], [Value] FROM Metadata WHERE [Key] LIKE 'last_run_config_%';

PRINT '';
PRINT '============================================';
PRINT 'RESET COMPLETE';
PRINT 'All data has been cleaned and metadata reset to Nov 28, 2025 midnight IST';
PRINT 'Run the EXE or enable the API scheduler to start fetching emails';
PRINT '============================================';
