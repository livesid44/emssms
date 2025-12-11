using System.Security.Claims;
using CampaignManager.Api.Services;
using CampaignManager.Data.Repositories;
using CampaignManager.Shared.DTOs;
using CampaignManager.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ClosedXML.Excel;
using System.Text;

namespace CampaignManager.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class DashboardController : ControllerBase
{
    private readonly IDashboardService _dashboardService;
    private readonly IUnitOfWork _unitOfWork;

    public DashboardController(IDashboardService dashboardService, IUnitOfWork unitOfWork)
    {
        _dashboardService = dashboardService;
        _unitOfWork = unitOfWork;
    }

    [HttpGet("summary")]
    public async Task<ActionResult<DashboardSummaryDto>> GetSummary()
    {
        var projectId = await GetCurrentProjectIdAsync();
        if (projectId == null)
        {
            return BadRequest("Project context required");
        }

        var result = await _dashboardService.GetDashboardSummaryAsync(projectId.Value);
        return Ok(result);
    }

    [HttpGet("supervisor")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,Supervisor")]
    public async Task<ActionResult<SupervisorDashboardDto>> GetSupervisorDashboard()
    {
        var userId = GetCurrentUserId();
        if (userId == null)
        {
            return Unauthorized();
        }

        var result = await _dashboardService.GetSupervisorDashboardAsync(userId.Value);
        return Ok(result);
    }

    [HttpGet("agent-performance")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,Supervisor")]
    public async Task<ActionResult<List<AgentPerformanceDto>>> GetAgentPerformance()
    {
        var userId = GetCurrentUserId();
        if (userId == null)
        {
            return Unauthorized();
        }

        var result = await _dashboardService.GetAgentPerformanceAsync(userId.Value);
        return Ok(result);
    }

    /// <summary>
    /// Get performance dashboard with agent/supervisor metrics, charts, and filters
    /// </summary>
    [HttpGet("performance")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,CampaignAdmin,Supervisor")]
    public async Task<ActionResult<PerformanceDashboardDto>> GetPerformanceDashboard(
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] Guid? campaignId,
        [FromQuery] Guid? supervisorId,
        [FromQuery] Guid? agentId)
    {
        try
        {
            var projectId = await GetCurrentProjectIdAsync();
            if (projectId == null)
            {
                return BadRequest("Project context required");
            }

            var result = await _dashboardService.GetPerformanceDashboardAsync(
                projectId.Value, fromDate, toDate, campaignId, supervisorId, agentId);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = $"Failed to load performance data: {ex.Message}" });
        }
    }

    /// <summary>
    /// Get supervisors list for filter dropdown
    /// </summary>
    [HttpGet("supervisors")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,CampaignAdmin,Supervisor")]
    public async Task<ActionResult<List<object>>> GetSupervisors()
    {
        var projectId = await GetCurrentProjectIdAsync();
        if (projectId == null)
        {
            return BadRequest("Project context required");
        }

        var supervisors = await _unitOfWork.Repository<User>()
            .Query()
            .Where(u => u.ProjectId == projectId && 
                       (u.Role == UserRole.Supervisor || u.Role == UserRole.SubAdmin))
            .Select(u => new { u.Id, Name = u.FirstName + " " + u.LastName, u.Email })
            .ToListAsync();

        return Ok(supervisors);
    }

    /// <summary>
    /// Get agents list for filter dropdown
    /// </summary>
    [HttpGet("agents")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,CampaignAdmin,Supervisor")]
    public async Task<ActionResult<List<object>>> GetAgents([FromQuery] Guid? supervisorId)
    {
        var projectId = await GetCurrentProjectIdAsync();
        if (projectId == null)
        {
            return BadRequest("Project context required");
        }

        var query = _unitOfWork.Repository<User>()
            .Query()
            .Where(u => u.ProjectId == projectId && u.Role == UserRole.Agent);

        if (supervisorId.HasValue)
        {
            query = query.Where(u => u.SupervisorId == supervisorId);
        }

        var agents = await query
            .Select(u => new { u.Id, Name = u.FirstName + " " + u.LastName, u.Email, u.SupervisorId })
            .ToListAsync();

        return Ok(agents);
    }

    /// <summary>
    /// Export dispositions with lead data to Excel
    /// </summary>
    [HttpGet("export")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,CampaignAdmin,Supervisor")]
    public async Task<IActionResult> ExportData(
        [FromQuery] Guid? campaignId,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] string format = "excel")
    {
        try
        {
            var projectId = await GetCurrentProjectIdAsync();
            if (projectId == null)
            {
                return BadRequest("Project context required");
            }

            var data = await _dashboardService.GetExportDataAsync(projectId.Value, campaignId, fromDate, toDate);

            if (format == "csv")
            {
                return ExportToCsv(data);
            }
            else
            {
                return ExportToExcel(data);
            }
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = $"Export failed: {ex.Message}" });
        }
    }

