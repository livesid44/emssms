using CampaignManager.Api.Services;
using CampaignManager.Data.Context;
using CampaignManager.Shared.DTOs;
using CampaignManager.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace CampaignManager.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "SuperAdmin,SubAdmin,Supervisor")]
public class Customer360Controller : ControllerBase
{
    private readonly CampaignDbContext _context;

    public Customer360Controller(CampaignDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Search for a customer by phone number or email across all campaigns
    /// </summary>
    [HttpGet("search")]
    public async Task<ActionResult<ApiResponse<Customer360Dto>>> Search(
        [FromQuery] string? phone,
        [FromQuery] string? email,
        [FromQuery] Guid? campaignId = null)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(phone) && string.IsNullOrWhiteSpace(email))
            {
                return BadRequest(new ApiResponse<Customer360Dto>
                {
                    Success = false,
                    Message = "Please provide a phone number or email address to search"
                });
            }

            var result = new Customer360Dto
            {
                SearchPhone = phone,
                SearchEmail = email,
                MatchedLeads = new List<Customer360LeadDto>(),
                AllDispositions = new List<Customer360DispositionDto>(),
                AllSchedulerLogs = new List<Customer360LogDto>(),
                ActivityTimeline = new List<Customer360ActivityDto>()
            };

        // Get all campaigns for the current project
        var projectId = GetCurrentProjectId();
        var campaignsQuery = _context.Campaigns.AsQueryable();
        
        if (projectId.HasValue)
        {
            campaignsQuery = campaignsQuery.Where(c => c.ProjectId == projectId.Value);
        }
        
        if (campaignId.HasValue)
        {
            campaignsQuery = campaignsQuery.Where(c => c.Id == campaignId.Value);
        }

        var campaigns = await campaignsQuery.ToListAsync();
        var campaignIds = campaigns.Select(c => c.Id).ToList();
        var campaignDict = campaigns.ToDictionary(c => c.Id, c => c.Name);

        // Search leads by phone or email - fetch all leads and search in JSON data
        var leadsQuery = _context.CampaignLeads.Where(l => campaignIds.Contains(l.CampaignId));
        var leads = await leadsQuery.ToListAsync();

        var matchedLeads = new List<CampaignLead>();
        var normalizedSearchPhone = !string.IsNullOrWhiteSpace(phone) ? NormalizePhoneOrEmail(phone) : null;
        var normalizedSearchEmail = !string.IsNullOrWhiteSpace(email) ? NormalizePhoneOrEmail(email) : null;
        
        foreach (var lead in leads)
        {
            // Skip leads with no data
            if (string.IsNullOrEmpty(lead.Data)) continue;
            
            try
            {
                var data = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(lead.Data);
                if (data == null) continue;
                
                bool matchesPhone = false;
                bool matchesEmail = false;
                
                // Search ALL fields for matching phone/email - more flexible approach
                foreach (var kvp in data)
                {
                    var fieldValue = GetJsonElementValue(kvp.Value)?.ToString();
                    if (string.IsNullOrEmpty(fieldValue)) continue;
                    
                    var normalizedFieldValue = NormalizePhoneOrEmail(fieldValue);
                    
                    // Check if searching for phone
                    if (!string.IsNullOrWhiteSpace(normalizedSearchPhone))
                    {
                        // Exact match or one ends with the other (handles country code variations)
                        // For example: "919911365223" ends with "9911365223"
                        if (normalizedFieldValue.Equals(normalizedSearchPhone, StringComparison.OrdinalIgnoreCase) ||
                            normalizedFieldValue.EndsWith(normalizedSearchPhone, StringComparison.OrdinalIgnoreCase) ||
                            normalizedSearchPhone.EndsWith(normalizedFieldValue, StringComparison.OrdinalIgnoreCase))
                        {
                            matchesPhone = true;
                        }
                    }
                    
                    // Check if searching for email
                    if (!string.IsNullOrWhiteSpace(normalizedSearchEmail))
                    {
                        if (normalizedFieldValue.Equals(normalizedSearchEmail, StringComparison.OrdinalIgnoreCase) ||
                            normalizedFieldValue.Contains(normalizedSearchEmail, StringComparison.OrdinalIgnoreCase))
                        {
                            matchesEmail = true;
                        }
                    }
                    
                    // Stop searching if all required matches found
                    if (!string.IsNullOrWhiteSpace(normalizedSearchPhone) && !string.IsNullOrWhiteSpace(normalizedSearchEmail))
                    {
                        // Both criteria provided - need both matches
                        if (matchesPhone && matchesEmail) break;
                    }
                    else
                    {
                        // Only one criteria - stop if that one matches
                        if (matchesPhone || matchesEmail) break;
                    }
                }
                
                // Add lead if it matches the search criteria
                bool shouldAdd = false;
                if (!string.IsNullOrWhiteSpace(normalizedSearchPhone) && !string.IsNullOrWhiteSpace(normalizedSearchEmail))
                {
                    // Both search criteria provided - lead must match both
                    shouldAdd = matchesPhone && matchesEmail;
                }
                else
                {
                    // Only one search criteria provided - lead must match that one
                    shouldAdd = matchesPhone || matchesEmail;
                }
                
                if (shouldAdd)
                {
                    matchedLeads.Add(lead);
                }
            }
            catch
            {
                // Skip leads with invalid JSON
            }
        }

