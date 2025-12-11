using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using CampaignManager.Data.Repositories;
using CampaignManager.Shared.Models;
using CampaignManager.Shared.DTOs;
using Microsoft.EntityFrameworkCore;

namespace CampaignManager.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class SchedulerController : ControllerBase
{
    private readonly IUnitOfWork _unitOfWork;

    public SchedulerController(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    /// <summary>
    /// Get all scheduler logs, optionally filtered by campaign
    /// </summary>
    [HttpGet("logs")]
    public async Task<ActionResult<ApiResponse<List<SchedulerLogResponse>>>> GetLogs(
        [FromQuery] Guid? campaignId = null,
        [FromQuery] string? channel = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100)
    {
        var query = _unitOfWork.Repository<SchedulerLog>()
            .Query()
            .OrderByDescending(l => l.CreatedAt)
            .AsQueryable();
        
        if (campaignId.HasValue)
        {
            query = query.Where(l => l.CampaignId == campaignId.Value);
        }
        
        if (!string.IsNullOrEmpty(channel))
        {
            query = query.Where(l => l.Channel == channel);
        }
        
        var logs = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(l => new SchedulerLogResponse
            {
                Id = l.Id,
                CampaignId = l.CampaignId,
                LeadId = l.LeadId,
                LogType = l.LogType.ToString(),
                Channel = l.Channel,
                Status = l.Status,
                Message = l.Message,
                Details = l.Details,
                CreatedAt = l.CreatedAt
            })
            .ToListAsync();
        
        return Ok(new ApiResponse<List<SchedulerLogResponse>>
        {
            Success = true,
            Data = logs
        });
    }

    public class SchedulerLogResponse
    {
        public Guid Id { get; set; }
        public Guid CampaignId { get; set; }
        public Guid? LeadId { get; set; }
        public string LogType { get; set; } = string.Empty;
        public string Channel { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string? Message { get; set; }
        public string? Details { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
