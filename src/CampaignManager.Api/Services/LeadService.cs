using System.Text.Json;
using CampaignManager.Data.Repositories;
using CampaignManager.Shared.DTOs;
using CampaignManager.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace CampaignManager.Api.Services;

public interface ILeadService
{
    Task<LeadDto?> GetByIdAsync(Guid id);
    Task<PagedResult<LeadDto>> GetLeadsAsync(Guid campaignId, LeadStatus? status, int page, int pageSize);
    Task<ApiResponse<LeadDto>> CreateLeadAsync(Guid campaignId, CreateLeadRequest request);
    Task<BulkLeadUploadResult> BulkUploadLeadsAsync(Guid campaignId, BulkLeadUploadRequest request);
    Task<ApiResponse<LeadDto>> UpdateLeadStatusAsync(Guid leadId, LeadStatus status);
    Task<ApiResponse<LeadDto>> DisposeLeadAsync(Guid leadId, Guid agentId, CreateDispositionRequest request);
    Task<CampaignStatsDto> GetCampaignStatsAsync(Guid campaignId);
    Task<QueueStatusDto> GetQueueStatusAsync(Guid campaignId);
    Task<ApiResponse<bool>> SendEmailToLeadAsync(Guid leadId, string templateId, Guid? agentId = null);
}

public class LeadService : ILeadService
{
    private readonly IUnitOfWork _unitOfWork;

    public LeadService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<LeadDto?> GetByIdAsync(Guid id)
    {
        var lead = await _unitOfWork.Repository<CampaignLead>()
            .Query()
            .Include(l => l.AssignedAgent)
            .Include(l => l.Disposition)
            .ThenInclude(d => d!.DisposedBy)
            .FirstOrDefaultAsync(l => l.Id == id);

        return lead != null ? MapToDto(lead) : null;
    }

    public async Task<PagedResult<LeadDto>> GetLeadsAsync(Guid campaignId, LeadStatus? status, int page, int pageSize)
    {
        var query = _unitOfWork.Repository<CampaignLead>()
            .Query()
            .Where(l => l.CampaignId == campaignId);

        if (status.HasValue)
        {
            query = query.Where(l => l.Status == status.Value);
        }

        var totalCount = await query.CountAsync();
        var leads = await query
            .Include(l => l.AssignedAgent)
            .Include(l => l.Disposition)
            .OrderByDescending(l => l.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResult<LeadDto>
        {
            Items = leads.Select(MapToDto).ToList(),
            TotalCount = totalCount,
            PageNumber = page,
            PageSize = pageSize
        };
    }

    public async Task<ApiResponse<LeadDto>> CreateLeadAsync(Guid campaignId, CreateLeadRequest request)
    {
        // Convert JsonElement to proper dictionary
        var normalizedData = ConvertJsonElementToDict(request.Data);
        
        var lead = new CampaignLead
        {
            CampaignId = campaignId,
            Data = JsonSerializer.Serialize(normalizedData),
            Status = LeadStatus.Queued,
            EmailStatus = LeadEmailStatus.Pending,
            CallStatus = LeadCallStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        await _unitOfWork.Repository<CampaignLead>().AddAsync(lead);
        await _unitOfWork.SaveChangesAsync();

        return ApiResponse<LeadDto>.SuccessResponse(MapToDto(lead));
    }

    public async Task<BulkLeadUploadResult> BulkUploadLeadsAsync(Guid campaignId, BulkLeadUploadRequest request)
    {
        var result = new BulkLeadUploadResult
        {
            TotalCount = request.Leads.Count
        };

        var leads = new List<CampaignLead>();

        foreach (var leadData in request.Leads)
        {
            try
            {
                // Convert JsonElement to proper dictionary
                var normalizedData = ConvertJsonElementToDict(leadData);

                var lead = new CampaignLead
                {
                    CampaignId = campaignId,
                    Data = JsonSerializer.Serialize(normalizedData),
                    Status = LeadStatus.Queued,
                    EmailStatus = LeadEmailStatus.Pending,
                    CallStatus = LeadCallStatus.Pending,
                    CreatedAt = DateTime.UtcNow
                };

                leads.Add(lead);
                result.SuccessCount++;
            }
            catch (Exception ex)
            {
                result.FailedCount++;
                result.Errors.Add($"Error processing lead: {ex.Message}");
            }
        }

        await _unitOfWork.Repository<CampaignLead>().AddRangeAsync(leads);
        await _unitOfWork.SaveChangesAsync();

        return result;
    }

    private static Dictionary<string, object?> ConvertJsonElementToDict(JsonElement element)
    {
        var dict = new Dictionary<string, object?>();
        
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                dict[property.Name] = ConvertJsonElement(property.Value);
            }
        }
        
        return dict;
    }

