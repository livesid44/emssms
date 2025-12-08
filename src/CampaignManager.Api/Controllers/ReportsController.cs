using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using CampaignManager.Data.Repositories;
using CampaignManager.Shared.Models;
using CampaignManager.Shared.DTOs;
using CampaignManager.Api.Services;
using System.Text.Json;

namespace CampaignManager.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ReportsController : ControllerBase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDashboardService _dashboardService;
    private readonly ILogger<ReportsController> _logger;

    public ReportsController(IUnitOfWork unitOfWork, IDashboardService dashboardService, ILogger<ReportsController> logger)
    {
        _unitOfWork = unitOfWork;
        _dashboardService = dashboardService;
        _logger = logger;
    }

    private Guid GetCurrentProjectId()
    {
        if (Request.Headers.TryGetValue("X-Project-Id", out var headerProjectId) &&
            Guid.TryParse(headerProjectId.FirstOrDefault(), out var parsedHeaderId))
        {
            return parsedHeaderId;
        }

        var projectClaim = User.FindFirst("ProjectId")?.Value;
        return Guid.TryParse(projectClaim, out var projectId) ? projectId : Guid.Empty;
    }

    /// <summary>
    /// Get export preview data (dispositions with lead information)
    /// </summary>
    [HttpGet("export-preview")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,CampaignAdmin,Supervisor")]
    public async Task<ActionResult<List<ExportDispositionDto>>> GetExportPreview(
        [FromQuery] Guid? campaignId,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate)
    {
        try
        {
            var projectId = GetCurrentProjectId();
            if (projectId == Guid.Empty)
            {
                return BadRequest("Project context required");
            }

            var data = await _dashboardService.GetExportDataAsync(projectId, campaignId, fromDate, toDate);
            return Ok(data);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting export preview");
            return StatusCode(500, new { error = $"Export preview failed: {ex.Message}" });
        }
    }

    // POST: api/reports/generate
    [HttpPost("generate")]
    public async Task<ActionResult<ReportResult>> GenerateReport([FromBody] ReportRequest request)
    {
        try
        {
            var projectId = GetCurrentProjectId();
            var result = new ReportResult
            {
                Columns = new List<string>(),
                Rows = new List<Dictionary<string, object?>>()
            };

            // Build selected columns
            var allColumns = new List<string>();
            
            foreach (var table in request.Tables ?? new List<string>())
            {
                var tableColumns = request.Columns?.Where(c => c.StartsWith($"{table}."))
                    .Select(c => c.Substring(table.Length + 1))
                    .ToList() ?? new List<string>();

                if (!tableColumns.Any())
                {
                    // Use default columns for table
                    tableColumns = GetDefaultColumns(table);
                }

                foreach (var col in tableColumns)
                {
                    allColumns.Add($"{table}.{col}");
                }
            }

            result.Columns = allColumns;

            // Fetch data from each table
            if (request.Tables?.Contains("Campaigns") == true)
            {
                var campaigns = await _unitOfWork.Repository<Campaign>()
                    .FindAsync(c => projectId == Guid.Empty || c.ProjectId == projectId);
                
                if (request.CampaignId.HasValue && request.CampaignId != Guid.Empty)
                {
                    campaigns = campaigns.Where(c => c.Id == request.CampaignId.Value);
                }
                
                foreach (var c in campaigns)
                {
                    var row = new Dictionary<string, object?>
                    {
                        ["Campaigns.Name"] = c.Name,
                        ["Campaigns.Status"] = c.Status.ToString(),
                        ["Campaigns.Description"] = c.Description,
                        ["Campaigns.Channels"] = c.Channels.ToString(),
                        ["Campaigns.IsSchedulerEnabled"] = c.IsSchedulerEnabled,
                        ["Campaigns.CreatedAt"] = c.CreatedAt
                    };
                    result.Rows.Add(row);
                }
            }

            if (request.Tables?.Contains("Leads") == true)
            {
                var leads = await _unitOfWork.Repository<CampaignLead>().GetAllAsync();
                
                // Filter by campaign if specified
                if (request.CampaignId.HasValue && request.CampaignId != Guid.Empty)
                {
                    leads = leads.Where(l => l.CampaignId == request.CampaignId.Value);
                }
                
                // Filter by date range
                if (request.StartDate.HasValue)
                {
                    leads = leads.Where(l => l.CreatedAt >= request.StartDate.Value);
                }
                if (request.EndDate.HasValue)
                {
                    leads = leads.Where(l => l.CreatedAt <= request.EndDate.Value);
                }
                
                foreach (var l in leads.Take(1000)) // Limit to 1000 for performance
                {
                    var row = new Dictionary<string, object?>
                    {
                        ["Leads.Id"] = l.Id,
                        ["Leads.Data"] = l.Data,
                        ["Leads.CallStatus"] = l.CallStatus.ToString(),
                        ["Leads.EmailStatus"] = l.EmailStatus.ToString(),
                        ["Leads.Status"] = l.Status.ToString(),
                        ["Leads.CreatedAt"] = l.CreatedAt,
                        ["Leads.CallAttempts"] = l.CallAttempts,
                        ["Leads.EmailAttempts"] = l.EmailAttempts
                    };
                    result.Rows.Add(row);
                }
            }

            if (request.Tables?.Contains("Dispositions") == true)
            {
                var dispositions = await _unitOfWork.Repository<Disposition>().GetAllAsync();
                
                foreach (var d in dispositions)
                {
                    var row = new Dictionary<string, object?>
                    {
                        ["Dispositions.Name"] = d.Name,
                        ["Dispositions.Code"] = d.Code,
                        ["Dispositions.IsQualified"] = d.IsQualified,
                        ["Dispositions.RequiresCallback"] = d.RequiresCallback,
                        ["Dispositions.IsActive"] = d.IsActive
                    };
                    result.Rows.Add(row);
                }
            }

            if (request.Tables?.Contains("Users") == true)
            {
                var users = await _unitOfWork.Repository<User>()
                    .FindAsync(u => projectId == Guid.Empty || u.ProjectId == projectId);
                
                foreach (var u in users)
                {
                    var row = new Dictionary<string, object?>
                    {
                        ["Users.Email"] = u.Email,
                        ["Users.FirstName"] = u.FirstName,
                        ["Users.LastName"] = u.LastName,
                        ["Users.Role"] = u.Role.ToString(),
                        ["Users.IsActive"] = u.IsActive,
                        ["Users.CreatedAt"] = u.CreatedAt,
                        ["Users.LastLoginAt"] = u.LastLoginAt
                    };
                    result.Rows.Add(row);
                }
            }

            if (request.Tables?.Contains("SchedulerLogs") == true)
            {
                var logs = await _unitOfWork.Repository<SchedulerLog>().GetAllAsync();
                
                if (request.CampaignId.HasValue && request.CampaignId != Guid.Empty)
                {
                    logs = logs.Where(l => l.CampaignId == request.CampaignId.Value);
                }
                
                if (request.StartDate.HasValue)
                {
                    logs = logs.Where(l => l.CreatedAt >= request.StartDate.Value);
                }
                if (request.EndDate.HasValue)
                {
                    logs = logs.Where(l => l.CreatedAt <= request.EndDate.Value);
                }
                
                foreach (var l in logs.Take(500).OrderByDescending(l => l.CreatedAt))
                {
                    var row = new Dictionary<string, object?>
                    {
                        ["SchedulerLogs.LogType"] = l.LogType.ToString(),
                        ["SchedulerLogs.Channel"] = l.Channel,
                        ["SchedulerLogs.Status"] = l.Status,
                        ["SchedulerLogs.Message"] = l.Message,
                        ["SchedulerLogs.CreatedAt"] = l.CreatedAt
                    };
                    result.Rows.Add(row);
                }
            }

            result.TotalRows = result.Rows.Count;
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating report");
            return StatusCode(500, $"Error generating report: {ex.Message}");
        }
    }

    // GET: api/reports/tables
    [HttpGet("tables")]
    public ActionResult<List<TableInfo>> GetAvailableTables()
    {
        var tables = new List<TableInfo>
        {
            new() { Name = "Campaigns", DisplayName = "Campaigns", Columns = GetDefaultColumns("Campaigns") },
            new() { Name = "Leads", DisplayName = "Leads", Columns = GetDefaultColumns("Leads") },
            new() { Name = "Dispositions", DisplayName = "Dispositions", Columns = GetDefaultColumns("Dispositions") },
            new() { Name = "Users", DisplayName = "Users", Columns = GetDefaultColumns("Users") },
            new() { Name = "SchedulerLogs", DisplayName = "Scheduler Logs", Columns = GetDefaultColumns("SchedulerLogs") }
        };
        return Ok(tables);
    }

    private List<string> GetDefaultColumns(string tableName)
    {
        return tableName switch
        {
            "Campaigns" => new List<string> { "Name", "Status", "Description", "Channels", "IsSchedulerEnabled", "CreatedAt" },
            "Leads" => new List<string> { "Id", "Data", "CallStatus", "EmailStatus", "Status", "CreatedAt", "CallAttempts", "EmailAttempts" },
            "Dispositions" => new List<string> { "Name", "Code", "IsQualified", "RequiresCallback", "IsActive" },
            "Users" => new List<string> { "Email", "FirstName", "LastName", "Role", "IsActive", "CreatedAt", "LastLoginAt" },
            "SchedulerLogs" => new List<string> { "LogType", "Channel", "Status", "Message", "CreatedAt" },
            _ => new List<string>()
        };
    }
}

public class ReportRequest
{
    public List<string>? Tables { get; set; }
    public List<string>? Columns { get; set; }
    public Guid? CampaignId { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
}

public class ReportResult
{
    public List<string> Columns { get; set; } = new();
    public List<Dictionary<string, object?>> Rows { get; set; } = new();
    public int TotalRows { get; set; }
}

public class TableInfo
{
    public string Name { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public List<string> Columns { get; set; } = new();
}
