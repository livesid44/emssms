-- =============================================
-- Stored Procedure: CreateInteractionsFromEmails
-- Description: Creates interactions (tickets) from emails in EmailDump that don't have an associated interaction
-- Usage: Can be called manually or scheduled via SQL Server Agent Job
-- =============================================

USE MailDb
GO

-- Drop if exists
IF OBJECT_ID('dbo.CreateInteractionsFromEmails', 'P') IS NOT NULL
    DROP PROCEDURE dbo.CreateInteractionsFromEmails
GO

CREATE PROCEDURE dbo.CreateInteractionsFromEmails
    @BatchSize INT = 100  -- Process up to 100 emails at a time
AS
BEGIN
    SET NOCOUNT ON;
    
    DECLARE @ProcessedCount INT = 0;
    DECLARE @ErrorCount INT = 0;
    
    BEGIN TRY
        -- Create a temporary table to hold emails to process
        CREATE TABLE #EmailsToProcess (
            Id NVARCHAR(450),
            MessageId NVARCHAR(450),
            FromEmailId NVARCHAR(500),
            ToEmailId NVARCHAR(MAX),
            Subject NVARCHAR(MAX),
            CreatedAt DATETIME,
            EmailConfigId INT NULL
        );
        
        -- Get unassigned incoming emails with EmailConfigId lookup
        INSERT INTO #EmailsToProcess (Id, MessageId, FromEmailId, ToEmailId, Subject, CreatedAt, EmailConfigId)
        SELECT TOP (@BatchSize) 
            e.Id, 
            e.MessageId, 
            e.FromEmailId, 
            e.ToEmailId,
            e.Subject, 
            e.CreatedAt,
            ec.Id AS EmailConfigId
        FROM dbo.EmailDump e
        LEFT JOIN dbo.EmailConfiguration ec ON LOWER(e.ToEmailId) LIKE '%' + LOWER(ec.MailboxUserPrincipalName) + '%'
        WHERE e.InteractionId IS NULL 
            AND e.Direction = 'Incoming'
            AND e.FromEmailId IS NOT NULL
        ORDER BY e.CreatedAt DESC;
        
        PRINT 'Found ' + CAST(@@ROWCOUNT AS VARCHAR(10)) + ' emails to process';
        
        -- Process each email
        DECLARE @EmailId NVARCHAR(450);
        DECLARE @MessageId NVARCHAR(450);
        DECLARE @FromEmail NVARCHAR(500);
        DECLARE @ToEmail NVARCHAR(MAX);
        DECLARE @Subject NVARCHAR(MAX);
        DECLARE @EmailCreatedAt DATETIME;
        DECLARE @EmailConfigId INT;
        
        DECLARE email_cursor CURSOR FOR
        SELECT Id, MessageId, FromEmailId, ToEmailId, Subject, CreatedAt, EmailConfigId
        FROM #EmailsToProcess;
        
        OPEN email_cursor;
        
        FETCH NEXT FROM email_cursor INTO @EmailId, @MessageId, @FromEmail, @ToEmail, @Subject, @EmailCreatedAt, @EmailConfigId;
        
        WHILE @@FETCH_STATUS = 0
        BEGIN
            BEGIN TRY
                -- Generate ticket ID: TKT-YYYYMMDD-XXXXX
                DECLARE @DatePart VARCHAR(8) = CONVERT(VARCHAR(8), GETUTCDATE(), 112); -- YYYYMMDD
                DECLARE @RandomPart VARCHAR(5) = RIGHT('0000' + CAST(ABS(CHECKSUM(NEWID())) % 90000 + 10000 AS VARCHAR(5)), 5);
                DECLARE @TicketId VARCHAR(20) = 'TKT-' + @DatePart + '-' + @RandomPart;
                
                -- Extract name from email (use part before @)
                DECLARE @Name NVARCHAR(500) = 'Unknown';
                DECLARE @AtPos INT = CHARINDEX('@', @FromEmail);
                IF @AtPos > 1
                BEGIN
                    SET @Name = SUBSTRING(@FromEmail, 1, @AtPos - 1);
                    -- Capitalize first letter
                    SET @Name = UPPER(LEFT(@Name, 1)) + SUBSTRING(@Name, 2, LEN(@Name) - 1);
                END
                
                -- Create interaction with EmailConfigId
                DECLARE @InteractionId NVARCHAR(450) = CONVERT(NVARCHAR(450), NEWID());
                
                INSERT INTO dbo.Interactions (
                    Id, 
                    TicketId, 
                    Name, 
                    EmailId, 
                    Status, 
                    Subject, 
                    AssignedToUserId,
                    EmailConfigId,
                    CreatedAt, 
                    CreatedBy, 
                    UpdatedAt, 
                    UpdatedBy,
                    ResolvedAt
                )
                VALUES (
                    @InteractionId,
                    @TicketId,
                    @Name,
                    @FromEmail,
                    'Open',
                    ISNULL(@Subject, 'No Subject'),
                    NULL,  -- Not assigned yet
                    @EmailConfigId,  -- Set EmailConfigId for filtering
                    GETUTCDATE(),
                    'SQL_Job',
                    NULL,
                    NULL,
                    NULL
                );
                
                -- Update email with interaction reference
                UPDATE dbo.EmailDump
                SET InteractionId = @InteractionId
                WHERE Id = @EmailId;
                
                SET @ProcessedCount = @ProcessedCount + 1;
                
                PRINT 'Created interaction ' + @TicketId + ' for email from ' + @FromEmail + ' (ConfigId: ' + ISNULL(CAST(@EmailConfigId AS VARCHAR(10)), 'NULL') + ')';
            END TRY
            BEGIN CATCH
                SET @ErrorCount = @ErrorCount + 1;
                PRINT 'Error processing email ' + @MessageId + ': ' + ERROR_MESSAGE();
            END CATCH
            
            FETCH NEXT FROM email_cursor INTO @EmailId, @MessageId, @FromEmail, @ToEmail, @Subject, @EmailCreatedAt, @EmailConfigId;
        END
        
        CLOSE email_cursor;
        DEALLOCATE email_cursor;
        
        DROP TABLE #EmailsToProcess;
        
        PRINT 'Completed. Processed: ' + CAST(@ProcessedCount AS VARCHAR(10)) + ', Errors: ' + CAST(@ErrorCount AS VARCHAR(10));
        
        -- Return summary
        SELECT 
            @ProcessedCount AS InteractionsCreated,
            @ErrorCount AS ErrorCount,
            GETUTCDATE() AS CompletedAt;
            
    END TRY
    BEGIN CATCH
        IF CURSOR_STATUS('global', 'email_cursor') >= 0
        BEGIN
            CLOSE email_cursor;
            DEALLOCATE email_cursor;
        END
        
        IF OBJECT_ID('tempdb..#EmailsToProcess') IS NOT NULL
            DROP TABLE #EmailsToProcess;
            
        -- Re-throw error
        DECLARE @ErrorMessage NVARCHAR(4000) = ERROR_MESSAGE();
        DECLARE @ErrorSeverity INT = ERROR_SEVERITY();
        DECLARE @ErrorState INT = ERROR_STATE();
        
        RAISERROR(@ErrorMessage, @ErrorSeverity, @ErrorState);
    END CATCH
END
GO

-- Grant execute permissions (adjust as needed)
-- GRANT EXECUTE ON dbo.CreateInteractionsFromEmails TO [YourUserOrRole];

PRINT 'Stored procedure CreateInteractionsFromEmails created successfully';
GO

-- Example usage:
-- EXEC dbo.CreateInteractionsFromEmails @BatchSize = 100;

-- To backfill EmailConfigId for existing interactions:
-- UPDATE i 
-- SET i.EmailConfigId = ec.Id
-- FROM dbo.Interactions i
-- INNER JOIN dbo.EmailDump e ON e.InteractionId = i.Id
-- INNER JOIN dbo.EmailConfiguration ec ON LOWER(e.ToEmailId) LIKE '%' + LOWER(ec.MailboxUserPrincipalName) + '%'
-- WHERE i.EmailConfigId IS NULL;