        // Map leads to DTOs
        foreach (var lead in matchedLeads)
        {
            Dictionary<string, object?>? parsedData = null;
            string? firstName = null, lastName = null, leadPhone = null, leadEmail = null;
            
            if (!string.IsNullOrEmpty(lead.Data))
            {
                try
                {
                    var jsonData = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(lead.Data);
                    if (jsonData != null)
                    {
                        parsedData = jsonData.ToDictionary(
                            kvp => kvp.Key,
                            kvp => (object?)GetJsonElementValue(kvp.Value)
                        );
                        
                        firstName = GetFieldValue(jsonData, "first_name", "FirstName", "firstname", "first");
                        lastName = GetFieldValue(jsonData, "last_name", "LastName", "lastname", "last");
                        leadPhone = GetFieldValue(jsonData, "phone", "mobile", "phone_number", "mobile_number", "Phone", "Mobile");
                        leadEmail = GetFieldValue(jsonData, "email", "email_id", "Email", "EmailId");
                    }
                }
                catch { }
            }

            result.MatchedLeads.Add(new Customer360LeadDto
            {
                Id = lead.Id,
                CampaignId = lead.CampaignId,
                CampaignName = campaignDict.GetValueOrDefault(lead.CampaignId, "Unknown"),
                FirstName = firstName,
                LastName = lastName,
                Phone = leadPhone,
                Email = leadEmail,
                Status = lead.Status,
                EmailStatus = lead.EmailStatus,
                CallStatus = lead.CallStatus,
                EmailAttempts = lead.EmailAttempts,
                CallAttempts = lead.CallAttempts,
                CreatedAt = lead.CreatedAt,
                ParsedData = parsedData
            });
        }

        var matchedLeadIds = matchedLeads.Select(l => l.Id).ToList();

        // Get all dispositions for matched leads
        var dispositions = await _context.LeadDispositions
            .Include(d => d.DisposedBy)
            .Where(d => matchedLeadIds.Contains(d.LeadId))
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync();

        foreach (var disp in dispositions)
        {
            var lead = matchedLeads.FirstOrDefault(l => l.Id == disp.LeadId);
            var disposedByName = disp.DisposedBy != null 
                ? $"{disp.DisposedBy.FirstName} {disp.DisposedBy.LastName}".Trim() 
                : "System";
            if (string.IsNullOrWhiteSpace(disposedByName) || disposedByName == " ") 
                disposedByName = disp.DisposedBy?.Email ?? "System";
            result.AllDispositions.Add(new Customer360DispositionDto
            {
                Id = disp.Id,
                LeadId = disp.LeadId,
                CampaignId = lead?.CampaignId ?? Guid.Empty,
                CampaignName = lead != null ? campaignDict.GetValueOrDefault(lead.CampaignId, "Unknown") : "Unknown",
                DispositionCode = disp.DispositionCode,
                SubDispositionCode = disp.SubDispositionCode,
                Comments = disp.Comments,
                CallbackDateTime = disp.CallbackDateTime,
                DisposedByName = disposedByName,
                CreatedAt = disp.CreatedAt
            });

            result.ActivityTimeline.Add(new Customer360ActivityDto
            {
                Type = "Disposition",
                Description = $"{disp.DispositionCode}" + (string.IsNullOrEmpty(disp.SubDispositionCode) ? "" : $" - {disp.SubDispositionCode}"),
                Details = disp.Comments,
                CampaignName = lead != null ? campaignDict.GetValueOrDefault(lead.CampaignId, "Unknown") : "Unknown",
                PerformedBy = disposedByName,
                Timestamp = disp.CreatedAt
            });
        }

