-- Add sample campaign dispositions to Demo Email Campaign
-- Run this script to add dispositions without restarting the API

DECLARE @CampaignId UNIQUEIDENTIFIER = '00000000-0000-0000-0000-000000000030';

-- Check if the campaign exists
IF EXISTS (SELECT 1 FROM Campaigns WHERE Id = @CampaignId)
BEGIN
    -- Delete existing dispositions for this campaign (optional - comment out to keep existing)
    -- DELETE FROM CampaignDispositions WHERE CampaignId = @CampaignId;

    -- Insert primary dispositions
    IF NOT EXISTS (SELECT 1 FROM CampaignDispositions WHERE CampaignId = @CampaignId AND Code = 'QUALIFIED')
    BEGIN
        INSERT INTO CampaignDispositions (Id, CampaignId, Code, Name, IsQualified, RequiresCallback, ClosesLead, DisplayOrder, IsActive, CreatedAt)
        VALUES 
            ('00000000-0000-0000-0000-000000000060', @CampaignId, 'QUALIFIED', 'Qualified Lead', 1, 0, 1, 1, 1, GETUTCDATE()),
            ('00000000-0000-0000-0000-000000000061', @CampaignId, 'NOT_INTERESTED', 'Not Interested', 0, 0, 1, 2, 1, GETUTCDATE()),
            ('00000000-0000-0000-0000-000000000062', @CampaignId, 'CALLBACK', 'Callback Required', 0, 1, 0, 3, 1, GETUTCDATE()),
            ('00000000-0000-0000-0000-000000000063', @CampaignId, 'NO_ANSWER', 'No Answer', 0, 1, 0, 4, 1, GETUTCDATE()),
            ('00000000-0000-0000-0000-000000000064', @CampaignId, 'BUSY', 'Line Busy', 0, 1, 0, 5, 1, GETUTCDATE()),
            ('00000000-0000-0000-0000-000000000065', @CampaignId, 'WRONG_NUMBER', 'Wrong Number', 0, 0, 1, 6, 1, GETUTCDATE());
        
        -- Insert sub-dispositions for Qualified
        INSERT INTO CampaignDispositions (Id, CampaignId, ParentId, Code, Name, IsQualified, RequiresCallback, ClosesLead, DisplayOrder, IsActive, CreatedAt)
        VALUES 
            ('00000000-0000-0000-0000-000000000066', @CampaignId, '00000000-0000-0000-0000-000000000060', 'QUAL_HOT', 'Hot Lead - Ready to Buy', 1, 0, 1, 1, 1, GETUTCDATE()),
            ('00000000-0000-0000-0000-000000000067', @CampaignId, '00000000-0000-0000-0000-000000000060', 'QUAL_WARM', 'Warm Lead - Interested', 1, 0, 1, 2, 1, GETUTCDATE()),
            ('00000000-0000-0000-0000-000000000068', @CampaignId, '00000000-0000-0000-0000-000000000060', 'QUAL_COLD', 'Cold Lead - Future Prospect', 1, 1, 0, 3, 1, GETUTCDATE());
        
        PRINT 'Sample dispositions added successfully!';
    END
    ELSE
    BEGIN
        PRINT 'Dispositions already exist for this campaign.';
    END
END
ELSE
BEGIN
    PRINT 'Campaign not found. Make sure the Demo Email Campaign exists.';
END

-- Add sample email templates
IF NOT EXISTS (SELECT 1 FROM EmailTemplates WHERE CampaignId = @CampaignId AND Name = 'Welcome Email')
BEGIN
    INSERT INTO EmailTemplates (Id, CampaignId, Name, Subject, Body, IsDefault, IsActive, CreatedAt)
    VALUES 
        ('00000000-0000-0000-0000-000000000070', @CampaignId, 'Welcome Email', 'Welcome {{firstName}}!', '<h1>Welcome {{firstName}} {{lastName}}!</h1><p>Thank you for your interest. We will be in touch soon.</p>', 1, 1, GETUTCDATE()),
        ('00000000-0000-0000-0000-000000000071', @CampaignId, 'Follow-up Email', 'Following up - {{firstName}}', '<h1>Hi {{firstName}},</h1><p>Just following up on our conversation. Please let us know if you have any questions.</p>', 0, 1, GETUTCDATE()),
        ('00000000-0000-0000-0000-000000000072', @CampaignId, 'Thank You Email', 'Thank you for your time, {{firstName}}!', '<h1>Thank You!</h1><p>Dear {{firstName}},</p><p>We appreciate you taking the time to speak with us. If you need anything, don''t hesitate to reach out.</p>', 0, 1, GETUTCDATE());
    
    PRINT 'Sample email templates added successfully!';
END

-- Add a sample script
UPDATE Campaigns 
SET Script = 'Hello, my name is {{AgentName}} calling from Demo Company.

Am I speaking with {{firstName}} {{lastName}}?

[If Yes]
Great! I''m calling because we noticed your recent interest in our services. I''d like to understand your needs better.

1. What challenges are you currently facing?
2. What solutions have you tried before?
3. What is your timeline for making a decision?

[If interested]
Excellent! I can schedule a follow-up call with our specialist. What time works best for you?

[If Not Interested]
I understand. May I ask what the main reason is? (Listen and acknowledge)
Would it be okay if I followed up in a few months?

[Closing]
Thank you for your time, {{firstName}}. Have a great day!'
WHERE Id = @CampaignId AND (Script IS NULL OR Script = '');

PRINT 'Sample script added successfully!';
