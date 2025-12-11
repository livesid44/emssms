-- =============================================
-- Sample Data Generation Script for Campaign Manager
-- Generates 100,000 leads with realistic data for dashboard testing
-- =============================================

USE CampaignManagerDB;
GO

PRINT 'Starting sample data generation...';
PRINT 'This script will create:';
PRINT '  - 1 Demo Project';
PRINT '  - 1 Demo Campaign with 100,000 leads';
PRINT '  - 4 Sample Supervisors';
PRINT '  - 20 Sample Agents';
PRINT '  - 9 Disposition codes';
PRINT '  - ~40,000 Lead dispositions';
PRINT '';

-- Variables
DECLARE @CampaignId UNIQUEIDENTIFIER;
DECLARE @ProjectId UNIQUEIDENTIFIER;
DECLARE @LeadCount INT = 0;
DECLARE @BatchSize INT = 1000;
DECLARE @TotalLeads INT = 100000;

-- Get or create a test project
IF NOT EXISTS (SELECT 1 FROM Projects WHERE Name = 'Sample Demo Project')
BEGIN
    SET @ProjectId = NEWID();
    INSERT INTO Projects (Id, Name, Description, IsActive, AuthenticationType, LdapUseSsl, CreatedAt)
    VALUES (@ProjectId, 'Sample Demo Project', 'Demo project with sample data for dashboard testing', 1, 0, 0, GETUTCDATE());
    PRINT '✓ Created sample project';
END
ELSE
BEGIN
    SELECT @ProjectId = Id FROM Projects WHERE Name = 'Sample Demo Project';
    PRINT '✓ Using existing sample project';
END

-- Create or get sample campaign
IF NOT EXISTS (SELECT 1 FROM Campaigns WHERE Name = 'Demo Payment Reminder Campaign')
BEGIN
    SET @CampaignId = NEWID();
    INSERT INTO Campaigns (
        Id, ProjectId, Name, Description, Status, Channels, IsSchedulerEnabled,
        CreatedAt, UpdatedAt
    )
    VALUES (
        @CampaignId,
        @ProjectId,
        'Demo Payment Reminder Campaign',
        'Sample campaign for payment reminders with 100K leads',
        1, -- Active
        3, -- Email + Call (1 + 2 = 3)
        0, -- IsSchedulerEnabled = false
        GETUTCDATE(),
        GETUTCDATE()
    );
    
    -- Create campaign fields (FieldType: String=0, Number=1, Date=2, Boolean=3, Email=4, Phone=5)
    INSERT INTO CampaignFields (Id, CampaignId, FieldName, DisplayName, FieldType, IsRequired, UseForEmail, UseForVoice, DisplayOrder, CreatedAt)
    VALUES
        (NEWID(), @CampaignId, 'Number', 'Phone Number', 5, 1, 0, 1, 1, GETUTCDATE()),
        (NEWID(), @CampaignId, 'emailid', 'Email Address', 4, 1, 1, 0, 2, GETUTCDATE()),
        (NEWID(), @CampaignId, 'Account_number', 'Account Number', 0, 1, 0, 0, 3, GETUTCDATE()),
        (NEWID(), @CampaignId, 'Customername', 'Customer Name', 0, 1, 0, 0, 4, GETUTCDATE()),
        (NEWID(), @CampaignId, 'duedate', 'Due Date', 2, 1, 0, 0, 5, GETUTCDATE()),
        (NEWID(), @CampaignId, 'amount', 'Amount Due', 1, 1, 0, 0, 6, GETUTCDATE());
    
    PRINT '✓ Created sample campaign and fields';
END
ELSE
BEGIN
    SELECT @CampaignId = Id FROM Campaigns WHERE Name = 'Demo Payment Reminder Campaign';
    PRINT '✓ Using existing sample campaign';
END

