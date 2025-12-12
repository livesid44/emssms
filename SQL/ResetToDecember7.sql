-- ============================================
-- SQL Script to Reset Checkpoints to December 7, 2025
-- Use this to pick up missing emails from December 7, 2025
-- This does NOT delete any existing data
-- ============================================

-- STEP 1: Reset metadata checkpoints to December 7, 2025 midnight IST
-- IST is UTC+5:30, so midnight IST = 18:30 UTC previous day (Dec 6, 2025)

-- Delete all last_run checkpoints
DELETE FROM Metadata WHERE [Key] LIKE 'last_run_config_%';
PRINT 'Deleted all config checkpoints';

-- Insert fresh checkpoints for each config
-- This sets the checkpoint to Dec 7, 2025 00:00:00 IST = Dec 6, 2025 18:30:00 UTC
INSERT INTO Metadata ([Key], [Value])
SELECT 'last_run_config_' + CAST(Id AS VARCHAR(10)), '2025-12-06T18:30:00Z'
FROM EmailConfiguration
WHERE IsActive = 1;

PRINT 'Created fresh checkpoints for all active configurations starting from Dec 7, 2025 midnight IST';

-- STEP 2: Show current checkpoints
SELECT 'Current Metadata Checkpoints:' AS Section;
SELECT [Key], [Value] FROM Metadata WHERE [Key] LIKE 'last_run_config_%';

PRINT '';
PRINT '============================================';
PRINT 'CHECKPOINT RESET COMPLETE';
PRINT 'Checkpoints reset to Dec 7, 2025 midnight IST';
PRINT '';
PRINT 'NEXT STEPS:';
PRINT '1. Restart the Email Polling Service or Windows Service';
PRINT '2. It will fetch all emails from Dec 7, 2025 to now';
PRINT '3. New emails will be inserted (duplicates are skipped by MessageId)';
PRINT '4. The system will reconcile any missing emails from the past 2 days';
PRINT '============================================';
