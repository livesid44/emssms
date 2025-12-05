-- Migration: Add Encryption and Compliance columns
-- Date: 2024-12-05
-- Description: Adds compliance requirements and encryption fields to Projects and CampaignApiConfigs tables

-- =============================================
-- Projects Table - Add Compliance and Encryption columns
-- =============================================

-- Check if columns exist before adding
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'Projects') AND name = 'ComplianceHipaa')
BEGIN
    ALTER TABLE [Projects] ADD [ComplianceHipaa] BIT NOT NULL DEFAULT 0;
    PRINT 'Added ComplianceHipaa column to Projects';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'Projects') AND name = 'ComplianceGdpr')
BEGIN
    ALTER TABLE [Projects] ADD [ComplianceGdpr] BIT NOT NULL DEFAULT 0;
    PRINT 'Added ComplianceGdpr column to Projects';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'Projects') AND name = 'ComplianceDpdpa')
BEGIN
    ALTER TABLE [Projects] ADD [ComplianceDpdpa] BIT NOT NULL DEFAULT 0;
    PRINT 'Added ComplianceDpdpa column to Projects';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'Projects') AND name = 'ComplianceNotes')
BEGIN
    ALTER TABLE [Projects] ADD [ComplianceNotes] NVARCHAR(2000) NULL;
    PRINT 'Added ComplianceNotes column to Projects';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'Projects') AND name = 'EnableDataEncryption')
BEGIN
    ALTER TABLE [Projects] ADD [EnableDataEncryption] BIT NOT NULL DEFAULT 0;
    PRINT 'Added EnableDataEncryption column to Projects';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'Projects') AND name = 'EncryptionKey')
BEGIN
    ALTER TABLE [Projects] ADD [EncryptionKey] NVARCHAR(500) NULL;
    PRINT 'Added EncryptionKey column to Projects';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'Projects') AND name = 'EncryptionAlgorithm')
BEGIN
    ALTER TABLE [Projects] ADD [EncryptionAlgorithm] NVARCHAR(100) NULL DEFAULT 'AES-256';
    PRINT 'Added EncryptionAlgorithm column to Projects';
END
GO

-- =============================================
-- CampaignApiConfigs Table - Add Encryption columns for delivery
-- =============================================

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'CampaignApiConfigs') AND name = 'EnableDeliveryEncryption')
BEGIN
    ALTER TABLE [CampaignApiConfigs] ADD [EnableDeliveryEncryption] BIT NOT NULL DEFAULT 0;
    PRINT 'Added EnableDeliveryEncryption column to CampaignApiConfigs';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'CampaignApiConfigs') AND name = 'EncryptedFields')
BEGIN
    ALTER TABLE [CampaignApiConfigs] ADD [EncryptedFields] NVARCHAR(2000) NULL;
    PRINT 'Added EncryptedFields column to CampaignApiConfigs';
END
GO

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'CampaignApiConfigs') AND name = 'EncryptEntirePayload')
BEGIN
    ALTER TABLE [CampaignApiConfigs] ADD [EncryptEntirePayload] BIT NOT NULL DEFAULT 0;
    PRINT 'Added EncryptEntirePayload column to CampaignApiConfigs';
END
GO

PRINT 'Migration completed successfully!';
