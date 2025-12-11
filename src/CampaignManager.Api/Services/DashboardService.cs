using CampaignManager.Data.Repositories;
using CampaignManager.Shared.DTOs;
using CampaignManager.Shared.Models;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace CampaignManager.Api.Services;

public interface IDashboardService
{
    Task<DashboardSummaryDto> GetDashboardSummaryAsync(Guid projectId);
    Task<SupervisorDashboardDto> GetSupervisorDashboardAsync(Guid supervisorId);
    Task<List<AgentPerformanceDto>> GetAgentPerformanceAsync(Guid supervisorId);
    Task<PerformanceDashboardDto> GetPerformanceDashboardAsync(Guid projectId, DateTime? fromDate, DateTime? toDate, Guid? campaignId, Guid? supervisorId, Guid? agentId);
    Task<List<ExportDispositionDto>> GetExportDataAsync(Guid projectId, Guid? campaignId, DateTime? fromDate, DateTime? toDate);
    Task<CampaignTrendsDto> GetCampaignTrendsAsync(Guid projectId, DateTime? fromDate, DateTime? toDate, List<Guid>? campaignIds);
    Task<DispositionBreakdownDto> GetDispositionBreakdownAsync(Guid projectId, DateTime? fromDate, DateTime? toDate, List<Guid>? campaignIds);
}

public class DashboardService : IDashboardService
{
    private readonly IUnitOfWork _unitOfWork;

    public DashboardService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<DashboardSummaryDto> GetDashboardSummaryAsync(Guid projectId)
    {
        var campaigns = await _unitOfWork.Repository<Campaign>()
            .Query()
            .Where(c => c.ProjectId == projectId)
            .Include(c => c.Leads)
            .ToListAsync();

        // Get agent count for this project
        var users = await _unitOfWork.Repository<User>()
            .Query()
            .Where(u => u.ProjectId == projectId)
            .ToListAsync();
        
        var agentCount = users.Count(u => u.Role == UserRole.Agent);
        var activeAgentCount = users.Count(u => u.Role == UserRole.Agent && u.IsOnline);

        // Calculate channel distribution for all campaigns
        var allLeads = campaigns.SelectMany(c => c.Leads ?? Enumerable.Empty<CampaignLead>()).ToList();
        var channelDistribution = new ChannelDistributionDto
        {
            EmailLeads = allLeads.Count(l => l.EmailAttempts > 0 && l.CallAttempts == 0),
            VoiceLeads = allLeads.Count(l => l.CallAttempts > 0 && l.EmailAttempts == 0),
            BothChannelsLeads = allLeads.Count(l => l.EmailAttempts > 0 && l.CallAttempts > 0),
            TotalLeads = allLeads.Count
        };

        var summary = new DashboardSummaryDto
        {
            TotalCampaigns = campaigns.Count,
            ActiveCampaigns = campaigns.Count(c => c.Status == CampaignStatus.Active),
            TotalLeads = campaigns.Sum(c => c.Leads?.Count ?? 0),
            ProcessedLeads = campaigns.Sum(c => c.Leads?.Count(l => l.Status == LeadStatus.Disposed) ?? 0),
            PendingLeads = campaigns.Sum(c => c.Leads?.Count(l => l.Status != LeadStatus.Disposed && l.Status != LeadStatus.Failed) ?? 0),
            TotalAgents = agentCount,
            ActiveAgents = activeAgentCount,
            ChannelDistribution = channelDistribution,
            CampaignStats = campaigns.Select(c => new CampaignStatsDto
            {
                CampaignId = c.Id,
                CampaignName = c.Name,
                TotalLeads = c.Leads?.Count ?? 0,
                QueuedCount = c.Leads?.Count(l => l.Status == LeadStatus.Queued) ?? 0,
                EmailPendingCount = c.Leads?.Count(l => l.Status == LeadStatus.EmailPending) ?? 0,
                EmailSentCount = c.Leads?.Count(l => l.Status == LeadStatus.EmailSent) ?? 0,
                EmailFailedCount = c.Leads?.Count(l => l.Status == LeadStatus.Failed) ?? 0,
                CallPendingCount = c.Leads?.Count(l => l.Status == LeadStatus.CallPending) ?? 0,
                DialedCount = c.Leads?.Count(l => l.Status == LeadStatus.Dialed) ?? 0,
                ConnectedCount = c.Leads?.Count(l => l.Status == LeadStatus.Connected) ?? 0,
                RightPartyContactCount = c.Leads?.Count(l => l.Status == LeadStatus.RightPartyContact) ?? 0,
                DisposedCount = c.Leads?.Count(l => l.Status == LeadStatus.Disposed) ?? 0,
                FailedCount = c.Leads?.Count(l => l.Status == LeadStatus.Failed) ?? 0
            }).ToList()
        };

        return summary;
    }