    private IActionResult ExportToExcel(List<ExportDispositionDto> data)
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("Dispositions");

        // Collect all unique lead field names from all records
        var allLeadFieldNames = new HashSet<string>();
        foreach (var d in data)
        {
            foreach (var fieldName in d.AllLeadFields.Keys)
            {
                allLeadFieldNames.Add(fieldName);
            }
        }
        var sortedLeadFields = allLeadFieldNames.OrderBy(f => f).ToList();

        // Build headers - fixed columns first, then all lead fields
        var headers = new List<string> {
            "Lead ID", "Campaign", "Disposition", "Sub-Disposition", "Disposed By", 
            "Comments", "Callback DateTime", "Disposed At", 
            "Lead Status", "Call Attempts", "Email Attempts"
        };
        
        // Add all lead field columns
        headers.AddRange(sortedLeadFields);

        for (int i = 0; i < headers.Count; i++)
        {
            worksheet.Cell(1, i + 1).Value = headers[i];
            worksheet.Cell(1, i + 1).Style.Font.Bold = true;
            worksheet.Cell(1, i + 1).Style.Fill.BackgroundColor = XLColor.LightGray;
        }

        // Data rows
        for (int row = 0; row < data.Count; row++)
        {
            var d = data[row];
            int col = 1;
            
            worksheet.Cell(row + 2, col++).Value = d.LeadId.ToString();
            worksheet.Cell(row + 2, col++).Value = d.CampaignName;
            worksheet.Cell(row + 2, col++).Value = d.DispositionName;
            worksheet.Cell(row + 2, col++).Value = d.SubDisposition ?? "";
            worksheet.Cell(row + 2, col++).Value = d.DisposedBy ?? "";
            worksheet.Cell(row + 2, col++).Value = d.Comments ?? "";
            worksheet.Cell(row + 2, col++).Value = d.CallbackDateTime?.ToString("yyyy-MM-dd HH:mm") ?? "";
            worksheet.Cell(row + 2, col++).Value = d.DisposedAt.ToString("yyyy-MM-dd HH:mm:ss");
            worksheet.Cell(row + 2, col++).Value = d.LeadStatus;
            worksheet.Cell(row + 2, col++).Value = d.CallAttempts;
            worksheet.Cell(row + 2, col++).Value = d.EmailAttempts;
            
            // Add all lead field values
            foreach (var fieldName in sortedLeadFields)
            {
                var value = d.AllLeadFields.TryGetValue(fieldName, out var val) ? val : "";
                worksheet.Cell(row + 2, col++).Value = value ?? "";
            }
        }

        // Auto-fit columns
        worksheet.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;

        var fileName = $"dispositions_export_{DateTime.UtcNow:yyyyMMdd_HHmmss}.xlsx";
        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    private IActionResult ExportToCsv(List<ExportDispositionDto> data)
    {
        var sb = new StringBuilder();
        
        // Collect all unique lead field names from all records
        var allLeadFieldNames = new HashSet<string>();
        foreach (var d in data)
        {
            foreach (var fieldName in d.AllLeadFields.Keys)
            {
                allLeadFieldNames.Add(fieldName);
            }
        }
        var sortedLeadFields = allLeadFieldNames.OrderBy(f => f).ToList();
        
        // Build headers
        var headers = new List<string> {
            "Lead ID", "Campaign", "Disposition", "Sub-Disposition", "Disposed By", 
            "Comments", "Callback DateTime", "Disposed At", 
            "Lead Status", "Call Attempts", "Email Attempts"
        };
        headers.AddRange(sortedLeadFields);
        
        sb.AppendLine(string.Join(",", headers.Select(h => $"\"{h}\"")));

        // Data rows
        foreach (var d in data)
        {
            var values = new List<string>
            {
                $"\"{d.LeadId}\"",
                $"\"{d.CampaignName}\"",
                $"\"{d.DispositionName}\"",
                $"\"{d.SubDisposition ?? ""}\"",
                $"\"{d.DisposedBy ?? ""}\"",
                $"\"{(d.Comments ?? "").Replace("\"", "\"\"")}\"",
                $"\"{d.CallbackDateTime?.ToString("yyyy-MM-dd HH:mm") ?? ""}\"",
                $"\"{d.DisposedAt:yyyy-MM-dd HH:mm:ss}\"",
                $"\"{d.LeadStatus}\"",
                d.CallAttempts.ToString(),
                d.EmailAttempts.ToString()
            };
            
