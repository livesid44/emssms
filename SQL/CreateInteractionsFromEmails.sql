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
            Subject NVARCHAR(MAX),
            CreatedAt DATETIME
        );
        
        -- Get unassigned incoming emails
        INSERT INTO #EmailsToProcess (Id, MessageId, FromEmailId, Subject, CreatedAt)
        SELECT TOP (@BatchSize) 
            Id, 
            MessageId, 
            FromEmailId, 
            Subject, 
            CreatedAt
        FROM dbo.EmailDump
        WHERE InteractionId IS NULL 
            AND Direction = 'Incoming'
            AND FromEmailId IS NOT NULL
        ORDER BY CreatedAt DESC;
        
        PRINT 'Found ' + CAST(@@ROWCOUNT AS VARCHAR(10)) + ' emails to process';
        
        -- Process each email
        DECLARE @EmailId NVARCHAR(450);
        DECLARE @MessageId NVARCHAR(450);
        DECLARE @FromEmail NVARCHAR(500);
        DECLARE @Subject NVARCHAR(MAX);
        DECLARE @EmailCreatedAt DATETIME;
        
        DECLARE email_cursor CURSOR FOR
        SELECT Id, MessageId, FromEmailId, Subject, CreatedAt
        FROM #EmailsToProcess;
        
        OPEN email_cursor;
        
        FETCH NEXT FROM email_cursor INTO @EmailId, @MessageId, @FromEmail, @Subject, @EmailCreatedAt;
        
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
                
                -- Create interaction
                DECLARE @InteractionId NVARCHAR(450) = CONVERT(NVARCHAR(450), NEWID());
                
                INSERT INTO dbo.Interactions (
                    Id, 
                    TicketId, 
                    Name, 
                    EmailId, 
                    Status, 
                    Subject, 
                    AssignedToUserId, 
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
                
                PRINT 'Created interaction ' + @TicketId + ' for email from ' + @FromEmail;
            END TRY
            BEGIN CATCH
                SET @ErrorCount = @ErrorCount + 1;
                PRINT 'Error processing email ' + @MessageId + ': ' + ERROR_MESSAGE();
            END CATCH
            
            FETCH NEXT FROM email_cursor INTO @EmailId, @MessageId, @FromEmail, @Subject, @EmailCreatedAt;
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