    public async Task<SupervisorDashboardDto> GetSupervisorDashboardAsync(Guid supervisorId)
    {
        var agents = await _unitOfWork.Repository<User>()
            .Query()
            .Where(u => u.SupervisorId == supervisorId)
            .ToListAsync();

        var agentIds = agents.Select(a => a.Id).ToList();

        var dispositions = await _unitOfWork.Repository<LeadDisposition>()
            .Query()
            .Where(d => d.DisposedById.HasValue && agentIds.Contains(d.DisposedById.Value))
            .Where(d => d.CreatedAt.Date == DateTime.UtcNow.Date)
            .ToListAsync();

        var teamPerformance = agents.Select(a => new AgentPerformanceDto
        {
            AgentId = a.Id,
            AgentName = $"{a.FirstName} {a.LastName}",
            IsOnline = a.IsOnline,
            TotalCallsHandled = dispositions.Count(d => d.DisposedById == a.Id),
            SuccessfulDispositions = dispositions.Count(d => d.DisposedById == a.Id),
            LastActivityAt = a.LastLoginAt
        }).ToList();

        return new SupervisorDashboardDto
        {
            TeamPerformance = teamPerformance,
            OnlineAgentCount = agents.Count(a => a.IsOnline),
            OfflineAgentCount = agents.Count(a => !a.IsOnline),
            TotalCallsToday = dispositions.Count,
            SuccessfulCallsToday = dispositions.Count
        };
    }

    public async Task<List<AgentPerformanceDto>> GetAgentPerformanceAsync(Guid supervisorId)
    {
        var agents = await _unitOfWork.Repository<User>()
            .Query()
            .Where(u => u.SupervisorId == supervisorId)
            .ToListAsync();

        var agentIds = agents.Select(a => a.Id).ToList();

        var dispositions = await _unitOfWork.Repository<LeadDisposition>()
            .Query()
            .Where(d => d.DisposedById.HasValue && agentIds.Contains(d.DisposedById.Value))
            .ToListAsync();

        return agents.Select(a => new AgentPerformanceDto
        {
            AgentId = a.Id,
            AgentName = $"{a.FirstName} {a.LastName}",
            IsOnline = a.IsOnline,
            TotalCallsHandled = dispositions.Count(d => d.DisposedById == a.Id),
            SuccessfulDispositions = dispositions.Count(d => d.DisposedById == a.Id),
            LastActivityAt = a.LastLoginAt
        }).ToList();
    }

