-- SQL Script to add Voice API configuration columns to CampaignApiConfigs table
-- Run this if you don't want to recreate the database and lose existing data

-- Add VoiceRequestTemplate column (stores the JSON request template with placeholders)
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[CampaignApiConfigs]') AND name = 'VoiceRequestTemplate')
BEGIN
    ALTER TABLE [CampaignApiConfigs] ADD [VoiceRequestTemplate] NVARCHAR(MAX) NULL;
END
GO

-- Add VoiceHttpMethod column (POST, PUT, etc.)
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[CampaignApiConfigs]') AND name = 'VoiceHttpMethod')
BEGIN
    ALTER TABLE [CampaignApiConfigs] ADD [VoiceHttpMethod] NVARCHAR(20) NULL DEFAULT 'POST';
END
GO

-- Add VoiceHeaders column (additional headers as JSON)
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[CampaignApiConfigs]') AND name = 'VoiceHeaders')
BEGIN
    ALTER TABLE [CampaignApiConfigs] ADD [VoiceHeaders] NVARCHAR(MAX) NULL;
END
GO

-- Example: Update an existing API config with Voice settings
-- UPDATE CampaignApiConfigs 
-- SET VoiceRequestTemplate = '{
--   "destination": "{{Phone}}",
--   "entryPointId": "your-entry-point-id",
--   "outboundType": "OUTDIAL",
--   "mediaType": "telephony",
--   "origin": "+441753944970",
--   "customAttributes": {"leadid": "{{LeadId}}"}
-- }',
-- VoiceHttpMethod = 'POST',
-- VoiceHeaders = '{"Content-Type": "application/json"}'
-- WHERE CampaignId = 'your-campaign-id';
