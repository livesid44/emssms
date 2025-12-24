-- =============================================
-- Stored Procedure: ProcessVideoLeads
-- Description: Extracts video lead data from EmailDump HTML content
-- Processes emails with subject "Lead Captured from Video Call"
-- =============================================

CREATE OR ALTER PROCEDURE dbo.ProcessVideoLeads
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @EmailId NVARCHAR(50);
    DECLARE @InteractionId NVARCHAR(50);
    DECLARE @HtmlContent NVARCHAR(MAX);
    DECLARE @MobileNumber NVARCHAR(20);
    DECLARE @ProductName NVARCHAR(200);
    DECLARE @CustomerName NVARCHAR(200);
    DECLARE @CustomerEmail NVARCHAR(200);
    DECLARE @ProcessedCount INT = 0;
    DECLARE @ErrorCount INT = 0;

    -- Create VideoLeads table if it doesn't exist
    IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'dbo.VideoLeads') AND type in (N'U'))
    BEGIN
        CREATE TABLE dbo.VideoLeads (
            Id INT IDENTITY(1,1) PRIMARY KEY,
            EmailDumpId NVARCHAR(50) NOT NULL,
            InteractionId NVARCHAR(50) NULL,
            MobileNumber NVARCHAR(20) NULL,
            ProductName NVARCHAR(200) NULL,
            CustomerName NVARCHAR(200) NULL,
            CustomerEmail NVARCHAR(200) NULL,
            ProcessedAt DATETIME NOT NULL DEFAULT (GETUTCDATE()),
            CONSTRAINT FK_VideoLeads_EmailDump FOREIGN KEY (EmailDumpId) REFERENCES dbo.EmailDump(Id)
        );

        CREATE INDEX IX_VideoLeads_EmailDumpId ON dbo.VideoLeads(EmailDumpId);
        CREATE INDEX IX_VideoLeads_InteractionId ON dbo.VideoLeads(InteractionId);
        CREATE INDEX IX_VideoLeads_MobileNumber ON dbo.VideoLeads(MobileNumber);
        
        -- Add foreign key separately after table creation
        -- InteractionId can be NULL, so we don't enforce FK constraint for better flexibility
        PRINT '  Created VideoLeads table (without FK to Interactions for flexibility)';
    END

    -- Cursor to process video lead emails
    DECLARE video_cursor CURSOR FOR
    SELECT 
        ed.Id,
        i.Id,
        ed.HtmlContent
    FROM dbo.EmailDump ed
    LEFT JOIN dbo.Interactions i ON ed.InteractionId = i.Id
    WHERE ed.Subject = 'Lead Captured from Video Call'
      AND (i.Status IS NULL OR i.Status != 'Junk')
      AND ed.Id NOT IN (SELECT EmailDumpId FROM dbo.VideoLeads)
      AND ed.HtmlContent IS NOT NULL;

    OPEN video_cursor;

    FETCH NEXT FROM video_cursor INTO @EmailId, @InteractionId, @HtmlContent;

    WHILE @@FETCH_STATUS = 0
    BEGIN
        BEGIN TRY
            -- Reset variables
            SET @MobileNumber = NULL;
            SET @ProductName = NULL;
            SET @CustomerName = NULL;
            SET @CustomerEmail = NULL;

            -- Extract Mobile Number
            -- Pattern: "Mobile Number: 7856878324" or "Mobile Number:7856878324"
            IF CHARINDEX('Mobile Number:', @HtmlContent) > 0
            BEGIN
                DECLARE @MobileStart INT = CHARINDEX('Mobile Number:', @HtmlContent) + LEN('Mobile Number:');
                DECLARE @MobileEnd INT;
                DECLARE @MobileText NVARCHAR(500);
                
                -- Get text after "Mobile Number:"
                SET @MobileText = SUBSTRING(@HtmlContent, @MobileStart, 200);
                
                -- Find the end (next HTML tag or newline)
                SET @MobileEnd = PATINDEX('%[<\n\r]%', @MobileText);
                IF @MobileEnd > 0
                    SET @MobileText = LEFT(@MobileText, @MobileEnd - 1);
                
                -- Extract only digits
                SET @MobileNumber = REPLACE(REPLACE(REPLACE(LTRIM(RTRIM(@MobileText)), ' ', ''), CHAR(13), ''), CHAR(10), '');
                
                -- Keep only numeric characters
                DECLARE @CleanMobile NVARCHAR(20) = '';
                DECLARE @i INT = 1;
                WHILE @i <= LEN(@MobileNumber)
                BEGIN
                    IF SUBSTRING(@MobileNumber, @i, 1) LIKE '[0-9]'
                        SET @CleanMobile = @CleanMobile + SUBSTRING(@MobileNumber, @i, 1);
                    SET @i = @i + 1;
                END
                SET @MobileNumber = @CleanMobile;
            END

            -- Extract Product Name
            -- Pattern: "Product Name: Saving Account" or "Product Name:Saving Account"
            IF CHARINDEX('Product Name:', @HtmlContent) > 0
            BEGIN
                DECLARE @ProductStart INT = CHARINDEX('Product Name:', @HtmlContent) + LEN('Product Name:');
                DECLARE @ProductEnd INT;
                DECLARE @ProductText NVARCHAR(500);
                
                SET @ProductText = SUBSTRING(@HtmlContent, @ProductStart, 300);
                SET @ProductEnd = PATINDEX('%[<]%', @ProductText);
                IF @ProductEnd > 0
                    SET @ProductText = LEFT(@ProductText, @ProductEnd - 1);
                
                SET @ProductName = LTRIM(RTRIM(REPLACE(REPLACE(REPLACE(@ProductText, CHAR(13), ''), CHAR(10), ''), CHAR(9), '')));
                
                -- Limit length
                IF LEN(@ProductName) > 200
                    SET @ProductName = LEFT(@ProductName, 200);
            END

            -- Extract Customer Name
            -- Pattern: "Customer Name: Mr. Dayanand" or "Customer Name:Mr. Dayanand"
            IF CHARINDEX('Customer Name:', @HtmlContent) > 0
            BEGIN
                DECLARE @NameStart INT = CHARINDEX('Customer Name:', @HtmlContent) + LEN('Customer Name:');
                DECLARE @NameEnd INT;
                DECLARE @NameText NVARCHAR(500);
                
                SET @NameText = SUBSTRING(@HtmlContent, @NameStart, 300);
                SET @NameEnd = PATINDEX('%[<]%', @NameText);
                IF @NameEnd > 0
                    SET @NameText = LEFT(@NameText, @NameEnd - 1);
                
                SET @CustomerName = LTRIM(RTRIM(REPLACE(REPLACE(REPLACE(@NameText, CHAR(13), ''), CHAR(10), ''), CHAR(9), '')));
                
                -- Limit length
                IF LEN(@CustomerName) > 200
                    SET @CustomerName = LEFT(@CustomerName, 200);
            END

            -- Extract Customer Email
            -- Pattern: "Customer Email ID: email@domain.com" or "Customer Email ID:"
            IF CHARINDEX('Customer Email ID:', @HtmlContent) > 0
            BEGIN
                DECLARE @EmailStart INT = CHARINDEX('Customer Email ID:', @HtmlContent) + LEN('Customer Email ID:');
                DECLARE @EmailEnd INT;
                DECLARE @EmailText NVARCHAR(500);
                
                SET @EmailText = SUBSTRING(@HtmlContent, @EmailStart, 300);
                SET @EmailEnd = PATINDEX('%[<]%', @EmailText);
                IF @EmailEnd > 0
                    SET @EmailText = LEFT(@EmailText, @EmailEnd - 1);
                
                SET @CustomerEmail = LTRIM(RTRIM(REPLACE(REPLACE(REPLACE(@EmailText, CHAR(13), ''), CHAR(10), ''), CHAR(9), '')));
                
                -- Check if it's a valid email pattern (basic check)
                IF @CustomerEmail NOT LIKE '%@%.%'
                    SET @CustomerEmail = NULL;
                
                -- Limit length
                IF LEN(@CustomerEmail) > 200
                    SET @CustomerEmail = LEFT(@CustomerEmail, 200);
            END

            -- Insert extracted data into VideoLeads table
            INSERT INTO dbo.VideoLeads (
                EmailDumpId,
                InteractionId,
                MobileNumber,
                ProductName,
                CustomerName,
                CustomerEmail,
                ProcessedAt
            )
            VALUES (
                @EmailId,
                @InteractionId,
                @MobileNumber,
                @ProductName,
                @CustomerName,
                @CustomerEmail,
                GETUTCDATE()
            );

            SET @ProcessedCount = @ProcessedCount + 1;

        END TRY
        BEGIN CATCH
            SET @ErrorCount = @ErrorCount + 1;
            
            -- Log error (optional - could be written to a logging table)
            PRINT 'Error processing EmailDumpId: ' + ISNULL(@EmailId, 'NULL');
            PRINT 'Error Message: ' + ERROR_MESSAGE();
        END CATCH

        FETCH NEXT FROM video_cursor INTO @EmailId, @InteractionId, @HtmlContent;
    END

    CLOSE video_cursor;
    DEALLOCATE video_cursor;

    -- Return summary
    SELECT 
        @ProcessedCount AS ProcessedCount,
        @ErrorCount AS ErrorCount,
        (SELECT COUNT(*) FROM dbo.VideoLeads) AS TotalVideoLeads;

    PRINT 'Video Lead Processing Complete';
    PRINT 'Processed: ' + CAST(@ProcessedCount AS NVARCHAR(10));
    PRINT 'Errors: ' + CAST(@ErrorCount AS NVARCHAR(10));
END
GO

-- =============================================
-- Usage:
-- EXEC dbo.ProcessVideoLeads;
-- =============================================