    public async Task<PerformanceDashboardDto> GetPerformanceDashboardAsync(
        Guid projectId, 
        DateTime? fromDate, 
        DateTime? toDate, 
        Guid? campaignId, 
        Guid? supervisorId, 
        Guid? agentId)
    {
        // Set defaults
        var startDate = fromDate ?? DateTime.UtcNow.Date;
        var endDate = toDate ?? DateTime.UtcNow.Date.AddDays(1);

        // Get all users in project
        var usersQuery = _unitOfWork.Repository<User>()
            .Query()
            .Where(u => u.ProjectId == projectId);

        if (supervisorId.HasValue)
        {
            usersQuery = usersQuery.Where(u => u.SupervisorId == supervisorId || u.Id == supervisorId);
        }

        if (agentId.HasValue)
        {
            usersQuery = usersQuery.Where(u => u.Id == agentId);
        }

        var users = await usersQuery.ToListAsync();
        var agents = users.Where(u => u.Role == UserRole.Agent || u.Role == UserRole.Supervisor || u.Role == UserRole.CampaignAdmin).ToList();
        var supervisors = users.Where(u => u.Role == UserRole.Supervisor || u.Role == UserRole.SubAdmin).ToList();
        var agentIds = agents.Select(a => a.Id).ToList();

        // Get campaigns for filter
        var campaignsQuery = _unitOfWork.Repository<Campaign>()
            .Query()
            .Where(c => c.ProjectId == projectId);

        if (campaignId.HasValue)
        {
            campaignsQuery = campaignsQuery.Where(c => c.Id == campaignId);
        }

        var campaigns = await campaignsQuery.ToListAsync();
        var campaignIds = campaigns.Select(c => c.Id).ToList();

        // Get disposition definitions for lookups
        var dispositionDefs = await _unitOfWork.Repository<Disposition>()
            .Query()
            .Where(d => d.CampaignId.HasValue && campaignIds.Contains(d.CampaignId.Value))
            .ToListAsync();
        var dispositionLookup = dispositionDefs.ToDictionary(d => d.Code, d => d);

        // Get dispositions with filters - use Lead.CampaignId as fallback if CampaignId column doesn't exist
        var dispositionsQuery = _unitOfWork.Repository<LeadDisposition>()
            .Query()
            .Include(d => d.DisposedBy)
            .Include(d => d.Lead)
            .Where(d => d.CreatedAt >= startDate && d.CreatedAt <= endDate);

        if (campaignId.HasValue)
        {
            dispositionsQuery = dispositionsQuery.Where(d => d.Lead != null && d.Lead.CampaignId == campaignId);
        }
        else
        {
            dispositionsQuery = dispositionsQuery.Where(d => d.Lead != null && campaignIds.Contains(d.Lead.CampaignId));
        }

        if (agentId.HasValue)
        {
            dispositionsQuery = dispositionsQuery.Where(d => d.DisposedById == agentId);
        }
        else if (agentIds.Any())
        {
            dispositionsQuery = dispositionsQuery.Where(d => !d.DisposedById.HasValue || agentIds.Contains(d.DisposedById.Value));
        }

        var dispositions = await dispositionsQuery.ToListAsync();

        // Helper to check if disposition is qualified
        bool IsQualified(LeadDisposition d) => 
            dispositionLookup.TryGetValue(d.DispositionCode ?? "", out var def) && def.IsQualified;
        
        string GetDispositionName(LeadDisposition d) => 
            dispositionLookup.TryGetValue(d.DispositionCode ?? "", out var def) ? def.Name : d.DispositionCode ?? "Unknown";

        // Build performance dashboard
        var dashboard = new PerformanceDashboardDto
        {
            FromDate = startDate,
            ToDate = endDate,
            CampaignId = campaignId,
            CampaignName = campaignId.HasValue ? campaigns.FirstOrDefault(c => c.Id == campaignId)?.Name : "All Campaigns",
            TotalAgents = agents.Count,
            OnlineAgents = agents.Count(a => a.IsOnline),
            TotalSupervisors = supervisors.Count,
            TotalDispositions = dispositions.Count,
            TotalCalls = dispositions.Count(d => d.Channel == "Call" || d.Channel == "Voice"),
            TotalEmails = dispositions.Count(d => d.Channel == "Email"),
        };

        // Calculate conversion rate (positive dispositions)
        var positiveDispositions = dispositions.Count(d => IsQualified(d));
        dashboard.OverallConversionRate = dispositions.Count > 0 
            ? Math.Round((double)positiveDispositions / dispositions.Count * 100, 1) 
            : 0;

        // Hourly breakdown
        dashboard.HourlyBreakdown = Enumerable.Range(0, 24).Select(hour => new HourlyPerformanceDto
        {
            Hour = hour,
            Dispositions = dispositions.Count(d => d.CreatedAt.Hour == hour),
            Calls = dispositions.Count(d => d.CreatedAt.Hour == hour && (d.Channel == "Call" || d.Channel == "Voice")),
            Emails = dispositions.Count(d => d.CreatedAt.Hour == hour && d.Channel == "Email")
        }).ToList();

        // Disposition breakdown for pie chart
        dashboard.DispositionBreakdown = dispositions
            .GroupBy(d => GetDispositionName(d))
            .ToDictionary(g => g.Key, g => g.Count());

        // Agent performance
        var agentPerformance = agents.Select(a => new AgentPerformanceReportDto
        {
            AgentId = a.Id,
            AgentName = $"{a.FirstName} {a.LastName}".Trim(),
            AgentEmail = a.Email,
            SupervisorId = a.SupervisorId,
            SupervisorName = a.SupervisorId.HasValue 
                ? users.FirstOrDefault(u => u.Id == a.SupervisorId)?.FirstName + " " + users.FirstOrDefault(u => u.Id == a.SupervisorId)?.LastName 
                : "",
            IsOnline = a.IsOnline,
            TotalDispositions = dispositions.Count(d => d.DisposedById == a.Id),
            CallsHandled = dispositions.Count(d => d.DisposedById == a.Id && (d.Channel == "Call" || d.Channel == "Voice")),
            EmailsSent = dispositions.Count(d => d.DisposedById == a.Id && d.Channel == "Email"),
            PositiveDispositions = dispositions.Count(d => d.DisposedById == a.Id && IsQualified(d)),
            NegativeDispositions = dispositions.Count(d => d.DisposedById == a.Id && !IsQualified(d)),
            CallbacksScheduled = dispositions.Count(d => d.DisposedById == a.Id && d.CallbackDateTime.HasValue),
            LastActivityAt = dispositions.Where(d => d.DisposedById == a.Id).OrderByDescending(d => d.CreatedAt).FirstOrDefault()?.CreatedAt ?? a.LastLoginAt,
            FirstActivityAt = dispositions.Where(d => d.DisposedById == a.Id).OrderBy(d => d.CreatedAt).FirstOrDefault()?.CreatedAt
        }).OrderByDescending(a => a.TotalDispositions).ToList();

        dashboard.AllAgents = agentPerformance;
        dashboard.TopAgents = agentPerformance.Take(10).ToList();

        // Supervisor performance
        dashboard.SupervisorPerformance = supervisors.Select(s => new SupervisorPerformanceDto
        {
            SupervisorId = s.Id,
            SupervisorName = $"{s.FirstName} {s.LastName}".Trim(),
            SupervisorEmail = s.Email,
            TeamSize = users.Count(u => u.SupervisorId == s.Id),
            OnlineAgents = users.Count(u => u.SupervisorId == s.Id && u.IsOnline),
            TotalDispositions = dispositions.Count(d => d.DisposedById.HasValue && users.Where(u => u.SupervisorId == s.Id).Select(u => u.Id).Contains(d.DisposedById.Value)),
            PositiveDispositions = dispositions.Count(d => d.DisposedById.HasValue && users.Where(u => u.SupervisorId == s.Id).Select(u => u.Id).Contains(d.DisposedById.Value) && IsQualified(d)),
            CallsHandled = dispositions.Count(d => d.DisposedById.HasValue && users.Where(u => u.SupervisorId == s.Id).Select(u => u.Id).Contains(d.DisposedById.Value) && (d.Channel == "Call" || d.Channel == "Voice")),
            EmailsSent = dispositions.Count(d => d.DisposedById.HasValue && users.Where(u => u.SupervisorId == s.Id).Select(u => u.Id).Contains(d.DisposedById.Value) && d.Channel == "Email"),
            Agents = agentPerformance.Where(a => a.SupervisorId == s.Id).ToList()
        }).OrderByDescending(s => s.TotalDispositions).ToList();

        return dashboard;
    }