    private static object? ConvertJsonElement(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.TryGetInt64(out var l) ? l : element.GetDouble(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null,
            JsonValueKind.Object => JsonSerializer.Deserialize<Dictionary<string, object?>>(element.GetRawText()),
            JsonValueKind.Array => JsonSerializer.Deserialize<List<object?>>(element.GetRawText()),
            _ => element.GetRawText()
        };
    }

    public async Task<ApiResponse<LeadDto>> UpdateLeadStatusAsync(Guid leadId, LeadStatus status)
    {
        var lead = await _unitOfWork.Repository<CampaignLead>().GetByIdAsync(leadId);
        if (lead == null)
        {
            return ApiResponse<LeadDto>.ErrorResponse("Lead not found");
        }

        lead.Status = status;
        lead.UpdatedAt = DateTime.UtcNow;

        _unitOfWork.Repository<CampaignLead>().Update(lead);
        await _unitOfWork.SaveChangesAsync();

        return ApiResponse<LeadDto>.SuccessResponse(MapToDto(lead));
    }

    public async Task<ApiResponse<LeadDto>> DisposeLeadAsync(Guid leadId, Guid agentId, CreateDispositionRequest request)
    {
        var lead = await _unitOfWork.Repository<CampaignLead>()
            .Query()
            .Include(l => l.Disposition)
            .FirstOrDefaultAsync(l => l.Id == leadId);

        if (lead == null)
        {
            return ApiResponse<LeadDto>.ErrorResponse("Lead not found");
        }

        // Create or update disposition
        if (lead.Disposition != null)
        {
            lead.Disposition.DispositionCode = request.DispositionCode;
            lead.Disposition.SubDispositionCode = request.SubDispositionCode;
            lead.Disposition.CallbackDateTime = request.CallbackDateTime;
            lead.Disposition.Comments = request.Comments;
            lead.Disposition.DisposedById = agentId;
        }
        else
        {
            var disposition = new LeadDisposition
            {
                LeadId = leadId,
                DispositionCode = request.DispositionCode,
                SubDispositionCode = request.SubDispositionCode,
                CallbackDateTime = request.CallbackDateTime,
                Comments = request.Comments,
                DisposedById = agentId,
                CreatedAt = DateTime.UtcNow
            };
            await _unitOfWork.Repository<LeadDisposition>().AddAsync(disposition);
        }

        lead.Status = LeadStatus.Disposed;
        lead.CallStatus = LeadCallStatus.Disposed;
        lead.UpdatedAt = DateTime.UtcNow;

        await _unitOfWork.SaveChangesAsync();

        return ApiResponse<LeadDto>.SuccessResponse(MapToDto(lead));
    }

    public async Task<CampaignStatsDto> GetCampaignStatsAsync(Guid campaignId)
    {
        var campaign = await _unitOfWork.Repository<Campaign>()
            .Query()
            .Include(c => c.Leads)
            .FirstOrDefaultAsync(c => c.Id == campaignId);

        if (campaign == null)
        {
            return new CampaignStatsDto { CampaignId = campaignId };
        }

        var leads = campaign.Leads ?? new List<CampaignLead>();

        return new CampaignStatsDto
        {
            CampaignId = campaign.Id,
            CampaignName = campaign.Name,
            TotalLeads = leads.Count,
            QueuedCount = leads.Count(l => l.Status == LeadStatus.Queued),
            InProgressCount = leads.Count(l => l.Status == LeadStatus.EmailPending || l.Status == LeadStatus.CallPending || l.Status == LeadStatus.Dialed || l.Status == LeadStatus.Connected),
            EmailPendingCount = leads.Count(l => l.EmailStatus == LeadEmailStatus.Pending),
            EmailSentCount = leads.Count(l => l.EmailStatus == LeadEmailStatus.Sent),
            EmailFailedCount = leads.Count(l => l.EmailStatus == LeadEmailStatus.Failed),
            CallPendingCount = leads.Count(l => l.CallStatus == LeadCallStatus.Pending),
            DialedCount = leads.Count(l => l.CallStatus == LeadCallStatus.Dialed || l.CallAttempts > 0),
            ConnectedCount = leads.Count(l => l.CallStatus == LeadCallStatus.Connected || l.CallStatus == LeadCallStatus.RightPartyContact),
            NoAnswerCount = leads.Count(l => l.CallStatus == LeadCallStatus.NoAnswer),
            RightPartyContactCount = leads.Count(l => l.CallStatus == LeadCallStatus.RightPartyContact),
            DisposedCount = leads.Count(l => l.Status == LeadStatus.Disposed),
            FailedCount = leads.Count(l => l.Status == LeadStatus.Failed)
        };
    }

