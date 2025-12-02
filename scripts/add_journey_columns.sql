-- Add Journey Sequencing columns to CampaignStrategies table
-- Run this script if you get "Invalid column name 'ChannelSequence'" error
-- Alternative: Restart the API to auto-recreate the database

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[CampaignStrategies]') AND name = 'ChannelSequence')
BEGIN
    ALTER TABLE [CampaignStrategies] ADD [ChannelSequence] NVARCHAR(20) NOT NULL DEFAULT 'Both';
    PRINT 'Added ChannelSequence column';
END

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[CampaignStrategies]') AND name = 'DelayAfterUploadMinutes')
BEGIN
    ALTER TABLE [CampaignStrategies] ADD [DelayAfterUploadMinutes] INT NOT NULL DEFAULT 0;
    PRINT 'Added DelayAfterUploadMinutes column';
END

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[CampaignStrategies]') AND name = 'DelayBetweenChannelsMinutes')
BEGIN
    ALTER TABLE [CampaignStrategies] ADD [DelayBetweenChannelsMinutes] INT NOT NULL DEFAULT 0;
    PRINT 'Added DelayBetweenChannelsMinutes column';
END

PRINT 'Journey sequencing columns added successfully';
