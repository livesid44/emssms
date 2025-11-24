-- =============================================
-- Manual Interaction Creation Script
-- Description: One-time script to create interactions from existing emails
-- Use this if you don't want to set up SQL Agent Job
-- =============================================

USE MailDb
GO

-- Step 1: First, create the stored procedure if it doesn't exist
-- Run the CreateInteractionsFromEmails.sql script first, or uncomment and run the procedure creation code

-- Step 2: Execute the stored procedure to process emails
PRINT '========================================';
PRINT 'Starting manual interaction creation...';
PRINT '========================================';
PRINT '';

-- Check how many emails need processing
DECLARE @UnassignedCount INT;
SELECT @UnassignedCount = COUNT(*)
FROM dbo.EmailDump
WHERE InteractionId IS NULL AND Direction = 'Incoming';

PRINT 'Found ' + CAST(@UnassignedCount AS VARCHAR(10)) + ' emails without interactions';
PRINT '';

-- Execute the stored procedure
EXEC dbo.CreateInteractionsFromEmails @BatchSize = 100;

PRINT '';
PRINT '========================================';
PRINT 'Manual interaction creation completed';
PRINT '========================================';
GO

-- Step 3: Verify the results
PRINT '';
PRINT 'Verification:';
PRINT '-------------';

-- Check created interactions
SELECT 
    COUNT(*) AS TotalInteractions,
    COUNT(CASE WHEN Status = 'Open' THEN 1 END) AS OpenInteractions,
    COUNT(CASE WHEN Status = 'Assigned' THEN 1 END) AS AssignedInteractions,
    COUNT(CASE WHEN Status = 'Resolved' THEN 1 END) AS ResolvedInteractions
FROM dbo.Interactions;

PRINT '';

-- Show recent interactions
PRINT 'Recent Interactions Created:';
SELECT TOP 10
    TicketId,
    Name,
    EmailId,
    Subject,
    Status,
    CreatedAt,
    CreatedBy
FROM dbo.Interactions
ORDER BY CreatedAt DESC;

PRINT '';

-- Check for emails still without interactions
SELECT @UnassignedCount = COUNT(*)
FROM dbo.EmailDump
WHERE InteractionId IS NULL AND Direction = 'Incoming';

PRINT 'Remaining emails without interactions: ' + CAST(@UnassignedCount AS VARCHAR(10));

IF @UnassignedCount > 0
BEGIN
    PRINT 'Note: If there are still unassigned emails, run the stored procedure again:';
    PRINT '  EXEC dbo.CreateInteractionsFromEmails @BatchSize = 100;';
END
ELSE
BEGIN
    PRINT 'All incoming emails now have associated interactions!';
END
GO