    public async Task<QueueStatusDto> GetQueueStatusAsync(Guid campaignId)
    {
        var leads = await _unitOfWork.Repository<CampaignLead>()
            .Query()
            .Where(l => l.CampaignId == campaignId)
            .ToListAsync();

        var campaign = await _unitOfWork.Repository<Campaign>().GetByIdAsync(campaignId);

        return new QueueStatusDto
        {
            CampaignId = campaignId,
            EmailQueueCount = leads.Count(l => l.EmailStatus == LeadEmailStatus.Pending),
            VoiceQueueCount = leads.Count(l => l.CallStatus == LeadCallStatus.Pending),
            LastProcessedAt = campaign?.LastProcessedAt,
            NextScheduledAt = campaign?.IsSchedulerEnabled == true ? DateTime.UtcNow.AddSeconds(30) : null,
            LastUpdated = DateTime.UtcNow
        };
    }

    public async Task<ApiResponse<bool>> SendEmailToLeadAsync(Guid leadId, string templateId, Guid? agentId = null)
    {
        try
        {
            // Get the lead
            var lead = await _unitOfWork.Repository<CampaignLead>()
                .Query()
                .Include(l => l.Campaign)
                .ThenInclude(c => c!.Project)
                .FirstOrDefaultAsync(l => l.Id == leadId);

            if (lead == null)
            {
                return ApiResponse<bool>.ErrorResponse("Lead not found");
            }

            // Get the template
            if (!Guid.TryParse(templateId, out var templateGuid))
            {
                return ApiResponse<bool>.ErrorResponse("Invalid template ID");
            }

            var template = await _unitOfWork.Repository<EmailTemplate>().GetByIdAsync(templateGuid);
            if (template == null)
            {
                return ApiResponse<bool>.ErrorResponse("Template not found");
            }

            // Get agent information if provided
            string? agentName = null;
            if (agentId.HasValue)
            {
                var agent = await _unitOfWork.Repository<User>().GetByIdAsync(agentId.Value);
                if (agent != null)
                {
                    agentName = $"{agent.FirstName} {agent.LastName}".Trim();
                    if (string.IsNullOrEmpty(agentName))
                    {
                        agentName = agent.Email;
                    }
                }
            }

            // Parse lead data
            Dictionary<string, object?>? leadData = null;
            if (!string.IsNullOrEmpty(lead.Data))
            {
                try
                {
                    leadData = JsonSerializer.Deserialize<Dictionary<string, object?>>(lead.Data);
                }
                catch { }
            }

            // Get recipient email from lead data
            var recipientEmail = GetLeadEmail(leadData);
            if (string.IsNullOrEmpty(recipientEmail))
            {
                return ApiResponse<bool>.ErrorResponse("Lead does not have a valid email address");
            }

            // Replace placeholders in template
            var subject = ReplacePlaceholders(template.Subject ?? "", leadData, lead.Campaign?.Name, agentName);
            var body = ReplacePlaceholders(template.Body ?? "", leadData, lead.Campaign?.Name, agentName);

            // Get API config for SMTP/SendGrid settings
            var apiConfig = await _unitOfWork.Repository<CampaignApiConfig>()
                .FirstOrDefaultAsync(c => c.CampaignId == lead.CampaignId);

            if (apiConfig == null || string.IsNullOrEmpty(apiConfig.SendGridApiKey))
            {
                return ApiResponse<bool>.ErrorResponse("Email configuration not found for this campaign. Please configure SendGrid API key in Campaign Design.");
            }

            // Send email via SendGrid
            var (sendSuccess, sendError) = await SendEmailViaSendGridAsync(
                apiConfig.SendGridApiKey,
                apiConfig.SendGridFromEmail ?? "noreply@example.com",
                apiConfig.SendGridFromName ?? lead.Campaign?.Name ?? "Campaign Manager",
                recipientEmail,
                subject,
                body
            );

            if (sendSuccess)
            {
                // Update lead status
                lead.EmailStatus = LeadEmailStatus.Sent;
                lead.EmailAttempts++;
                lead.EmailSentAt = DateTime.UtcNow;
                lead.LastEmailAttemptAt = DateTime.UtcNow;
                
                // Add auto-disposition for email sent
                var autoDisposition = new LeadDisposition
                {
                    LeadId = leadId,
                    CampaignId = lead.CampaignId, // Required field - must be set
                    DispositionCode = "EMAIL_SENT",
                    SubDispositionCode = template.Name ?? templateId,
                    Comments = $"Email template '{template.Name}' sent automatically by system",
                    DisposedById = null, // System disposition, no specific user
                    CreatedAt = DateTime.UtcNow
                };
                await _unitOfWork.Repository<LeadDisposition>().AddAsync(autoDisposition);
                
                await _unitOfWork.SaveChangesAsync();

                return ApiResponse<bool>.SuccessResponse(true, "Email sent successfully");
            }
            else
            {
                lead.EmailAttempts++;
                lead.LastEmailAttemptAt = DateTime.UtcNow;
                await _unitOfWork.SaveChangesAsync();

                return ApiResponse<bool>.ErrorResponse(sendError ?? "Failed to send email. Check SendGrid configuration.");
            }
        }
        catch (Exception ex)
        {
            return ApiResponse<bool>.ErrorResponse($"Error sending email: {ex.Message}");
        }
    }

