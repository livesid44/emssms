-- Force Fetch Today's Emails
-- This script resets checkpoints to today midnight UTC for ALL active email configurations
-- Use this to ensure all emails from today are fetched

-- Shows current date/time in UTC and IST
DECLARE @NowUtc DATETIME2 = GETUTCDATE();
DECLARE @TodayMidnightUtc DATETIME2 = CONVERT(DATE, @NowUtc);
DECLARE @TodayMidnightIst DATETIME2 = DATEADD(MINUTE, 330, @TodayMidnightUtc); -- UTC +5:30

PRINT '=== Current Time ===';
PRINT 'UTC Now: ' + CONVERT(VARCHAR(50), @NowUtc, 120);
PRINT 'Today Midnight UTC: ' + CONVERT(VARCHAR(50), @TodayMidnightUtc, 120);
PRINT 'Today Midnight IST: ' + CONVERT(VARCHAR(50), @TodayMidnightIst, 120);
PRINT '';

-- Show active email configurations
PRINT '=== Active Email Configurations ===';
SELECT Id, EmailId, MailboxUserPrincipalName 
FROM dbo.EmailConfiguration 
WHERE IsActive = 1;
PRINT '';

-- Update checkpoints for all active configs to today midnight UTC
UPDATE dbo.Metadata
SET MetadataValue = CONVERT(VARCHAR(50), @TodayMidnightUtc, 127) -- ISO 8601 format
WHERE MetadataKey LIKE 'last_run_config_%'
  AND MetadataKey IN (
      SELECT 'last_run_config_' + CAST(Id AS VARCHAR(10))
      FROM dbo.EmailConfiguration
      WHERE IsActive = 1
  );

-- Insert checkpoints for configs that don't have one
INSERT INTO dbo.Metadata (MetadataKey, MetadataValue)
SELECT 
    'last_run_config_' + CAST(Id AS VARCHAR(10)),
    CONVERT(VARCHAR(50), @TodayMidnightUtc, 127)
FROM dbo.EmailConfiguration
WHERE IsActive = 1
  AND NOT EXISTS (
      SELECT 1 FROM dbo.Metadata
      WHERE MetadataKey = 'last_run_config_' + CAST(EmailConfiguration.Id AS VARCHAR(10))
  );

PRINT '=== Checkpoints Updated ===';
SELECT 
    MetadataKey,
    MetadataValue as Checkpoint_UTC,
    DATEADD(MINUTE, 330, CONVERT(DATETIME2, MetadataValue)) as Checkpoint_IST
FROM dbo.Metadata
WHERE MetadataKey LIKE 'last_run_config_%'
ORDER BY MetadataKey;

PRINT '';
PRINT '=== Action Required ===';
PRINT 'Checkpoints have been reset to today midnight UTC.';
PRINT 'Now run the Console App (mail-graph-sqlite.exe) to fetch emails.';
PRINT 'All emails from today will be fetched for all active configurations.';
PRINT 'Duplicates will be automatically skipped based on InternetMessageId.';
