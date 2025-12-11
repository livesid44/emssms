-- =============================================
-- Sample Leads Generation Script (Use Existing Campaign)
-- Generates 100,000 leads for an EXISTING campaign
-- 
-- USAGE:
-- 1. Set @TargetProjectId to your existing Project ID
-- 2. Set @TargetCampaignId to your existing Campaign ID
-- 3. Run the script
-- =============================================

USE CampaignManagerDB;
GO

PRINT 'Starting sample leads generation for existing campaign...';
PRINT '';

-- ==================== CONFIGURATION ====================
-- ** REPLACE THESE WITH YOUR ACTUAL IDs **
DECLARE @TargetProjectId UNIQUEIDENTIFIER = '00000000-0000-0000-0000-000000000000'; -- Replace with your Project ID
DECLARE @TargetCampaignId UNIQUEIDENTIFIER = '00000000-0000-0000-0000-000000000000'; -- Replace with your Campaign ID
-- =======================================================

DECLARE @LeadCount INT = 0;
DECLARE @BatchSize INT = 1000;
DECLARE @TotalLeads INT = 100000;
DECLARE @AgentCount INT;
DECLARE @DispositionCount INT;

-- Validate inputs
IF @TargetProjectId = '00000000-0000-0000-0000-000000000000' OR @TargetCampaignId = '00000000-0000-0000-0000-000000000000'
BEGIN
    PRINT 'ERROR: Please set valid @TargetProjectId and @TargetCampaignId values at the top of this script.';
    PRINT '';
    PRINT 'You can find your IDs by running:';
    PRINT '  SELECT Id, Name FROM Projects;';
    PRINT '  SELECT Id, Name FROM Campaigns WHERE ProjectId = ''your-project-id'';';
    RETURN;
END

-- Verify Project exists
IF NOT EXISTS (SELECT 1 FROM Projects WHERE Id = @TargetProjectId)
BEGIN
    PRINT 'ERROR: Project ID ' + CAST(@TargetProjectId AS VARCHAR(50)) + ' not found.';
    RETURN;
END

-- Verify Campaign exists and belongs to Project
IF NOT EXISTS (SELECT 1 FROM Campaigns WHERE Id = @TargetCampaignId AND ProjectId = @TargetProjectId)
BEGIN
    PRINT 'ERROR: Campaign ID ' + CAST(@TargetCampaignId AS VARCHAR(50)) + ' not found or does not belong to the specified Project.';
    RETURN;
END

PRINT '✓ Using Project: ' + (SELECT Name FROM Projects WHERE Id = @TargetProjectId);
PRINT '✓ Using Campaign: ' + (SELECT Name FROM Campaigns WHERE Id = @TargetCampaignId);
PRINT '';

-- Create sample users (agents) if they don't exist
IF NOT EXISTS (SELECT 1 FROM Users WHERE ProjectId = @TargetProjectId AND Email LIKE 'agent%@demo.local')
BEGIN
    PRINT 'Creating 20 sample agents...';
    
    DECLARE @AgentCounter INT = 1;
    WHILE @AgentCounter <= 20
    BEGIN
        INSERT INTO Users (Id, ProjectId, Email, PasswordHash, FirstName, LastName, Role, IsActive, IsOnline, CreatedAt)
        VALUES (
            NEWID(),
            @TargetProjectId,
            'agent' + CAST(@AgentCounter AS VARCHAR(2)) + '@demo.local',
            '$2a$11$YourHashedPasswordHere', -- Replace with actual hashed password
            'Agent',
            CAST(@AgentCounter AS VARCHAR(2)),
            3, -- Agent role
            1,
            0,
            GETUTCDATE()
        );
        SET @AgentCounter = @AgentCounter + 1;
    END
    PRINT '✓ Created 20 sample agents';
END
ELSE
BEGIN
    PRINT '✓ Using existing sample agents';
END

-- Create sample dispositions if they don't exist
IF NOT EXISTS (SELECT 1 FROM Dispositions WHERE Code = 'CONNECTED')
BEGIN
    PRINT 'Creating sample dispositions...';
    
    INSERT INTO Dispositions (Id, Code, Name, Description, IsQualified, RequiresCallback, IsActive, DisplayOrder, CreatedAt)
    VALUES
        (NEWID(), 'CONNECTED', 'Connected', 'Successfully connected with customer', 1, 0, 1, 1, GETUTCDATE()),
        (NEWID(), 'NOT_CONNECTED', 'Not Connected', 'Could not connect', 0, 1, 1, 2, GETUTCDATE()),
        (NEWID(), 'CALLBACK', 'Callback Requested', 'Customer requested callback', 0, 1, 1, 3, GETUTCDATE()),
        (NEWID(), 'DND', 'Do Not Disturb', 'Customer on DND list', 0, 0, 1, 4, GETUTCDATE()),
        (NEWID(), 'INTERESTED', 'Interested', 'Customer showed interest', 1, 0, 1, 5, GETUTCDATE()),
        (NEWID(), 'NOT_INTERESTED', 'Not Interested', 'Customer not interested', 0, 0, 1, 6, GETUTCDATE()),
        (NEWID(), 'WRONG_NUMBER', 'Wrong Number', 'Invalid phone number', 0, 0, 1, 7, GETUTCDATE()),
        (NEWID(), 'PAYMENT_DONE', 'Payment Completed', 'Payment received', 1, 0, 1, 8, GETUTCDATE()),
        (NEWID(), 'PAYMENT_PENDING', 'Payment Pending', 'Payment still pending', 0, 1, 1, 9, GETUTCDATE());
    
    PRINT '✓ Created 9 sample dispositions';
