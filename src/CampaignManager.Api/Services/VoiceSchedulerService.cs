using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using CampaignManager.Data.Repositories;
using CampaignManager.Shared.Models;

namespace CampaignManager.Api.Services;

public class VoiceSchedulerService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<VoiceSchedulerService> _logger;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly TimeSpan _pollingInterval = TimeSpan.FromSeconds(30);

    public VoiceSchedulerService(IServiceProvider serviceProvider, ILogger<VoiceSchedulerService> logger,
        IHttpClientFactory httpClientFactory)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _httpClientFactory = httpClientFactory;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Voice Scheduler Service started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessVoiceQueueAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing voice queue");
            }

            await Task.Delay(_pollingInterval, stoppingToken);
        }

        _logger.LogInformation("Voice Scheduler Service stopped.");
    }

    private async Task ProcessVoiceQueueAsync(CancellationToken stoppingToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        // Get all active campaigns with voice/call channel
        var campaigns = await unitOfWork.Repository<Campaign>()
            .FindAsync(c => c.Status == CampaignStatus.Active && 
                           c.IsSchedulerEnabled &&
                           (c.Channels & ChannelType.Call) == ChannelType.Call);

        foreach (var campaign in campaigns)
        {
            if (stoppingToken.IsCancellationRequested) break;

            try
            {
                await ProcessCampaignCallsAsync(unitOfWork, campaign, stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing calls for campaign {CampaignId}", campaign.Id);
            }
        }
    }

    private async Task ProcessCampaignCallsAsync(IUnitOfWork unitOfWork, Campaign campaign, CancellationToken stoppingToken)
    {
        // Get API config for this campaign
        var apiConfig = await unitOfWork.Repository<CampaignApiConfig>()
            .FirstOrDefaultAsync(c => c.CampaignId == campaign.Id);

        if (apiConfig == null || string.IsNullOrEmpty(apiConfig.WebExApiEndpoint))
        {
            _logger.LogWarning("Campaign {CampaignId} has no WebEx API endpoint configured", campaign.Id);
            return;
        }

        // Get strategy for retry limits
        var strategy = await unitOfWork.Repository<CampaignStrategy>()
            .FirstOrDefaultAsync(s => s.CampaignId == campaign.Id);

        int maxAttempts = strategy?.MaxCallAttempts ?? 3;
        
        // Check journey sequencing - should voice be triggered?
        var shouldProcessVoice = true;
        var channelSequence = strategy?.ChannelSequence ?? "Both";
        var delayAfterUpload = strategy?.DelayAfterUploadMinutes ?? 0;
        var delayBetweenChannels = strategy?.DelayBetweenChannelsMinutes ?? 0;
        
        // If EmailFirst, voice should wait for delayBetweenChannels after email
        // For now, we apply the delay after upload for voice as well
        if (channelSequence == "EmailFirst" && delayBetweenChannels > 0)
        {
            // Voice will only trigger for leads that have email sent and waited for delayBetweenChannels
            delayAfterUpload += delayBetweenChannels;
        }

        // Get leads pending call (not yet called or failed with retries remaining)
        var cutoffTime = DateTime.UtcNow.AddMinutes(-delayAfterUpload);
        
        var pendingLeads = await unitOfWork.Repository<CampaignLead>()
            .FindAsync(l => l.CampaignId == campaign.Id &&
                           l.CallStatus == LeadCallStatus.Pending &&
                           l.CallAttempts < maxAttempts &&
                           l.CreatedAt <= cutoffTime);

        var leadsList = pendingLeads.Take(10).ToList(); // Process 10 at a time for calls

        if (!leadsList.Any())
        {
            return;
        }

        // Get DNC entries for this campaign and tenant
        var dncEntries = await unitOfWork.Repository<DncEntry>()
            .FindAsync(d => d.ProjectId == campaign.ProjectId && 
                           (d.CampaignId == null || d.CampaignId == campaign.Id));
        var dncSet = new HashSet<string>(dncEntries.Select(d => d.Value?.ToLowerInvariant() ?? ""), StringComparer.OrdinalIgnoreCase);

        _logger.LogInformation("Processing {Count} calls for campaign {CampaignId}", leadsList.Count, campaign.Id);

        // Get campaign fields for parameter mapping
        var fields = await unitOfWork.Repository<CampaignField>()
            .FindAsync(f => f.CampaignId == campaign.Id);
        var fieldList = fields.ToList();

        foreach (var lead in leadsList)
        {
            if (stoppingToken.IsCancellationRequested) break;

            try
            {
                // Check if lead is in DNC list
                var leadData = new Dictionary<string, string>();
                if (!string.IsNullOrEmpty(lead.Data))
                {
                    try
                    {
                        leadData = JsonSerializer.Deserialize<Dictionary<string, string>>(lead.Data) 
                            ?? new Dictionary<string, string>();
                    }
                    catch { }
                }

                // Get phone from lead data
                string? phoneNumber = null;
                var voiceField = fieldList.FirstOrDefault(f => f.UseForVoice);
                if (voiceField != null && leadData.TryGetValue(voiceField.FieldName, out var phone))
                {
                    phoneNumber = phone;
                }
                else
                {
                    var phoneKeys = new[] { "phone", "Phone", "PhoneNumber", "phone_number", "mobile", "Mobile" };
                    foreach (var key in phoneKeys)
                    {
                        if (leadData.TryGetValue(key, out var p) && !string.IsNullOrEmpty(p))
                        {
                            phoneNumber = p;
                            break;
                        }
                    }
                }

                // Check if phone is in DNC list
                if (!string.IsNullOrEmpty(phoneNumber) && dncSet.Contains(phoneNumber.ToLowerInvariant()))
                {
                    lead.CallStatus = LeadCallStatus.DNC;
                    lead.DispositionNotes = "Marked as DNC - phone number in Do Not Call list";
                    unitOfWork.Repository<CampaignLead>().Update(lead);
                    await unitOfWork.SaveChangesAsync();
                    
                    // Log DNC skip
                    var log = new SchedulerLog
                    {
                        Id = Guid.NewGuid(),
                        CampaignId = lead.CampaignId,
                        LogType = SchedulerLogType.Other,
                        Channel = "Voice",
                        Status = "Skipped",
                        Message = $"Lead {lead.Id.ToString().Substring(0,8)}... skipped - phone number {phoneNumber} is in DNC list",
                        CreatedAt = DateTime.UtcNow
                    };
                    await unitOfWork.Repository<SchedulerLog>().AddAsync(log);
                    await unitOfWork.SaveChangesAsync();
                    
                    _logger.LogInformation("Lead {LeadId} skipped - DNC", lead.Id);
                    continue;
                }

                var success = await TriggerCallAsync(unitOfWork, apiConfig, lead, fieldList);

                lead.CallAttempts++;
                lead.LastCallAttemptAt = DateTime.UtcNow;

                if (success)
                {
                    lead.CallStatus = LeadCallStatus.Dialed;
                    _logger.LogInformation("Call triggered successfully for lead {LeadId}", lead.Id);
                }
                else
                {
                    if (lead.CallAttempts >= maxAttempts)
                    {
                        lead.CallStatus = LeadCallStatus.Failed;
                    }
                    _logger.LogWarning("Call trigger failed for lead {LeadId}, attempt {Attempt}/{MaxAttempts}", 
                        lead.Id, lead.CallAttempts, maxAttempts);
                }

                unitOfWork.Repository<CampaignLead>().Update(lead);
                await unitOfWork.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Exception triggering call for lead {LeadId}", lead.Id);
                lead.CallAttempts++;
                lead.LastCallAttemptAt = DateTime.UtcNow;
                if (lead.CallAttempts >= maxAttempts)
                {
                    lead.CallStatus = LeadCallStatus.Failed;
                }
                unitOfWork.Repository<CampaignLead>().Update(lead);
                await unitOfWork.SaveChangesAsync();
            }

            // Delay between calls to manage pacing
            await Task.Delay(1000, stoppingToken);
        }

        // Update campaign last processed time
        campaign.LastProcessedAt = DateTime.UtcNow;
        unitOfWork.Repository<Campaign>().Update(campaign);
        await unitOfWork.SaveChangesAsync();
    }

    private async Task<bool> TriggerCallAsync(IUnitOfWork unitOfWork, CampaignApiConfig config, CampaignLead lead, List<CampaignField> fields)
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

        // Find phone number from field marked as UseForVoice
        string? phoneNumber = null;
        var voiceField = fields.FirstOrDefault(f => f.UseForVoice);
        if (voiceField != null && leadData.TryGetValue(voiceField.FieldName, out var phone))
        {
            phoneNumber = phone;
        }
        else
        {
            // Fallback: try common phone field names
            var phoneKeys = new[] { "phone", "Phone", "PhoneNumber", "phone_number", "mobile", "Mobile", "tel", "telephone" };
            foreach (var key in phoneKeys)
            {
                if (leadData.TryGetValue(key, out var p) && !string.IsNullOrEmpty(p))
                {
                    phoneNumber = p;
                    break;
                }
            }
        }

        // Build request body from VoiceRequestTemplate
        string requestJson;
        if (!string.IsNullOrEmpty(config.VoiceRequestTemplate))
        {
            requestJson = config.VoiceRequestTemplate;
            // Replace field placeholders
            foreach (var kvp in leadData)
            {
                requestJson = requestJson.Replace("{{" + kvp.Key + "}}", kvp.Value ?? "");
            }
            // Replace special placeholders
            requestJson = requestJson.Replace("{{LeadId}}", lead.Id.ToString());
            requestJson = requestJson.Replace("{{Phone}}", phoneNumber ?? "");
        }
        else
        {
            // Fallback to old ParameterMappings format
            var requestBody = new Dictionary<string, object>();
            if (!string.IsNullOrEmpty(config.ParameterMappings))
            {
                try
                {
                    var mappings = JsonSerializer.Deserialize<Dictionary<string, string>>(config.ParameterMappings)
                        ?? new Dictionary<string, string>();
                    foreach (var mapping in mappings)
                    {
                        var value = SubstituteFields(mapping.Value, leadData);
                        requestBody[mapping.Key] = value;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Error parsing parameter mappings for campaign");
                }
            }
            requestBody["lead_id"] = lead.Id.ToString();
            requestBody["campaign_id"] = lead.CampaignId.ToString();
            requestJson = JsonSerializer.Serialize(requestBody);
        }

        // Make the API call
        var client = _httpClientFactory.CreateClient();

        // Set auth token if provided
        if (!string.IsNullOrEmpty(config.WebExAuthToken))
        {
            client.DefaultRequestHeaders.Authorization = 
                new AuthenticationHeaderValue("Bearer", config.WebExAuthToken);
        }

        // Add custom headers if provided
        if (!string.IsNullOrEmpty(config.VoiceHeaders))
        {
            try
            {
                var headers = JsonSerializer.Deserialize<Dictionary<string, string>>(config.VoiceHeaders);
                if (headers != null)
                {
                    foreach (var h in headers)
                    {
                        client.DefaultRequestHeaders.TryAddWithoutValidation(h.Key, h.Value);
                    }
                }
            }
            catch { /* ignore invalid headers */ }
        }

        var content = new StringContent(requestJson, Encoding.UTF8, "application/json");
        var httpMethod = (config.VoiceHttpMethod ?? "POST").ToUpperInvariant();

        try
        {
            HttpResponseMessage response;
            if (httpMethod == "PUT")
                response = await client.PutAsync(config.WebExApiEndpoint, content);
            else if (httpMethod == "PATCH")
                response = await client.PatchAsync(config.WebExApiEndpoint, content);
            else
                response = await client.PostAsync(config.WebExApiEndpoint, content);
            
            var responseContent = await response.Content.ReadAsStringAsync();
            
            // Log to SchedulerLogs
            var log = new SchedulerLog
            {
                Id = Guid.NewGuid(),
                CampaignId = lead.CampaignId,
                LogType = response.IsSuccessStatusCode ? SchedulerLogType.CallInitiated : SchedulerLogType.CallFailed,
                Channel = "Voice",
                Status = response.IsSuccessStatusCode ? "Success" : "Failed",
                Message = $"Lead: {lead.Id.ToString().Substring(0,8)}...\n\nREQUEST:\n{requestJson}\n\nRESPONSE (HTTP {(int)response.StatusCode}):\n{responseContent}",
                CreatedAt = DateTime.UtcNow
            };
            await unitOfWork.Repository<SchedulerLog>().AddAsync(log);
            await unitOfWork.SaveChangesAsync();

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("Voice API call successful for lead {LeadId}", lead.Id);
                return true;
            }
            else
            {
                _logger.LogWarning("Voice API call failed with status {StatusCode}: {Response}", 
                    response.StatusCode, responseContent);
                return false;
            }
        }
        catch (Exception ex)
        {
            // Log error
            var log = new SchedulerLog
            {
                Id = Guid.NewGuid(),
                CampaignId = lead.CampaignId,
                LogType = SchedulerLogType.CallFailed,
                Channel = "Voice",
                Status = "Failed",
                Message = $"Lead: {lead.Id.ToString().Substring(0,8)}...\n\nREQUEST:\n{requestJson}\n\nERROR:\n{ex.Message}",
                CreatedAt = DateTime.UtcNow
            };
            await unitOfWork.Repository<SchedulerLog>().AddAsync(log);
            await unitOfWork.SaveChangesAsync();

            _logger.LogError(ex, "Exception calling Voice API for lead {LeadId}", lead.Id);
            return false;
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