        // Get scheduler logs for matched leads - use try-catch as columns may not exist in older databases
        try
        {
            var schedulerLogs = await _context.SchedulerLogs
                .Where(s => s.LeadId.HasValue && matchedLeadIds.Contains(s.LeadId.Value))
                .OrderByDescending(s => s.CreatedAt)
                .Take(200)
                .Select(s => new {
                    s.Id,
                    s.LeadId,
                    s.LogType,
                    s.Status,
                    s.Message,
                    s.CreatedAt
                })
                .ToListAsync();

            foreach (var log in schedulerLogs)
            {
                var lead = matchedLeads.FirstOrDefault(l => l.Id == log.LeadId);
                var logCampaignId = lead?.CampaignId ?? Guid.Empty;
                var logCampaignName = lead != null ? campaignDict.GetValueOrDefault(lead.CampaignId, "Unknown") : "Unknown";
                
                result.AllSchedulerLogs.Add(new Customer360LogDto
                {
                    Id = log.Id,
                    LeadId = log.LeadId,
                    CampaignId = logCampaignId,
                    CampaignName = logCampaignName,
                    LogType = log.LogType.ToString(),
                    Status = log.Status,
                    Message = log.Message,
                    CreatedAt = log.CreatedAt
                });

                result.ActivityTimeline.Add(new Customer360ActivityDto
                {
                    Type = log.LogType.ToString(),
                    Description = $"{log.LogType.ToString()}: {log.Status}",
                    Details = log.Message,
                    CampaignName = logCampaignName,
                    Timestamp = log.CreatedAt
                });
            }
        }
        catch
        {
            // Scheduler logs columns might not exist in database yet - skip
        }

        // Sort timeline by timestamp descending
        result.ActivityTimeline = result.ActivityTimeline
            .OrderByDescending(a => a.Timestamp)
            .ToList();

