using System.Text.Json;
using CampaignManager.Data.Repositories;
using CampaignManager.Shared.Models;
using SendGrid;
using SendGrid.Helpers.Mail;

namespace CampaignManager.Api.Services;

public class EmailSchedulerService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<EmailSchedulerService> _logger;
    private readonly TimeSpan _pollingInterval = TimeSpan.FromSeconds(30);

    public EmailSchedulerService(IServiceProvider serviceProvider, ILogger<EmailSchedulerService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Email Scheduler Service started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessEmailQueueAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing email queue");
            }

            await Task.Delay(_pollingInterval, stoppingToken);
        }

        _logger.LogInformation("Email Scheduler Service stopped.");
    }

    private async Task ProcessEmailQueueAsync(CancellationToken stoppingToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        // Get all active campaigns with email channel
        var campaigns = await unitOfWork.Repository<Campaign>()
            .FindAsync(c => c.Status == CampaignStatus.Active && 
                           c.IsSchedulerEnabled &&
                           (c.Channels & ChannelType.Email) == ChannelType.Email);

        foreach (var campaign in campaigns)
        {
            if (stoppingToken.IsCancellationRequested) break;

            try
            {
                await ProcessCampaignEmailsAsync(unitOfWork, campaign, stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing emails for campaign {CampaignId}", campaign.Id);
                
                // Log error to SchedulerLogs
                try
                {
                    var errorLog = new SchedulerLog
                    {
                        CampaignId = campaign.Id,
                        LogType = SchedulerLogType.Error,
                        Channel = "Email",
                        Status = "Error",
                        Message = "Error processing campaign emails",
                        Details = ex.Message
                    };
                    await unitOfWork.Repository<SchedulerLog>().AddAsync(errorLog);
                    await unitOfWork.SaveChangesAsync();
                }
                catch { }
            }
        }
    }

    private async Task ProcessCampaignEmailsAsync(IUnitOfWork unitOfWork, Campaign campaign, CancellationToken stoppingToken)
    {
        // Get API config for this campaign
        var apiConfig = await unitOfWork.Repository<CampaignApiConfig>()
            .FirstOrDefaultAsync(c => c.CampaignId == campaign.Id);

        if (apiConfig == null || string.IsNullOrEmpty(apiConfig.SendGridApiKey))
        {
            _logger.LogWarning("Campaign {CampaignId} has no SendGrid API key configured", campaign.Id);
            return;
        }

        // Get strategy for retry limits
        var strategy = await unitOfWork.Repository<CampaignStrategy>()
            .FirstOrDefaultAsync(s => s.CampaignId == campaign.Id);

        int maxAttempts = strategy?.MaxEmailAttempts ?? 3;
        
        // Check journey sequencing - should email be triggered?
        var shouldProcessEmail = true;
        if (strategy != null)
        {
            var channelSequence = strategy.ChannelSequence ?? "Both";
            var delayAfterUpload = strategy.DelayAfterUploadMinutes;
            var delayBetweenChannels = strategy.DelayBetweenChannelsMinutes;
            
            // If VoiceFirst, don't process email until voice has been triggered
            if (channelSequence == "VoiceFirst")
            {
                // Check if leads have been processed by voice first
                // Email should wait for delayBetweenChannels after voice
                shouldProcessEmail = true; // For now, always process - proper sequencing requires lead-level tracking
            }
        }
        
        if (!shouldProcessEmail) return;

        // Get leads pending email (not yet sent or failed with retries remaining)
        // Also apply delay after upload filter
        var delayMinutes = strategy?.DelayAfterUploadMinutes ?? 0;
        var cutoffTime = DateTime.UtcNow.AddMinutes(-delayMinutes);
        
        var pendingLeads = await unitOfWork.Repository<CampaignLead>()
            .FindAsync(l => l.CampaignId == campaign.Id &&
                           l.EmailStatus == LeadEmailStatus.Pending &&
                           l.EmailAttempts < maxAttempts &&
                           l.CreatedAt <= cutoffTime); // Only process leads older than delay

        var leadsList = pendingLeads.Take(50).ToList(); // Process 50 at a time

        if (!leadsList.Any())
        {
            return;
        }

        _logger.LogInformation("Processing {Count} emails for campaign {CampaignId}", leadsList.Count, campaign.Id);

        // Get DNC entries for this campaign and tenant
        var dncEntries = await unitOfWork.Repository<DncEntry>()
            .FindAsync(d => d.ProjectId == campaign.ProjectId && 
                           (d.CampaignId == null || d.CampaignId == campaign.Id));
        var dncSet = new HashSet<string>(dncEntries.Select(d => d.Value?.ToLowerInvariant() ?? ""), StringComparer.OrdinalIgnoreCase);

        // Get campaign fields for template substitution
        var fields = await unitOfWork.Repository<CampaignField>()
            .FindAsync(f => f.CampaignId == campaign.Id);
        var fieldList = fields.ToList();
        
        // Log field info for debugging
        var emailFields = fieldList.Where(f => f.UseForEmail).Select(f => f.FieldName).ToList();
        _logger.LogInformation("Campaign {CampaignId} has {FieldCount} fields, {EmailFieldCount} marked for email: [{EmailFields}]", 
            campaign.Id, fieldList.Count, emailFields.Count, string.Join(", ", emailFields));

        var client = new SendGridClient(apiConfig.SendGridApiKey);

        foreach (var lead in leadsList)
        {
            if (stoppingToken.IsCancellationRequested) break;

            try
            {
                // Parse lead data to get email address for DNC check
                string? leadEmail = null;
                if (!string.IsNullOrEmpty(lead.Data))
                {
                    try
                    {
                        var leadData = JsonSerializer.Deserialize<Dictionary<string, string>>(lead.Data);
                        if (leadData != null)
                        {
                            foreach (var field in fieldList.Where(f => f.FieldType == FieldType.Email || f.UseForEmail))
                            {
                                if (leadData.TryGetValue(field.FieldName, out var email) && !string.IsNullOrEmpty(email))
                                {
                                    leadEmail = email;
                                    break;
                                }
                            }
                        }
                    }
                    catch { }
                }

                // Check if email is in DNC list
                if (!string.IsNullOrEmpty(leadEmail) && dncSet.Contains(leadEmail.ToLowerInvariant()))
                {
                    lead.EmailStatus = LeadEmailStatus.Failed;
                    lead.DispositionNotes = "Marked as DNC - email address in Do Not Contact list";
                    unitOfWork.Repository<CampaignLead>().Update(lead);
                    await unitOfWork.SaveChangesAsync();
                    
                    // Log DNC skip
                    var dncLog = new SchedulerLog
                    {
                        Id = Guid.NewGuid(),
                        CampaignId = lead.CampaignId,
                        LeadId = lead.Id,
                        LogType = SchedulerLogType.Other,
                        Channel = "Email",
                        Status = "Skipped",
                        Message = $"Lead {lead.Id.ToString().Substring(0,8)}... skipped - email {leadEmail} is in DNC list",
                        CreatedAt = DateTime.UtcNow
                    };
                    await unitOfWork.Repository<SchedulerLog>().AddAsync(dncLog);
                    await unitOfWork.SaveChangesAsync();
                    
                    _logger.LogInformation("Lead {LeadId} skipped - DNC (email)", lead.Id);
                    continue;
                }

                var (success, errorMessage) = await SendEmailAsync(client, apiConfig, lead, fieldList);

                lead.EmailAttempts++;
                lead.LastEmailAttemptAt = DateTime.UtcNow;

                if (success)
                {
                    lead.EmailStatus = LeadEmailStatus.Sent;
                    lead.EmailSentAt = DateTime.UtcNow;
                    _logger.LogInformation("Email sent successfully for lead {LeadId}", lead.Id);
                    
                    // Get recipient email for logging
                    string? recipientEmail = null;
                    if (!string.IsNullOrEmpty(lead.Data))
                    {
                        try
                        {
                            var data = JsonSerializer.Deserialize<Dictionary<string, string>>(lead.Data);
                            if (data != null)
                            {
                                foreach (var field in fieldList.Where(f => f.FieldType == FieldType.Email))
                                {
                                    if (data.TryGetValue(field.FieldName, out var email))
                                    {
                                        recipientEmail = email;
                                        break;
                                    }
                                }
                            }
                        }
                        catch { }
                    }
                    
                    // Log success with recipient info
                    var successLog = new SchedulerLog
                    {
                        CampaignId = campaign.Id,
                        LeadId = lead.Id,
                        LogType = SchedulerLogType.EmailSent,
                        Channel = "Email",
                        Status = "Success",
                        Message = "Email sent successfully",
                        Details = $"Sent to: {recipientEmail ?? "unknown"}"
                    };
                    await unitOfWork.Repository<SchedulerLog>().AddAsync(successLog);
                }
                else
                {
                    if (lead.EmailAttempts >= maxAttempts)
                    {
                        lead.EmailStatus = LeadEmailStatus.Failed;
                    }
                    _logger.LogWarning("Email failed for lead {LeadId}, attempt {Attempt}/{MaxAttempts}: {Error}", 
                        lead.Id, lead.EmailAttempts, maxAttempts, errorMessage);
                    
                    // Log failure with detailed error
                    var failLog = new SchedulerLog
                    {
                        CampaignId = campaign.Id,
                        LeadId = lead.Id,
                        LogType = SchedulerLogType.EmailFailed,
                        Channel = "Email",
                        Status = "Failed",
                        Message = $"Email failed, attempt {lead.EmailAttempts}/{maxAttempts}",
                        Details = errorMessage
                    };
                    await unitOfWork.Repository<SchedulerLog>().AddAsync(failLog);
                }

                unitOfWork.Repository<CampaignLead>().Update(lead);
                await unitOfWork.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Exception sending email for lead {LeadId}", lead.Id);
                lead.EmailAttempts++;
                lead.LastEmailAttemptAt = DateTime.UtcNow;
                if (lead.EmailAttempts >= maxAttempts)
                {
                    lead.EmailStatus = LeadEmailStatus.Failed;
                }
                unitOfWork.Repository<CampaignLead>().Update(lead);
                
                // Log exception
                var exLog = new SchedulerLog
                {
                    CampaignId = campaign.Id,
                    LeadId = lead.Id,
                    LogType = SchedulerLogType.EmailFailed,
                    Channel = "Email",
                    Status = "Error",
                    Message = "Exception sending email",
                    Details = ex.Message
                };
                await unitOfWork.Repository<SchedulerLog>().AddAsync(exLog);
                await unitOfWork.SaveChangesAsync();
            }

            // Small delay between emails to avoid rate limiting
            await Task.Delay(100, stoppingToken);
        }

        // Update campaign last processed time
        campaign.LastProcessedAt = DateTime.UtcNow;
        unitOfWork.Repository<Campaign>().Update(campaign);
        await unitOfWork.SaveChangesAsync();
    }

    private async Task<(bool Success, string? ErrorMessage)> SendEmailAsync(SendGridClient client, CampaignApiConfig config, 
        CampaignLead lead, List<CampaignField> fields)
    {
        // Parse lead data
        var leadData = new Dictionary<string, string>();
        if (!string.IsNullOrEmpty(lead.Data))
        {
            try
            {
                leadData = JsonSerializer.Deserialize<Dictionary<string, string>>(lead.Data) 
                    ?? new Dictionary<string, string>();
            }
            catch
            {
                leadData = new Dictionary<string, string>();
            }
        }
        
        // Debug log for lead data
        _logger.LogDebug("Lead {LeadId} data keys: [{Keys}]", lead.Id, string.Join(", ", leadData.Keys));

        // Get email address from lead data
        // First try to find field marked with UseForEmail
        string? toEmail = null;
        var emailFieldsForLead = fields.Where(f => f.UseForEmail).ToList();
        _logger.LogDebug("Looking for email in {Count} fields marked UseForEmail", emailFieldsForLead.Count);
        
        foreach (var field in emailFieldsForLead)
        {
            if (leadData.TryGetValue(field.FieldName, out var email) && !string.IsNullOrEmpty(email))
            {
                toEmail = email?.Trim();
                break;
            }
        }
        
        // If not found, try to find email field by FieldType.Email
        if (string.IsNullOrEmpty(toEmail))
        {
            foreach (var field in fields.Where(f => f.FieldType == FieldType.Email))
            {
                if (leadData.TryGetValue(field.FieldName, out var email) && !string.IsNullOrEmpty(email))
                {
                    toEmail = email?.Trim();
                    break;
                }
            }
        }

        // If not found, try common email field names (case-insensitive)
        if (string.IsNullOrEmpty(toEmail))
        {
            var commonEmailFieldNames = new[] { "email", "Email", "EMAIL", "e-mail", "E-mail", "emailaddress", "EmailAddress", "email_address" };
            foreach (var fieldName in commonEmailFieldNames)
            {
                if (leadData.TryGetValue(fieldName, out var email) && !string.IsNullOrEmpty(email))
                {
                    toEmail = email?.Trim();
                    break;
                }
            }
        }

        // If still not found, look for any key containing "email" (case-insensitive)
        if (string.IsNullOrEmpty(toEmail))
        {
            foreach (var kvp in leadData)
            {
                if (kvp.Key.Contains("email", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(kvp.Value))
                {
                    toEmail = kvp.Value?.Trim();
                    break;
                }
            }
        }

        if (string.IsNullOrEmpty(toEmail))
        {
            var availableFields = string.Join(", ", leadData.Keys);
            _logger.LogWarning("No email address found for lead {LeadId}. Available fields: {Fields}", lead.Id, availableFields);
            return (false, $"No email address found in lead data. Available fields: {availableFields}. Tip: Mark a field as 'Use for Email' in campaign design.");
        }

        // Validate email format
        if (!toEmail.Contains('@') || !toEmail.Contains('.'))
        {
            return (false, $"Invalid email format: '{toEmail}'");
        }

        // Prepare email content
        var subject = SubstituteFields(config.EmailSubject ?? "Campaign Email", leadData);
        var htmlContent = SubstituteFields(config.EmailTemplateHtml ?? "<p>Hello!</p>", leadData);

        // Get recipient name if available
        string toName = "";
        if (leadData.TryGetValue("FirstName", out var firstName))
        {
            toName = firstName;
            if (leadData.TryGetValue("LastName", out var lastName))
            {
                toName += " " + lastName;
            }
        }

        // Check if from email is configured
        if (string.IsNullOrEmpty(config.SendGridFromEmail))
        {
            return (false, "SendGrid From Email not configured");
        }

        var from = new EmailAddress(config.SendGridFromEmail, config.SendGridFromName ?? "Campaign Manager");
        var to = new EmailAddress(toEmail, toName);

        var msg = MailHelper.CreateSingleEmail(from, to, subject, null, htmlContent);

        var response = await client.SendEmailAsync(msg);

        if (response.IsSuccessStatusCode)
        {
            return (true, null);
        }
        else
        {
            var body = await response.Body.ReadAsStringAsync();
            var errorMsg = $"SendGrid error: {response.StatusCode} - {body}";
            _logger.LogError("SendGrid API error for lead {LeadId}: {Error}", lead.Id, errorMsg);
            return (false, errorMsg);
        }
    }

    private string SubstituteFields(string template, Dictionary<string, string> data)
    {
        var result = template;
        foreach (var kvp in data)
        {
            result = result.Replace("{{" + kvp.Key + "}}", kvp.Value ?? "");
        }
        return result;
    }
}
