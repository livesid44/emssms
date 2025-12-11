-- =============================================
-- Cleanup Script for Sample Campaign Data
-- Removes all sample data created by generate_sample_campaign_data.sql
-- =============================================

USE CampaignManagerDB;
GO

PRINT 'Starting sample data cleanup...';
PRINT '';

DECLARE @ProjectId UNIQUEIDENTIFIER;
DECLARE @CampaignId UNIQUEIDENTIFIER;
DECLARE @DeletedCount INT;

-- Get sample project and campaign IDs
SELECT @ProjectId = Id FROM Projects WHERE Name = 'Sample Demo Project';
SELECT @CampaignId = Id FROM Campaigns WHERE Name = 'Demo Payment Reminder Campaign';

IF @ProjectId IS NULL AND @CampaignId IS NULL
BEGIN
    PRINT 'No sample data found to clean up.';
    RETURN;
END

-- Delete in correct order to respect foreign key constraints

-- 1. Delete Lead Dispositions
IF @CampaignId IS NOT NULL
BEGIN
    DELETE FROM LeadDispositions WHERE LeadId IN (SELECT Id FROM Leads WHERE CampaignId = @CampaignId);
    SET @DeletedCount = @@ROWCOUNT;
    PRINT '✓ Deleted ' + CAST(@DeletedCount AS VARCHAR(10)) + ' lead dispositions';
END

-- 2. Delete Leads
IF @CampaignId IS NOT NULL
BEGIN
    DELETE FROM Leads WHERE CampaignId = @CampaignId;
    SET @DeletedCount = @@ROWCOUNT;
    PRINT '✓ Deleted ' + CAST(@DeletedCount AS VARCHAR(10)) + ' leads';
END

-- 3. Delete Campaign Fields
IF @CampaignId IS NOT NULL
BEGIN
    DELETE FROM CampaignFields WHERE CampaignId = @CampaignId;
    SET @DeletedCount = @@ROWCOUNT;
    PRINT '✓ Deleted ' + CAST(@DeletedCount AS VARCHAR(10)) + ' campaign fields';
END

-- 4. Delete Campaign
IF @CampaignId IS NOT NULL
BEGIN
    DELETE FROM Campaigns WHERE Id = @CampaignId;
    PRINT '✓ Deleted demo campaign';
END

-- 5. Delete Sample Users (Agents and Supervisors)
IF @ProjectId IS NOT NULL
BEGIN
    DELETE FROM Users WHERE ProjectId = @ProjectId AND Email LIKE 'agent%@demo.local';
    SET @DeletedCount = @@ROWCOUNT;
    PRINT '✓ Deleted ' + CAST(@DeletedCount AS VARCHAR(10)) + ' sample agents';
    
    DELETE FROM Users WHERE ProjectId = @ProjectId AND Email LIKE 'supervisor%@demo.local';
    SET @DeletedCount = @@ROWCOUNT;
    PRINT '✓ Deleted ' + CAST(@DeletedCount AS VARCHAR(10)) + ' sample supervisors';
END

-- 6. Delete Sample Dispositions (handle parent-child relationships)
-- First delete child dispositions (those with ParentId)
DELETE FROM Dispositions 
WHERE ParentId IN (
    SELECT Id FROM Dispositions 
    WHERE Code IN ('CONNECTED', 'NOT_CONNECTED', 'CALLBACK', 'DND', 'INTERESTED', 'NOT_INTERESTED', 'WRONG_NUMBER', 'PAYMENT_DONE', 'PAYMENT_PENDING')
);
SET @DeletedCount = @@ROWCOUNT;
IF @DeletedCount > 0
    PRINT '✓ Deleted ' + CAST(@DeletedCount AS VARCHAR(10)) + ' child dispositions';

-- Then delete parent dispositions
DELETE FROM Dispositions 
WHERE Code IN ('CONNECTED', 'NOT_CONNECTED', 'CALLBACK', 'DND', 'INTERESTED', 'NOT_INTERESTED', 'WRONG_NUMBER', 'PAYMENT_DONE', 'PAYMENT_PENDING');
SET @DeletedCount = @@ROWCOUNT;
PRINT '✓ Deleted ' + CAST(@DeletedCount AS VARCHAR(10)) + ' sample dispositions';

-- 7. Delete Sample Project
IF @ProjectId IS NOT NULL
BEGIN
    DELETE FROM Projects WHERE Id = @ProjectId;
    PRINT '✓ Deleted sample project';
END

PRINT '';
PRINT 'Sample data cleanup completed successfully!';
GO