        return Ok(new ApiResponse<Customer360Dto>
        {
            Success = true,
            Data = result
        });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new ApiResponse<Customer360Dto>
            {
                Success = false,
                Message = $"Error searching customer: {ex.Message}"
            });
        }
    }

    /// <summary>
    /// Get all campaigns for filter dropdown
    /// </summary>
    [HttpGet("campaigns")]
    public async Task<ActionResult<ApiResponse<List<CampaignDropdownDto>>>> GetCampaigns()
    {
        var projectId = GetCurrentProjectId();
        var query = _context.Campaigns.AsQueryable();
        
        if (projectId.HasValue)
        {
            query = query.Where(c => c.ProjectId == projectId.Value);
        }

        var campaigns = await query
            .OrderBy(c => c.Name)
            .Select(c => new CampaignDropdownDto
            {
                Id = c.Id,
                Name = c.Name
            })
            .ToListAsync();

        return Ok(new ApiResponse<List<CampaignDropdownDto>>
        {
            Success = true,
            Data = campaigns
        });
    }

    private bool MatchesSearchValue(Dictionary<string, JsonElement> data, string searchValue, params string[] fieldNames)
    {
        var normalizedSearch = NormalizePhoneOrEmail(searchValue);
        
        // First try exact field name matches
        foreach (var fieldName in fieldNames)
        {
            if (data.TryGetValue(fieldName, out var element))
            {
                var value = GetJsonElementValue(element)?.ToString();
                if (!string.IsNullOrEmpty(value))
                {
                    var normalizedValue = NormalizePhoneOrEmail(value);
                    // Use contains for partial match (e.g., phone without country code)
                    if (normalizedValue.Equals(normalizedSearch, StringComparison.OrdinalIgnoreCase) ||
                        normalizedValue.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase) ||
                        normalizedSearch.Contains(normalizedValue, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
        }
        
        // Try case-insensitive field name search (in case field names have different casing)
        foreach (var kvp in data)
        {
            var fieldNameLower = kvp.Key.ToLowerInvariant();
            bool isPhoneField = fieldNameLower.Contains("phone") || fieldNameLower.Contains("mobile") || 
                               fieldNameLower.Contains("cell") || fieldNameLower.Contains("contact") ||
                               fieldNameLower.Contains("telephone");
            bool isEmailField = fieldNameLower.Contains("email") || fieldNameLower.Contains("mail");
            
            // Check if this field type matches what we're searching for
            bool isSearchingPhone = !searchValue.Contains("@");
            bool isSearchingEmail = searchValue.Contains("@");
            
            if ((isSearchingPhone && isPhoneField) || (isSearchingEmail && isEmailField))
            {
                var value = GetJsonElementValue(kvp.Value)?.ToString();
                if (!string.IsNullOrEmpty(value))
                {
                    var normalizedValue = NormalizePhoneOrEmail(value);
                    if (normalizedValue.Equals(normalizedSearch, StringComparison.OrdinalIgnoreCase) ||
                        normalizedValue.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase) ||
                        normalizedSearch.Contains(normalizedValue, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
        }
        
        return false;
    }

    private string NormalizePhoneOrEmail(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        
        // For phone: remove spaces, dashes, parentheses
        if (!value.Contains("@"))
        {
            return new string(value.Where(c => char.IsDigit(c) || c == '+').ToArray());
        }
        
        // For email: lowercase and trim
        return value.Trim().ToLowerInvariant();
    }

    private string? GetFieldValue(Dictionary<string, JsonElement> data, params string[] fieldNames)
    {
        foreach (var fieldName in fieldNames)
        {
            if (data.TryGetValue(fieldName, out var element))
            {
                var value = GetJsonElementValue(element)?.ToString();
                if (!string.IsNullOrEmpty(value))
                    return value;
            }
        }
        return null;
    }

    private object? GetJsonElementValue(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.TryGetInt64(out var l) ? l : element.GetDouble(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null,
            _ => element.GetRawText()
        };
    }

    private Guid? GetCurrentProjectId()
    {
        var projectIdClaim = User.FindFirst("ProjectId")?.Value;
        if (Guid.TryParse(projectIdClaim, out var projectId))
        {
            return projectId;
        }
        return null;
    }
}

public class Customer360Dto
{
    public string? SearchPhone { get; set; }
    public string? SearchEmail { get; set; }
    public List<Customer360LeadDto> MatchedLeads { get; set; } = new();
    public List<Customer360DispositionDto> AllDispositions { get; set; } = new();
    public List<Customer360LogDto> AllSchedulerLogs { get; set; } = new();
    public List<Customer360ActivityDto> ActivityTimeline { get; set; } = new();
}

public class Customer360LeadDto
{
    public Guid Id { get; set; }
    public Guid CampaignId { get; set; }
    public string CampaignName { get; set; } = string.Empty;
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public LeadStatus Status { get; set; }
    public LeadEmailStatus EmailStatus { get; set; }
    public LeadCallStatus CallStatus { get; set; }
    public int EmailAttempts { get; set; }
    public int CallAttempts { get; set; }
    public DateTime CreatedAt { get; set; }
    public Dictionary<string, object?>? ParsedData { get; set; }
}

public class Customer360DispositionDto
{
    public Guid Id { get; set; }
    public Guid LeadId { get; set; }
    public Guid CampaignId { get; set; }
    public string CampaignName { get; set; } = string.Empty;
    public string DispositionCode { get; set; } = string.Empty;
    public string? SubDispositionCode { get; set; }
    public string? Comments { get; set; }
    public DateTime? CallbackDateTime { get; set; }
    public string? DisposedByName { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class Customer360LogDto
{
    public Guid Id { get; set; }
    public Guid? LeadId { get; set; }
    public Guid CampaignId { get; set; }
    public string CampaignName { get; set; } = string.Empty;
    public string LogType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? Message { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class Customer360ActivityDto
{
    public string Type { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? Details { get; set; }
    public string CampaignName { get; set; } = string.Empty;
    public string? PerformedBy { get; set; }
    public DateTime Timestamp { get; set; }
}

public class CampaignDropdownDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
