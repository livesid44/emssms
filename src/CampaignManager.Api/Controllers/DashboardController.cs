using System.Security.Claims;
using CampaignManager.Api.Services;
using CampaignManager.Data.Repositories;
using CampaignManager.Shared.DTOs;
using CampaignManager.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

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
