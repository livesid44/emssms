-- ============================================
-- Script: ClearAllData.sql
-- Purpose: Clear all email data to start fresh
-- WARNING: This will DELETE all data from the following tables:
--          - Attachment
--          - Interactions
--          - EmailDump
--          - Metadata (scheduler checkpoints only)
-- ============================================

-- Use this script when you want to:
-- 1. Start fresh with email polling
-- 2. Clear test data
-- 3. Reset the system after configuration changes

PRINT 'Starting data cleanup...'
PRINT '========================'

-- Disable foreign key checks temporarily if needed
-- (uncomment if you have foreign key constraints causing issues)
-- EXEC sp_MSforeachtable 'ALTER TABLE ? NOCHECK CONSTRAINT ALL'

BEGIN TRY
    BEGIN TRANSACTION

    -- 1. Clear Attachments table
    PRINT 'Clearing Attachment table...'
    DELETE FROM Attachment
    PRINT CONCAT('  Deleted ', @@ROWCOUNT, ' rows from Attachment')

    -- 2. Clear Interactions table
    PRINT 'Clearing Interactions table...'
    DELETE FROM Interactions
    PRINT CONCAT('  Deleted ', @@ROWCOUNT, ' rows from Interactions')

    -- 3. Clear EmailDump table
    PRINT 'Clearing EmailDump table...'
    DELETE FROM EmailDump
    PRINT CONCAT('  Deleted ', @@ROWCOUNT, ' rows from EmailDump')

    -- 4. Clear Metadata table (only scheduler-related entries, keep other settings)
    PRINT 'Clearing scheduler checkpoints from Metadata...'
    DELETE FROM Metadata 
    WHERE [Key] LIKE 'last_run%' 
       OR [Key] LIKE 'scheduler_%'
       OR [Key] = 'last_run_utc'
    PRINT CONCAT('  Deleted ', @@ROWCOUNT, ' scheduler checkpoint rows from Metadata')

    COMMIT TRANSACTION
    
    PRINT ''
    PRINT '========================'
    PRINT 'Data cleanup completed successfully!'
    PRINT 'You can now restart email polling from a clean state.'

END TRY
BEGIN CATCH
    ROLLBACK TRANSACTION
    
    PRINT ''
    PRINT '========================'
    PRINT 'ERROR: Data cleanup failed!'
    PRINT CONCAT('Error Number: ', ERROR_NUMBER())
    PRINT CONCAT('Error Message: ', ERROR_MESSAGE())
    PRINT 'All changes have been rolled back.'
END CATCH

-- Re-enable foreign key checks if disabled
-- EXEC sp_MSforeachtable 'ALTER TABLE ? CHECK CONSTRAINT ALL'

GO

-- ============================================
-- Optional: Reset identity columns if needed
-- Uncomment the following if you want IDs to start from 1 again
-- ============================================

/*
-- Reset Interactions identity
IF EXISTS (SELECT * FROM sys.identity_columns WHERE OBJECT_NAME(object_id) = 'Interactions')
BEGIN
    DBCC CHECKIDENT ('Interactions', RESEED, 0)
    PRINT 'Reset Interactions identity to 0'
END

-- Reset EmailDump identity (if it has one)
IF EXISTS (SELECT * FROM sys.identity_columns WHERE OBJECT_NAME(object_id) = 'EmailDump')
BEGIN
    DBCC CHECKIDENT ('EmailDump', RESEED, 0)
    PRINT 'Reset EmailDump identity to 0'
END

-- Reset Attachment identity (if it has one)
IF EXISTS (SELECT * FROM sys.identity_columns WHERE OBJECT_NAME(object_id) = 'Attachment')
BEGIN
    DBCC CHECKIDENT ('Attachment', RESEED, 0)
    PRINT 'Reset Attachment identity to 0'
END
*/

-- ============================================
-- Verify cleanup (optional - shows row counts)
-- ============================================
PRINT ''
PRINT 'Verification - Current row counts:'
PRINT '==================================='

SELECT 'Attachment' AS TableName, COUNT(*) AS RowCount FROM Attachment
UNION ALL
SELECT 'Interactions', COUNT(*) FROM Interactions
UNION ALL
SELECT 'EmailDump', COUNT(*) FROM EmailDump
UNION ALL
SELECT 'Metadata (scheduler)', COUNT(*) FROM Metadata WHERE [Key] LIKE 'last_run%' OR [Key] LIKE 'scheduler_%'

GO