-- Create sample dispositions if they don't exist
DECLARE @DispTable TABLE (Code VARCHAR(50), Name VARCHAR(100), IsQualified BIT);
INSERT INTO @DispTable VALUES 
    ('CNT', 'Contacted', 1),
    ('PTP', 'Promise to Pay', 1),
    ('PAID', 'Payment Done', 1),
    ('RNA', 'Ringing No Answer', 0),
    ('BUSY', 'Busy', 0),
    ('NI', 'Not Interested', 0),
    ('CB', 'Call Back', 0),
    ('INV', 'Invalid Number', 0),
    ('DNC', 'Do Not Call', 0);

-- Insert dispositions for the campaign
INSERT INTO Dispositions (Id, ProjectId, Code, Name, IsQualified, RequiresCallback, IsActive, DisplayOrder, CreatedAt)
SELECT NEWID(), @ProjectId, Code, Name, IsQualified, 
       CASE WHEN Code IN ('CB', 'RNA', 'BUSY') THEN 1 ELSE 0 END,
       1, -- IsActive
       ROW_NUMBER() OVER (ORDER BY Code),
       GETUTCDATE()
FROM @DispTable dt
WHERE NOT EXISTS (
    SELECT 1 FROM Dispositions d 
    WHERE d.ProjectId = @ProjectId AND d.Code = dt.Code
);
PRINT '✓ Created sample dispositions';

-- Create sample agents and supervisors
DECLARE @AgentCount INT = 20;
DECLARE @SupervisorCount INT = 4;
DECLARE @i INT = 1;

WHILE @i <= @SupervisorCount
BEGIN
    IF NOT EXISTS (SELECT 1 FROM Users WHERE Email = 'supervisor' + CAST(@i AS VARCHAR) + '@demo.local')
    BEGIN
        INSERT INTO Users (Id, ProjectId, Email, FirstName, LastName, Role, PasswordHash, IsActive, IsOnline, CreatedAt)
        VALUES (
            NEWID(),
            @ProjectId,
            'supervisor' + CAST(@i AS VARCHAR) + '@demo.local',
            'Supervisor',
            'Demo ' + CAST(@i AS VARCHAR),
            2, -- Supervisor role
            'AQAAAAEAACcQAAAAEDummyHashForDemoOnly', -- Demo hash (not for production)
            1,
            0, -- IsOnline
            GETUTCDATE()
        );
    END
    SET @i = @i + 1;
END
PRINT '✓ Created ' + CAST(@SupervisorCount AS VARCHAR) + ' sample supervisors';

SET @i = 1;
WHILE @i <= @AgentCount
BEGIN
    IF NOT EXISTS (SELECT 1 FROM Users WHERE Email = 'agent' + CAST(@i AS VARCHAR) + '@demo.local')
    BEGIN
        INSERT INTO Users (Id, ProjectId, Email, FirstName, LastName, Role, PasswordHash, IsActive, IsOnline, CreatedAt)
        VALUES (
            NEWID(),
            @ProjectId,
            'agent' + CAST(@i AS VARCHAR) + '@demo.local',
            'Agent',
            'Demo ' + CAST(@i AS VARCHAR),
            3, -- Agent role
            'AQAAAAEAACcQAAAAEDummyHashForDemoOnly', -- Demo hash (not for production)
            1,
            0, -- IsOnline
            GETUTCDATE()
        );
    END
    SET @i = @i + 1;
END
PRINT '✓ Created ' + CAST(@AgentCount AS VARCHAR) + ' sample agents';

-- Generate leads in batches
PRINT '';
PRINT 'Starting lead generation (this may take a few minutes)...';

DECLARE @BatchNumber INT = 0;
DECLARE @MaxBatches INT = @TotalLeads / @BatchSize;

