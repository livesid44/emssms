-- SQL Script to add UseForEmail and UseForVoice columns to CampaignFields table
-- Run this if you get "Invalid column name 'UseForEmail'" error and don't want to recreate the database

-- Add UseForEmail column (default false)
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('CampaignFields') AND name = 'UseForEmail')
BEGIN
    ALTER TABLE [CampaignFields] ADD [UseForEmail] BIT NOT NULL DEFAULT 0;
    PRINT 'Added UseForEmail column to CampaignFields table';
END
ELSE
BEGIN
    PRINT 'UseForEmail column already exists';
END
GO

-- Add UseForVoice column (default false)
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('CampaignFields') AND name = 'UseForVoice')
BEGIN
    ALTER TABLE [CampaignFields] ADD [UseForVoice] BIT NOT NULL DEFAULT 0;
    PRINT 'Added UseForVoice column to CampaignFields table';
END
ELSE
BEGIN
    PRINT 'UseForVoice column already exists';
END
GO

-- Optionally, set UseForEmail=1 for fields that have Email type
UPDATE [CampaignFields] SET [UseForEmail] = 1 WHERE [FieldType] = 3; -- 3 = Email in enum
PRINT 'Set UseForEmail=1 for fields with Email type';
GO

-- Optionally, set UseForVoice=1 for fields that have Phone type
UPDATE [CampaignFields] SET [UseForVoice] = 1 WHERE [FieldType] = 4; -- 4 = Phone in enum
PRINT 'Set UseForVoice=1 for fields with Phone type';
GO

PRINT 'Migration complete!';