    public async Task<List<ExportDispositionDto>> GetExportDataAsync(
        Guid projectId, 
        Guid? campaignId, 
        DateTime? fromDate, 
        DateTime? toDate)
    {
        var startDate = fromDate ?? DateTime.UtcNow.Date.AddDays(-30);
        var endDate = toDate ?? DateTime.UtcNow.Date.AddDays(1);

        // Get campaigns
        var campaignsQuery = _unitOfWork.Repository<Campaign>()
            .Query()
            .Where(c => c.ProjectId == projectId);

        if (campaignId.HasValue)
        {
            campaignsQuery = campaignsQuery.Where(c => c.Id == campaignId);
        }

        var campaigns = await campaignsQuery.ToListAsync();
        var campaignIds = campaigns.Select(c => c.Id).ToList();
        var campaignDict = campaigns.ToDictionary(c => c.Id, c => c.Name);

        // Get disposition definitions for lookups
        var dispositionDefs = await _unitOfWork.Repository<Disposition>()
            .Query()
            .Where(d => d.CampaignId.HasValue && campaignIds.Contains(d.CampaignId.Value))
            .ToListAsync();
        var dispositionLookup = dispositionDefs.ToDictionary(d => d.Code, d => d.Name);

        // Get all dispositions with lead data - use Lead.CampaignId as fallback
        var dispositions = await _unitOfWork.Repository<LeadDisposition>()
            .Query()
            .Include(d => d.Lead)
            .Include(d => d.DisposedBy)
            .Where(d => d.Lead != null && campaignIds.Contains(d.Lead.CampaignId))
            .Where(d => d.CreatedAt >= startDate && d.CreatedAt <= endDate)
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync();

        var result = new List<ExportDispositionDto>();

        foreach (var d in dispositions)
        {
            var allLeadFields = new Dictionary<string, string?>();
            string? email = null, phone = null, firstName = null, lastName = null;
            
            if (!string.IsNullOrEmpty(d.Lead?.Data))
            {
                try
                {
                    var leadData = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(d.Lead.Data);
                    if (leadData != null)
                    {
                        // Extract all lead fields
                        foreach (var kvp in leadData)
                        {
                            var value = GetJsonElementStringValue(kvp.Value);
                            allLeadFields[kvp.Key] = value;
                        }
                        
                        // Extract common fields
                        var emailKeys = new[] { "email", "Email", "EMAIL", "email_id", "Email_Id", "CustomerEmail", "customer_email", "EmailId", "emailid" };
                        foreach (var key in emailKeys)
                        {
                            if (allLeadFields.TryGetValue(key, out var val) && !string.IsNullOrEmpty(val))
                            {
                                email = val;
                                break;
                            }
                        }

                        var phoneKeys = new[] { "phone", "Phone", "PHONE", "mobile", "Mobile", "phone_number", "PhoneNumber", "Mobile_Number", "mobile_number", "contact_number" };
                        foreach (var key in phoneKeys)
                        {
                            if (allLeadFields.TryGetValue(key, out var val) && !string.IsNullOrEmpty(val))
                            {
                                phone = val;
                                break;
                            }
                        }

                        var firstNameKeys = new[] { "first_name", "FirstName", "firstname", "first", "First_Name", "name", "Name" };
                        foreach (var key in firstNameKeys)
                        {
                            if (allLeadFields.TryGetValue(key, out var val) && !string.IsNullOrEmpty(val))
                            {
                                firstName = val;
                                break;
                            }
                        }

                        var lastNameKeys = new[] { "last_name", "LastName", "lastname", "last", "Last_Name", "surname", "Surname" };
                        foreach (var key in lastNameKeys)
                        {
                            if (allLeadFields.TryGetValue(key, out var val) && !string.IsNullOrEmpty(val))
                            {
                                lastName = val;
                                break;
                            }
                        }
                    }
                }
                catch { }
            }

            result.Add(new ExportDispositionDto
            {
                LeadId = d.LeadId,
                LeadData = d.Lead?.Data,
                Email = email,
                Phone = phone,
                FirstName = firstName,
                LastName = lastName,
                CampaignId = d.Lead?.CampaignId ?? Guid.Empty,
                CampaignName = d.Lead?.CampaignId != null && campaignDict.TryGetValue(d.Lead.CampaignId, out var name) ? name : "",
                DispositionCode = d.DispositionCode ?? "",
                DispositionName = dispositionLookup.TryGetValue(d.DispositionCode ?? "", out var dispName) ? dispName : d.DispositionCode ?? "",
                SubDisposition = d.SubDispositionCode,
                DisposedBy = d.DisposedBy != null ? $"{d.DisposedBy.FirstName} {d.DisposedBy.LastName}" : "System",
                Comments = d.Comments,
                CallbackDateTime = d.CallbackDateTime,
                DisposedAt = d.CreatedAt,
                LeadStatus = d.Lead?.Status.ToString() ?? "",
                CallAttempts = d.Lead?.CallAttempts ?? 0,
                EmailAttempts = d.Lead?.EmailAttempts ?? 0,
                AllLeadFields = allLeadFields
            });
        }

        return result;
    }