END
ELSE
BEGIN
    PRINT '✓ Using existing sample dispositions';
END

-- Generate 100,000 leads
PRINT 'Generating 100,000 sample leads...';

-- Indian names for realistic data
DECLARE @FirstNames TABLE (Name NVARCHAR(50));
INSERT INTO @FirstNames VALUES 
('Raj'),('Priya'),('Amit'),('Sneha'),('Rahul'),('Anjali'),('Vikram'),('Pooja'),
('Arjun'),('Kavita'),('Sanjay'),('Neha'),('Rohan'),('Divya'),('Anil'),('Swati');

DECLARE @LastNames TABLE (Name NVARCHAR(50));
INSERT INTO @LastNames VALUES 
('Kumar'),('Sharma'),('Patel'),('Singh'),('Reddy'),('Nair'),('Gupta'),('Mehta'),
('Shah'),('Jain'),('Rao'),('Iyer'),('Chopra'),('Verma'),('Agarwal'),('Malhotra');

WHILE @LeadCount < @TotalLeads
BEGIN
    INSERT INTO Leads (
        Id, CampaignId, Data, Status, EmailStatus, CallStatus,
        EmailAttempts, CallAttempts, CreatedAt, UpdatedAt
    )
    SELECT TOP (@BatchSize)
        NEWID() AS Id,
        @TargetCampaignId AS CampaignId,
        '{"Number":"+919' + 
            RIGHT('000000000' + CAST(ABS(CHECKSUM(NEWID())) % 1000000000 AS VARCHAR(9)), 9) + 
            '","emailid":"' + 
            LOWER((SELECT TOP 1 Name FROM @FirstNames ORDER BY NEWID())) + 
            CAST(ABS(CHECKSUM(NEWID())) % 1000 AS VARCHAR(4)) + 
            '@example.com","Account_number":"ACC' + 
            RIGHT('00000000' + CAST(ABS(CHECKSUM(NEWID())) % 100000000 AS VARCHAR(8)), 8) + 
            '","Customername":"' + 
            (SELECT TOP 1 Name FROM @FirstNames ORDER BY NEWID()) + ' ' + 
            (SELECT TOP 1 Name FROM @LastNames ORDER BY NEWID()) + 
            '","duedate":"' + 
            CONVERT(VARCHAR(10), DATEADD(DAY, ABS(CHECKSUM(NEWID())) % 365, '2025-01-01'), 23) + 
            '","amount":"' + 
            CAST((ABS(CHECKSUM(NEWID())) % 49500) + 500 AS VARCHAR(10)) + 
            '"}' AS Data,
        ABS(CHECKSUM(NEWID())) % 5 AS Status, -- 0-4 (New, InProgress, Pending, Disposed, Completed)
        CASE WHEN ABS(CHECKSUM(NEWID())) % 3 = 0 THEN 2 ELSE ABS(CHECKSUM(NEWID())) % 2 END AS EmailStatus,
        ABS(CHECKSUM(NEWID())) % 3 AS CallStatus,
        ABS(CHECKSUM(NEWID())) % 4 AS EmailAttempts,
        ABS(CHECKSUM(NEWID())) % 5 AS CallAttempts,
        DATEADD(MINUTE, -ABS(CHECKSUM(NEWID())) % 43200, GETUTCDATE()) AS CreatedAt,
        GETUTCDATE() AS UpdatedAt
    FROM sys.objects;
    
    SET @LeadCount = @LeadCount + @BatchSize;
    
    IF @LeadCount % 10000 = 0
        PRINT '  Generated ' + CAST(@LeadCount AS VARCHAR(10)) + ' leads...';
END

PRINT '✓ Generated ' + CAST(@LeadCount AS VARCHAR(10)) + ' leads';

-- Generate sample dispositions for ~40% of leads
PRINT 'Generating sample dispositions...';

INSERT INTO LeadDispositions (
    Id, LeadId, CampaignId, DispositionCode, SubDispositionCode,
    Notes, DisposedById, Channel, CreatedAt, UpdatedAt, CallbackDateTime
)
SELECT TOP 40000
    NEWID(),
    L.Id,
    L.CampaignId,
    (SELECT TOP 1 Code FROM Dispositions ORDER BY NEWID()),
    NULL,
    'Sample disposition note',
    (SELECT TOP 1 Id FROM Users WHERE ProjectId = @TargetProjectId AND Role = 3 ORDER BY NEWID()),
    ABS(CHECKSUM(NEWID())) % 2, -- 0=Email, 1=Call
    DATEADD(MINUTE, -ABS(CHECKSUM(NEWID())) % 10080, GETUTCDATE()),
    GETUTCDATE(),
    CASE WHEN ABS(CHECKSUM(NEWID())) % 5 = 0 
         THEN DATEADD(DAY, ABS(CHECKSUM(NEWID())) % 30, GETUTCDATE()) 
         ELSE NULL END
FROM Leads L
WHERE L.CampaignId = @TargetCampaignId
ORDER BY NEWID();

PRINT '✓ Generated ' + CAST(@@ROWCOUNT AS VARCHAR(10)) + ' dispositions';
PRINT '';
PRINT 'Sample leads generation completed successfully!';
PRINT 'Total leads in campaign: ' + CAST((SELECT COUNT(*) FROM Leads WHERE CampaignId = @TargetCampaignId) AS VARCHAR(10));
GO