    private static string? GetLeadEmail(Dictionary<string, object?>? leadData)
    {
        if (leadData == null) return null;

        // Common email field names - check many variations
        var emailFields = new[] { 
            "Email", "email", "EmailAddress", "emailAddress", "EMAIL", "E-mail", "e-mail",
            "Email_Id", "email_id", "EmailId", "emailid", "email_address", "Email_Address",
            "CustomerEmail", "customer_email", "Contact_Email", "contact_email",
            "PrimaryEmail", "primary_email", "Work_Email", "work_email"
        };
        
        foreach (var field in emailFields)
        {
            if (leadData.TryGetValue(field, out var value) && value != null)
            {
                // Handle JsonElement from deserialization
                string? email = null;
                if (value is System.Text.Json.JsonElement jsonElement)
                {
                    email = jsonElement.GetString();
                }
                else
                {
                    email = value.ToString();
                }
                
                if (!string.IsNullOrEmpty(email) && email.Contains("@"))
                {
                    return email;
                }
            }
        }

        // If not found by specific field, search all fields for an email pattern
        foreach (var kvp in leadData)
        {
            if (kvp.Value == null) continue;
            
            string? valueStr = null;
            if (kvp.Value is System.Text.Json.JsonElement jsonElement)
            {
                valueStr = jsonElement.GetString();
            }
            else
            {
                valueStr = kvp.Value.ToString();
            }
            
            if (!string.IsNullOrEmpty(valueStr) && valueStr.Contains("@") && valueStr.Contains("."))
            {
                return valueStr;
            }
        }

        return null;
    }