    private string? GetJsonElementStringValue(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.TryGetInt64(out var l) ? l.ToString() : element.GetDouble().ToString(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Null => null,
            JsonValueKind.Undefined => null,
            _ => element.GetRawText()
        };
    }

    public async Task<CampaignTrendsDto> GetCampaignTrendsAsync(
        Guid projectId, 
        DateTime? fromDate, 
        DateTime? toDate, 
        List<Guid>? campaignIds)
    {
        var startDate = fromDate ?? DateTime.UtcNow.Date.AddDays(-30);
        var endDate = toDate ?? DateTime.UtcNow.Date.AddDays(1);

        // Get campaigns
        var campaignsQuery = _unitOfWork.Repository<Campaign>()
            .Query()
            .Where(c => c.ProjectId == projectId);

        if (campaignIds != null && campaignIds.Any())
        {
            campaignsQuery = campaignsQuery.Where(c => campaignIds.Contains(c.Id));
        }

        var campaigns = await campaignsQuery.ToListAsync();
        var selectedCampaignIds = campaigns.Select(c => c.Id).ToList();

        if (!selectedCampaignIds.Any())
        {
            return new CampaignTrendsDto
            {
                StartDate = startDate,
                EndDate = endDate,
                CampaignIds = new List<Guid>()
            };
        }

        // Get all leads with their status history for the selected campaigns
        var leads = await _unitOfWork.Repository<CampaignLead>()
            .Query()
            .Where(l => selectedCampaignIds.Contains(l.CampaignId))
            .Where(l => l.CreatedAt >= startDate && l.CreatedAt <= endDate)
            .ToListAsync();

        // Get dispositions for trends
        var dispositions = await _unitOfWork.Repository<LeadDisposition>()
            .Query()
            .Include(d => d.Lead)
            .Where(d => d.Lead != null && selectedCampaignIds.Contains(d.Lead.CampaignId))
            .Where(d => d.CreatedAt >= startDate && d.CreatedAt <= endDate)
            .ToListAsync();

        // Group by date and calculate metrics
        var dailyTrends = new List<DailyTrendDto>();
        var currentDate = startDate.Date;

        while (currentDate <= endDate.Date)
        {
            var dayLeads = leads.Where(l => l.CreatedAt.Date == currentDate).ToList();
            var dayDispositions = dispositions.Where(d => d.CreatedAt.Date == currentDate).ToList();

            dailyTrends.Add(new DailyTrendDto
            {
                Date = currentDate,
                VoiceDialed = dayLeads.Count(l => l.CallAttempts > 0),
                VoiceConnected = dayLeads.Count(l => l.CallStatus == LeadCallStatus.Connected),
                VoiceDisposed = dayDispositions.Count(d => d.Channel == "Call" || d.Channel == "Voice"),
                EmailSent = dayLeads.Count(l => l.EmailAttempts > 0),
                EmailDelivered = dayLeads.Count(l => l.EmailStatus == LeadEmailStatus.Sent),
                EmailFailed = dayLeads.Count(l => l.EmailStatus == LeadEmailStatus.Failed)
            });

            currentDate = currentDate.AddDays(1);
        }

        return new CampaignTrendsDto
        {
            DailyTrends = dailyTrends,
            StartDate = startDate,
            EndDate = endDate,
            CampaignIds = selectedCampaignIds
        };
    }

