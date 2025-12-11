using CampaignManager.Shared.Models;

namespace CampaignManager.Shared.DTOs;

public class CampaignStatsDto
{
    public Guid CampaignId { get; set; }
    public string CampaignName { get; set; } = string.Empty;
    public int TotalLeads { get; set; }
    public int QueuedCount { get; set; }
    public int InProgressCount { get; set; }
    public int EmailPendingCount { get; set; }
    public int EmailSentCount { get; set; }
    public int EmailFailedCount { get; set; }
    public int CallPendingCount { get; set; }
    public int DialedCount { get; set; }
    public int ConnectedCount { get; set; }
    public int NoAnswerCount { get; set; }
    public int RightPartyContactCount { get; set; }
    public int DisposedCount { get; set; }
    public int FailedCount { get; set; }
}

public class AgentPerformanceReportDto
{
    public Guid AgentId { get; set; }
    public string AgentName { get; set; } = string.Empty;
    public string AgentEmail { get; set; } = string.Empty;
    public Guid? SupervisorId { get; set; }
    public string SupervisorName { get; set; } = string.Empty;
    public bool IsOnline { get; set; }
    public int TotalDispositions { get; set; }
    public int CallsHandled { get; set; }
    public int EmailsSent { get; set; }
    public int PositiveDispositions { get; set; }
    public int NegativeDispositions { get; set; }
    public int CallbacksScheduled { get; set; }
    public double AverageHandlingTime { get; set; }
    public DateTime? LastActivityAt { get; set; }
    public DateTime? FirstActivityAt { get; set; }
    public double ConversionRate => TotalDispositions > 0 ? Math.Round((double)PositiveDispositions / TotalDispositions * 100, 1) : 0;
}

public class SupervisorPerformanceDto
{
    public Guid SupervisorId { get; set; }
    public string SupervisorName { get; set; } = string.Empty;
    public string SupervisorEmail { get; set; } = string.Empty;
    public int TeamSize { get; set; }
    public int OnlineAgents { get; set; }
    public int TotalDispositions { get; set; }
    public int PositiveDispositions { get; set; }
    public int CallsHandled { get; set; }
    public int EmailsSent { get; set; }
    public double TeamConversionRate => TotalDispositions > 0 ? Math.Round((double)PositiveDispositions / TotalDispositions * 100, 1) : 0;
    public List<AgentPerformanceReportDto> Agents { get; set; } = new();
}

public class PerformanceDashboardDto
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public Guid? CampaignId { get; set; }
    public string? CampaignName { get; set; }
    
    // Summary stats
    public int TotalAgents { get; set; }
    public int OnlineAgents { get; set; }
    public int TotalSupervisors { get; set; }
    public int TotalDispositions { get; set; }
    public int TotalCalls { get; set; }
    public int TotalEmails { get; set; }
    public double OverallConversionRate { get; set; }
    
    // Chart data - hourly breakdown
    public List<HourlyPerformanceDto> HourlyBreakdown { get; set; } = new();
    
    // Disposition breakdown for pie chart
    public Dictionary<string, int> DispositionBreakdown { get; set; } = new();
    
    // Agent rankings
    public List<AgentPerformanceReportDto> TopAgents { get; set; } = new();
    public List<AgentPerformanceReportDto> AllAgents { get; set; } = new();
    
    // Supervisor breakdown
    public List<SupervisorPerformanceDto> SupervisorPerformance { get; set; } = new();
}

public class HourlyPerformanceDto
{
    public int Hour { get; set; }
    public string HourLabel => $"{Hour:00}:00";
    public int Dispositions { get; set; }
    public int Calls { get; set; }
    public int Emails { get; set; }
}

public class ExportDispositionDto
{
    public Guid LeadId { get; set; }
    public string? LeadData { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public Guid CampaignId { get; set; }
    public string CampaignName { get; set; } = string.Empty;
    public string DispositionCode { get; set; } = string.Empty;
    public string DispositionName { get; set; } = string.Empty;
    public string? SubDisposition { get; set; }
    public string? DisposedBy { get; set; }
    public string? Comments { get; set; }
    public DateTime? CallbackDateTime { get; set; }
    public DateTime DisposedAt { get; set; }
    public string LeadStatus { get; set; } = string.Empty;
    public int CallAttempts { get; set; }
    public int EmailAttempts { get; set; }
    
    // All lead data fields parsed
    public Dictionary<string, string?> AllLeadFields { get; set; } = new();
}

public class QueueStatusDto
{
    public Guid CampaignId { get; set; }
    public int EmailQueueCount { get; set; }
    public int VoiceQueueCount { get; set; }
    public DateTime? LastProcessedAt { get; set; }
    public DateTime? NextScheduledAt { get; set; }
    public DateTime LastUpdated { get; set; }
}

public class AgentPerformanceDto
{
    public Guid AgentId { get; set; }
    public string AgentName { get; set; } = string.Empty;
    public bool IsOnline { get; set; }
    public int TotalCallsHandled { get; set; }
    public int SuccessfulDispositions { get; set; }
    public int FailedDispositions { get; set; }
    public double AverageCallDuration { get; set; }
    public DateTime? LastActivityAt { get; set; }
}

public class SupervisorDashboardDto
{
    public List<AgentPerformanceDto> TeamPerformance { get; set; } = new();
    public int OnlineAgentCount { get; set; }
    public int OfflineAgentCount { get; set; }
    public int TotalCallsToday { get; set; }
    public int SuccessfulCallsToday { get; set; }
}

public class DashboardSummaryDto
{
    public int TotalCampaigns { get; set; }
    public int ActiveCampaigns { get; set; }
    public int TotalLeads { get; set; }
    public int ProcessedLeads { get; set; }
    public int PendingLeads { get; set; }
    public int? TotalAgents { get; set; }
    public int? ActiveAgents { get; set; }
    public List<CampaignStatsDto> CampaignStats { get; set; } = new();
    public ChannelDistributionDto? ChannelDistribution { get; set; }
}

public class ChannelDistributionDto
{
    public int EmailLeads { get; set; }
    public int VoiceLeads { get; set; }
    public int BothChannelsLeads { get; set; }
    public int TotalLeads { get; set; }
}

public class DailyTrendDto
{
    public DateTime Date { get; set; }
    public int VoiceDialed { get; set; }
    public int VoiceConnected { get; set; }
    public int VoiceDisposed { get; set; }
    public int EmailSent { get; set; }
    public int EmailDelivered { get; set; }
    public int EmailFailed { get; set; }
}

public class CampaignTrendsDto
{
    public List<DailyTrendDto> DailyTrends { get; set; } = new();
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public List<Guid> CampaignIds { get; set; } = new();
}

public class DispositionStatsDto
{
    public string DispositionCode { get; set; } = string.Empty;
    public string DispositionName { get; set; } = string.Empty;
    public int Count { get; set; }
    public double Percentage { get; set; }
    public bool IsPositive { get; set; }
}

public class DispositionBreakdownDto
{
    public List<DispositionStatsDto> Dispositions { get; set; } = new();
    public int TotalDispositions { get; set; }
    public int PositiveCount { get; set; }
    public int NegativeCount { get; set; }
    public int CallbackCount { get; set; }
    public double PositiveRate => TotalDispositions > 0 ? Math.Round((double)PositiveCount / TotalDispositions * 100, 1) : 0;
}

