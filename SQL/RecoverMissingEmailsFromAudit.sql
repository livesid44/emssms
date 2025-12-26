-- Recover emails that were rejected as duplicates due to UNIQUE constraint on MessageId
-- This script finds emails in EmailAudit marked as duplicates since Dec 22, 2024
-- and re-inserts them into EmailDump if they don't actually exist

PRINT 'Starting recovery of emails rejected as duplicates...';

-- Step 1: Find emails in EmailAudit marked as duplicate since Dec 22, 2024
-- that don't actually exist in EmailDump (different sender or different exact MessageId)
DECLARE @recoveredCount INT = 0;

-- Create temp table to hold emails to recover
CREATE TABLE #EmailsToRecover (
    InternetMessageId NVARCHAR(500),
    FromEmailId NVARCHAR(200),
    ToEmailId NVARCHAR(200),
    Subject NVARCHAR(500),
    BodyText NVARCHAR(MAX),
    BodyHtml NVARCHAR(MAX),
    ReceivedDateTimeUtc DATETIME2,
    MessageId NVARCHAR(500),
    EmailConfigId INT
);

-- Insert emails from EmailAudit that were marked as duplicate but don't exist in EmailDump
INSERT INTO #EmailsToRecover (
    InternetMessageId, FromEmailId, ToEmailId, Subject, BodyText, BodyHtml,
    ReceivedDateTimeUtc, MessageId, EmailConfigId
)
SELECT DISTINCT
    ea.InternetMessageId,
    ea.FromEmailId,
    ea.ToEmailId,
    ea.Subject,
    ea.BodyText,
    ea.BodyHtml,
    ea.ReceivedDateTimeUtc,
    ea.MessageId,
    ea.EmailConfigId
FROM dbo.EmailAudit ea
WHERE ea.Status = 'Duplicate'
  AND ea.ReceivedDateTimeUtc >= '2024-12-22 00:00:00'  -- From Dec 22, 2024 onwards
  AND NOT EXISTS (
      -- Check if email with same InternetMessageId and FromEmailId exists
      SELECT 1 FROM dbo.EmailDump ed
      WHERE ed.InternetMessageId = ea.InternetMessageId
        AND ed.FromEmailId = ea.FromEmailId
  );

SELECT @recoveredCount = @@ROWCOUNT;
PRINT 'Found ' + CAST(@recoveredCount AS NVARCHAR(10)) + ' emails to recover';

-- Step 2: Insert recovered emails into EmailDump
IF @recoveredCount > 0
BEGIN
    INSERT INTO dbo.EmailDump (
        Id, InternetMessageId, MessageId, FromEmailId, ToEmailId,
        Subject, BodyText, BodyHtml, ReceivedDateTimeUtc,
        HasAttachments, AttachmentCount, IsRead, EmailConfigId,
        CreatedAt, InteractionId
    )
    SELECT 
        NEWID(),  -- Generate new GUID for Id
        InternetMessageId,
        MessageId,
        FromEmailId,
        ToEmailId,
        Subject,
        BodyText,
        BodyHtml,
        ReceivedDateTimeUtc,
        0,  -- HasAttachments (we don't have this in EmailAudit)
        0,  -- AttachmentCount
        0,  -- IsRead
        EmailConfigId,
        GETUTCDATE(),  -- CreatedAt
        NULL  -- InteractionId (will be created by sp_CreateInteractionsFromEmails)
    FROM #EmailsToRecover;

    PRINT 'Successfully recovered ' + CAST(@recoveredCount AS NVARCHAR(10)) + ' emails into EmailDump';
    
    -- Show summary of recovered emails
    SELECT 
        EmailConfigId,
        FromEmailId,
        COUNT(*) AS EmailCount,
        MIN(ReceivedDateTimeUtc) AS EarliestEmail,
        MAX(ReceivedDateTimeUtc) AS LatestEmail
    FROM #EmailsToRecover
    GROUP BY EmailConfigId, FromEmailId
    ORDER BY EmailConfigId, FromEmailId;
END
ELSE
BEGIN
    PRINT 'No emails need to be recovered';
END

-- Cleanup
DROP TABLE #EmailsToRecover;

PRINT 'Recovery complete.';
