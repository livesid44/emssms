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

        // Headers
        var headers = new[] {
            "Lead ID", "Email", "Phone", "First Name", "Last Name", 
            "Campaign", "Disposition", "Sub-Disposition", "Disposed By", 
            "Comments", "Callback DateTime", "Disposed At", 
            "Lead Status", "Call Attempts", "Email Attempts"
        };

        for (int i = 0; i < headers.Length; i++)
        {
            worksheet.Cell(1, i + 1).Value = headers[i];
            worksheet.Cell(1, i + 1).Style.Font.Bold = true;
            worksheet.Cell(1, i + 1).Style.Fill.BackgroundColor = XLColor.LightGray;
        }

        // Data rows
        for (int row = 0; row < data.Count; row++)
        {
            var d = data[row];
            worksheet.Cell(row + 2, 1).Value = d.LeadId.ToString();
            worksheet.Cell(row + 2, 2).Value = d.Email ?? "";
            worksheet.Cell(row + 2, 3).Value = d.Phone ?? "";
            worksheet.Cell(row + 2, 4).Value = d.FirstName ?? "";
            worksheet.Cell(row + 2, 5).Value = d.LastName ?? "";
            worksheet.Cell(row + 2, 6).Value = d.CampaignName;
            worksheet.Cell(row + 2, 7).Value = d.DispositionName;
            worksheet.Cell(row + 2, 8).Value = d.SubDisposition ?? "";
            worksheet.Cell(row + 2, 9).Value = d.DisposedBy ?? "";
            worksheet.Cell(row + 2, 10).Value = d.Comments ?? "";
            worksheet.Cell(row + 2, 11).Value = d.CallbackDateTime?.ToString("yyyy-MM-dd HH:mm") ?? "";
            worksheet.Cell(row + 2, 12).Value = d.DisposedAt.ToString("yyyy-MM-dd HH:mm:ss");
            worksheet.Cell(row + 2, 13).Value = d.LeadStatus;
            worksheet.Cell(row + 2, 14).Value = d.CallAttempts;
            worksheet.Cell(row + 2, 15).Value = d.EmailAttempts;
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
        
        // Headers
        sb.AppendLine("Lead ID,Email,Phone,First Name,Last Name,Campaign,Disposition,Sub-Disposition,Disposed By,Comments,Callback DateTime,Disposed At,Lead Status,Call Attempts,Email Attempts");

        // Data rows
        foreach (var d in data)
        {
            sb.AppendLine($"\"{d.LeadId}\",\"{d.Email ?? ""}\",\"{d.Phone ?? ""}\",\"{d.FirstName ?? ""}\",\"{d.LastName ?? ""}\",\"{d.CampaignName}\",\"{d.DispositionName}\",\"{d.SubDisposition ?? ""}\",\"{d.DisposedBy ?? ""}\",\"{(d.Comments ?? "").Replace("\"", "\"\"")}\",\"{d.CallbackDateTime?.ToString("yyyy-MM-dd HH:mm") ?? ""}\",\"{d.DisposedAt:yyyy-MM-dd HH:mm:ss}\",\"{d.LeadStatus}\",{d.CallAttempts},{d.EmailAttempts}");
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