    private static string ReplacePlaceholders(string text, Dictionary<string, object?>? leadData, string? campaignName, string? agentName)
    {
        if (string.IsNullOrEmpty(text)) return text;

        var result = text;

        // Replace lead data fields
        if (leadData != null)
        {
            foreach (var field in leadData)
            {
                var placeholder = "{{" + field.Key + "}}";
                var value = field.Value?.ToString() ?? "";
                result = result.Replace(placeholder, value, StringComparison.OrdinalIgnoreCase);
            }
        }

        // Replace system fields
        result = result.Replace("{{CompanyName}}", campaignName ?? "", StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{{Today}}", DateTime.Now.ToString("MMMM dd, yyyy"), StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{{CurrentDate}}", DateTime.Now.ToString("MMMM dd, yyyy"), StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{{CurrentTime}}", DateTime.Now.ToString("hh:mm tt"), StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{{DayOfWeek}}", DateTime.Now.DayOfWeek.ToString(), StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{{Month}}", DateTime.Now.ToString("MMMM"), StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{{Year}}", DateTime.Now.Year.ToString(), StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{{UnsubscribeLink}}", "#unsubscribe", StringComparison.OrdinalIgnoreCase);
        result = result.Replace("{{AgentName}}", agentName ?? "System", StringComparison.OrdinalIgnoreCase);

        return result;
    }

    private async Task<(bool success, string? errorMessage)> SendEmailViaSendGridAsync(string apiKey, string fromEmail, string fromName, string toEmail, string subject, string body)
    {
        try
        {
            if (string.IsNullOrEmpty(apiKey))
                return (false, "SendGrid API key is not configured");
            
            if (string.IsNullOrEmpty(fromEmail))
                return (false, "Sender email address is not configured");
            
            if (string.IsNullOrEmpty(toEmail))
                return (false, "Recipient email address is missing");

            using var client = new HttpClient();
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {apiKey}");

            var emailData = new
            {
                personalizations = new[]
                {
                    new
                    {
                        to = new[] { new { email = toEmail } }
                    }
                },
                from = new { email = fromEmail, name = fromName },
                subject = subject,
                content = new[]
                {
                    new { type = "text/html", value = body }
                }
            };

            var json = JsonSerializer.Serialize(emailData);
            var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

            var response = await client.PostAsync("https://api.sendgrid.com/v3/mail/send", content);
            
            if (response.IsSuccessStatusCode)
            {
                return (true, null);
            }
            else
            {
                var errorBody = await response.Content.ReadAsStringAsync();
                return (false, $"SendGrid error ({response.StatusCode}): {errorBody}");
            }
        }
        catch (Exception ex)
        {
            return (false, $"Email send error: {ex.Message}");
        }
    }

    private static LeadDto MapToDto(CampaignLead lead)
    {
        Dictionary<string, object?>? parsedData = null;
        if (!string.IsNullOrEmpty(lead.Data))
        {
            try
            {
                parsedData = JsonSerializer.Deserialize<Dictionary<string, object?>>(lead.Data);
            }
            catch
            {
                // Ignore parsing errors
            }
        }

        return new LeadDto
        {
            Id = lead.Id,
            CampaignId = lead.CampaignId,
            Data = lead.Data,
            ParsedData = parsedData,
            Status = lead.Status,
            EmailStatus = lead.EmailStatus,
            EmailAttempts = lead.EmailAttempts,
            LastEmailAttemptAt = lead.LastEmailAttemptAt,
            EmailSentAt = lead.EmailSentAt,
            CallStatus = lead.CallStatus,
            CallAttempts = lead.CallAttempts,
            LastCallAttemptAt = lead.LastCallAttemptAt,
            CallConnectedAt = lead.CallConnectedAt,
            NextScheduledAction = lead.NextScheduledAction,
            AssignedAgentId = lead.AssignedAgentId,
            AssignedAgentName = lead.AssignedAgent != null ? $"{lead.AssignedAgent.FirstName} {lead.AssignedAgent.LastName}" : null,
            CreatedAt = lead.CreatedAt,
            Disposition = lead.Disposition != null ? MapDispositionToDto(lead.Disposition) : null
        };
    }

    private static LeadDispositionDto MapDispositionToDto(LeadDisposition disposition)
    {
        return new LeadDispositionDto
        {
            Id = disposition.Id,
            DispositionCode = disposition.DispositionCode,
            SubDispositionCode = disposition.SubDispositionCode,
            CallbackDateTime = disposition.CallbackDateTime,
            Comments = disposition.Comments,
            DisposedByName = disposition.DisposedBy != null ? $"{disposition.DisposedBy.FirstName} {disposition.DisposedBy.LastName}" : null,
            CreatedAt = disposition.CreatedAt
        };
    }
}