    public async Task<DispositionBreakdownDto> GetDispositionBreakdownAsync(Guid projectId, DateTime? fromDate, DateTime? toDate, List<Guid>? campaignIds)
    {
        // Get all dispositions for the project
        var dispositions = await _unitOfWork.Repository<Disposition>()
            .Query()
            .Where(d => d.ProjectId == projectId)
            .ToListAsync();
        
        var dispositionDict = dispositions.ToDictionary(d => d.Code, d => d);

        // Build query for lead dispositions
        var query = _unitOfWork.Repository<LeadDisposition>()
            .Query()
            .Include(ld => ld.Lead)
                .ThenInclude(l => l.Campaign)
            .Where(ld => ld.Lead != null && ld.Lead.Campaign != null && ld.Lead.Campaign.ProjectId == projectId);

        // Apply date filters
        if (fromDate.HasValue)
        {
            query = query.Where(ld => ld.CreatedAt >= fromDate.Value);
        }
        if (toDate.HasValue)
        {
            query = query.Where(ld => ld.CreatedAt <= toDate.Value.AddDays(1));
        }

        // Apply campaign filter
        if (campaignIds != null && campaignIds.Any())
        {
            query = query.Where(ld => ld.Lead != null && campaignIds.Contains(ld.Lead.CampaignId));
        }

        var leadDispositions = await query.ToListAsync();

        // Group by disposition code
        var dispositionGroups = leadDispositions
            .GroupBy(ld => ld.DispositionCode)
            .Select(g => new
            {
                DispositionCode = g.Key,
                Count = g.Count()
            })
            .OrderByDescending(x => x.Count)
            .ToList();

        var totalCount = leadDispositions.Count;
        var dispositionStats = new List<DispositionStatsDto>();

        foreach (var group in dispositionGroups)
        {
            dispositionDict.TryGetValue(group.DispositionCode, out var disp);
            dispositionStats.Add(new DispositionStatsDto
            {
                DispositionCode = group.DispositionCode,
                DispositionName = disp?.Name ?? group.DispositionCode,
                Count = group.Count,
                Percentage = totalCount > 0 ? Math.Round((double)group.Count / totalCount * 100, 1) : 0,
                IsPositive = disp?.IsQualified ?? false
            });
        }

        var result = new DispositionBreakdownDto
        {
            Dispositions = dispositionStats,
            TotalDispositions = totalCount,
            PositiveCount = dispositionStats.Where(d => d.IsPositive).Sum(d => d.Count),
            NegativeCount = dispositionStats.Where(d => !d.IsPositive).Sum(d => d.Count),
            CallbackCount = leadDispositions.Count(ld => ld.CallbackDateTime.HasValue)
        };

        return result;
    }
}