WHILE @BatchNumber < @MaxBatches
BEGIN
    -- Generate batch of leads with realistic Indian names and data
    INSERT INTO CampaignLeads (Id, CampaignId, Data, Status, EmailStatus, CallStatus, EmailAttempts, CallAttempts, CreatedAt, UpdatedAt)
    SELECT 
        NEWID(),
        @CampaignId,
        '{' +
            '"Number":"+91' + RIGHT('00000000' + CAST(ABS(CHECKSUM(NEWID())) % 1000000000 AS VARCHAR), 10) + '",' +
            '"emailid":"customer' + CAST((@BatchNumber * @BatchSize) + (ROW_NUMBER() OVER (ORDER BY (SELECT NULL))) AS VARCHAR) + '@example.com",' +
            '"Account_number":"AC' + RIGHT('0000000' + CAST(ABS(CHECKSUM(NEWID())) % 10000000 AS VARCHAR), 10) + '",' +
            '"Customername":"' + 
                CASE (ABS(CHECKSUM(NEWID())) % 20)
                    WHEN 0 THEN 'Rahul Kumar'
                    WHEN 1 THEN 'Priya Sharma'
                    WHEN 2 THEN 'Amit Patel'
                    WHEN 3 THEN 'Sneha Singh'
                    WHEN 4 THEN 'Raj Verma'
                    WHEN 5 THEN 'Anjali Gupta'
                    WHEN 6 THEN 'Vikram Shah'
                    WHEN 7 THEN 'Pooja Reddy'
                    WHEN 8 THEN 'Arjun Nair'
                    WHEN 9 THEN 'Neha Joshi'
                    WHEN 10 THEN 'Sanjay Mehta'
                    WHEN 11 THEN 'Kavita Rao'
                    WHEN 12 THEN 'Rohan Desai'
                    WHEN 13 THEN 'Divya Pillai'
                    WHEN 14 THEN 'Karan Malhotra'
                    WHEN 15 THEN 'Riya Chopra'
                    WHEN 16 THEN 'Aditya Iyer'
                    WHEN 17 THEN 'Simran Kapoor'
                    WHEN 18 THEN 'Varun Agarwal'
                    ELSE 'Megha Kulkarni'
                END + '",' +
            '"duedate":"' + CONVERT(VARCHAR, DATEADD(DAY, -(ABS(CHECKSUM(NEWID())) % 90), GETUTCDATE()), 23) + '",' +
            '"amount":"' + CAST((ABS(CHECKSUM(NEWID())) % 50000) + 1000 AS VARCHAR) + '"' +
        '}',
        CASE (ABS(CHECKSUM(NEWID())) % 10)
            WHEN 0 THEN 0 -- New
            WHEN 1 THEN 1 -- In Progress
            WHEN 2 THEN 2 -- Pending
            WHEN 3 THEN 3 -- Disposed
            WHEN 4 THEN 4 -- Completed
            WHEN 5 THEN 5 -- On Hold
            WHEN 6 THEN 3 -- Disposed
            WHEN 7 THEN 4 -- Completed
            WHEN 8 THEN 1 -- In Progress
            ELSE 0 -- New
        END,
        CASE (ABS(CHECKSUM(NEWID())) % 5)
            WHEN 0 THEN 0 -- Not Sent
            WHEN 1 THEN 1 -- Sent
            WHEN 2 THEN 2 -- Delivered
            WHEN 3 THEN 3 -- Opened
            ELSE 4 -- Clicked
        END,
        CASE (ABS(CHECKSUM(NEWID())) % 8)
            WHEN 0 THEN 0 -- Not Called
            WHEN 1 THEN 1 -- Called
            WHEN 2 THEN 2 -- Connected
            WHEN 3 THEN 3 -- Busy
            WHEN 4 THEN 4 -- No Answer
            WHEN 5 THEN 2 -- Connected
            WHEN 6 THEN 1 -- Called
            ELSE 0 -- Not Called
        END,
        ABS(CHECKSUM(NEWID())) % 5, -- Email attempts (0-4)
        ABS(CHECKSUM(NEWID())) % 6, -- Call attempts (0-5)
        DATEADD(MINUTE, -(ABS(CHECKSUM(NEWID())) % 43200), GETUTCDATE()), -- Random time in last 30 days
        GETUTCDATE()
    FROM 
        (SELECT TOP (@BatchSize) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n FROM sys.objects o1 CROSS JOIN sys.objects o2) AS Numbers;

    SET @LeadCount = @LeadCount + @@ROWCOUNT;
    SET @BatchNumber = @BatchNumber + 1;

    IF @BatchNumber % 10 = 0
    BEGIN
        PRINT '  Progress: ' + CAST(@LeadCount AS VARCHAR) + ' / ' + CAST(@TotalLeads AS VARCHAR) + ' leads generated...';
    END