            // Add all lead field values
            foreach (var fieldName in sortedLeadFields)
            {
                var value = d.AllLeadFields.TryGetValue(fieldName, out var val) ? val : "";
                values.Add($"\"{(value ?? "").Replace("\"", "\"\"")}\"");
            }
            
            sb.AppendLine(string.Join(",", values));
        }

        var fileName = $"dispositions_export_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv";
        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", fileName);
    }

    private Guid? GetCurrentUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim != null && Guid.TryParse(userIdClaim.Value, out var userId))
        {
            return userId;
        }
        return null;
    }
    
    /// <summary>
    /// Get tenant usage metrics for SuperAdmin (tenant count and usage stats)
    /// </summary>
    [HttpGet("tenant-usage")]
    [Authorize(Roles = "SuperAdmin")]
    public async Task<ActionResult<object>> GetTenantUsage()
    {
        try
        {
            var projects = await _unitOfWork.Repository<Project>()
                .Query()
                .OrderBy(p => p.Name)
                .ToListAsync();
            
            var tenantInfoList = new List<object>();
            
            foreach (var project in projects)
            {
                // Get campaign count
                var campaignCount = await _unitOfWork.Repository<Campaign>()
                    .Query()
                    .Where(c => c.ProjectId == project.Id)
                    .CountAsync();
                
                // Get user count
                var userCount = await _unitOfWork.Repository<User>()
                    .Query()
                    .Where(u => u.ProjectId == project.Id)
                    .CountAsync();
                
                // Get lead count
                var leadCount = await _unitOfWork.Repository<CampaignLead>()
                    .Query()
                    .Where(l => l.Campaign.ProjectId == project.Id)
                    .CountAsync();
                
                tenantInfoList.Add(new
                {
                    Id = project.Id,
                    Name = project.Name,
                    CampaignCount = campaignCount,
                    UserCount = userCount,
                    LeadCount = leadCount,
                    IsActive = true // You can add actual status logic here
                });
            }
            
            return Ok(new
            {
                Count = projects.Count,
                Tenants = tenantInfoList
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { message = $"Error loading tenant usage: {ex.Message}" });
        }
    }

    [HttpGet("trends")]
    public async Task<ActionResult<CampaignTrendsDto>> GetCampaignTrends(
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] string? campaignIds)
    {
        var projectId = await GetCurrentProjectIdAsync();
        if (projectId == null)
        {
            return BadRequest("Project context required");
        }

        // Parse campaign IDs if provided
        List<Guid>? selectedCampaignIds = null;
        if (!string.IsNullOrWhiteSpace(campaignIds))
        {
            selectedCampaignIds = campaignIds
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(id => Guid.TryParse(id.Trim(), out var guid) ? guid : Guid.Empty)
                .Where(id => id != Guid.Empty)
                .ToList();
        }

        var result = await _dashboardService.GetCampaignTrendsAsync(
            projectId.Value, 
            fromDate, 
            toDate, 
            selectedCampaignIds);

        return Ok(result);
    }

    [HttpGet("dispositions/breakdown")]
    public async Task<ActionResult<DispositionBreakdownDto>> GetDispositionBreakdown(
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] string? campaignIds)
    {
        var projectId = await GetCurrentProjectIdAsync();
        if (projectId == null)
        {
            return BadRequest("Project context required");
        }

        // Parse campaign IDs if provided
        List<Guid>? selectedCampaignIds = null;
        if (!string.IsNullOrWhiteSpace(campaignIds))
        {
            selectedCampaignIds = campaignIds
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(id => Guid.TryParse(id.Trim(), out var guid) ? guid : Guid.Empty)
                .Where(id => id != Guid.Empty)
                .ToList();
        }

        var result = await _dashboardService.GetDispositionBreakdownAsync(
            projectId.Value, 
            fromDate, 
            toDate, 
            selectedCampaignIds);

        return Ok(result);
    }

    /// <summary>
    /// Gets the current user's project ID. For SuperAdmin users,
    /// checks for X-Project-Id header for tenant selection.
    /// </summary>
    private async Task<Guid?> GetCurrentProjectIdAsync()
    {
        // For SuperAdmin, check for X-Project-Id header (tenant selection)
        var roleClaim = User.FindFirst(ClaimTypes.Role);
        if (roleClaim?.Value == "SuperAdmin")
        {
            // Check header first
            if (Request.Headers.TryGetValue("X-Project-Id", out var headerValue) && 
                Guid.TryParse(headerValue.FirstOrDefault(), out var headerProjectId))
            {
                return headerProjectId;
            }
            
            // Fallback to first available project
            var firstProject = await _unitOfWork.Repository<Project>()
                .Query()
                .OrderBy(p => p.CreatedAt)
                .FirstOrDefaultAsync();
            
            return firstProject?.Id;
        }

        // For other users, get from JWT claim
        var projectIdClaim = User.FindFirst("ProjectId");
        if (projectIdClaim != null && Guid.TryParse(projectIdClaim.Value, out var projectId))
        {
            return projectId;
        }
        return null;
    }
}