END

PRINT '✓ Lead generation complete. Total leads: ' + CAST(@LeadCount AS VARCHAR);

-- Generate sample dispositions for ~40% of leads
PRINT '';
PRINT 'Generating sample dispositions...';

INSERT INTO LeadDispositions (Id, LeadId, CampaignId, DispositionCode, SubDispositionCode, Comments, DisposedById, CreatedAt, CallbackDateTime, Channel)
SELECT TOP (40000)
    NEWID(),
    l.Id,
    @CampaignId,
    (SELECT TOP 1 Code FROM Dispositions WHERE ProjectId = @ProjectId ORDER BY NEWID()),
    CASE (ABS(CHECKSUM(NEWID())) % 5)
        WHEN 0 THEN 'Follow up required'
        WHEN 1 THEN 'Customer agreed to pay'
        WHEN 2 THEN 'Partial payment done'
        WHEN 3 THEN 'Will call back later'
        ELSE NULL
    END,
    CASE (ABS(CHECKSUM(NEWID())) % 4)
        WHEN 0 THEN 'Customer contacted successfully'
        WHEN 1 THEN 'Left voicemail'
        WHEN 2 THEN 'Sent email reminder'
        ELSE 'No response yet'
    END,
    (SELECT TOP 1 Id FROM Users WHERE ProjectId = @ProjectId AND Role = 3 ORDER BY NEWID()), -- Role 3 = Agent
    DATEADD(MINUTE, -(ABS(CHECKSUM(NEWID())) % 20160), GETUTCDATE()), -- Random time in last 14 days
    CASE WHEN (ABS(CHECKSUM(NEWID())) % 3) = 0 
        THEN DATEADD(DAY, (ABS(CHECKSUM(NEWID())) % 7) + 1, GETUTCDATE())
        ELSE NULL
    END,
    CASE (ABS(CHECKSUM(NEWID())) % 2)
        WHEN 0 THEN 0 -- Email
        ELSE 1 -- Call
    END
FROM CampaignLeads l
WHERE l.CampaignId = @CampaignId
ORDER BY NEWID();

PRINT '✓ Disposition generation complete. Total dispositions: ' + CAST(@@ROWCOUNT AS VARCHAR);

-- Summary
PRINT '';
PRINT '==================================================';
PRINT 'SAMPLE DATA GENERATION COMPLETED SUCCESSFULLY!';
PRINT '==================================================';
PRINT 'Campaign ID: ' + CAST(@CampaignId AS VARCHAR(50));
PRINT 'Campaign Name: Demo Payment Reminder Campaign';
PRINT 'Total Leads: ' + CAST(@LeadCount AS VARCHAR);
PRINT 'Total Dispositions: ~40,000';
PRINT 'Sample Agents: ' + CAST(@AgentCount AS VARCHAR);
PRINT 'Sample Supervisors: ' + CAST(@SupervisorCount AS VARCHAR);
PRINT '';
PRINT 'You can now use this data for dashboard testing.';
PRINT 'The dashboard will show trends, charts, and analytics';
PRINT 'based on this sample campaign data.';
PRINT '';

GO
