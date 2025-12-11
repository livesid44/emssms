using System.Security.Claims;
using CampaignManager.Api.Services;
using CampaignManager.Shared.DTOs;
using CampaignManager.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampaignManager.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class LeadsController : ControllerBase
{
    private readonly ILeadService _leadService;

    public LeadsController(ILeadService leadService)
    {
        _leadService = leadService;
    }

    [HttpGet("{id:guid}")]
    [AllowAnonymous] // Allow agents to access via CTI popup
    public async Task<ActionResult<ApiResponse<LeadDto>>> GetById(Guid id)
    {
        var lead = await _leadService.GetByIdAsync(id);
        if (lead == null)
        {
            return NotFound(new ApiResponse<LeadDto> { Success = false, Message = $"Lead not found with ID: {id}" });
        }
        return Ok(new ApiResponse<LeadDto> { Success = true, Data = lead });
    }
    
    [HttpPost("{id:guid}/disposition")]
    public async Task<ActionResult<ApiResponse<bool>>> SaveDisposition(Guid id, [FromBody] SaveDispositionRequest request)
    {
        var userId = GetCurrentUserId();
        if (userId == null)
        {
            return Unauthorized();
        }

        var disposeRequest = new CreateDispositionRequest
        {
            DispositionCode = request.DispositionCode,
            Comments = request.Notes
        };
        
        var result = await _leadService.DisposeLeadAsync(id, userId.Value, disposeRequest);
        return Ok(new ApiResponse<bool> { Success = result.Success, Message = result.Message });
    }
    
    public class SaveDispositionRequest
    {
        public string DispositionCode { get; set; } = string.Empty;
        public string? Notes { get; set; }
    }

    [HttpPut("{id:guid}/status")]
    public async Task<ActionResult<ApiResponse<LeadDto>>> UpdateStatus(Guid id, [FromQuery] LeadStatus status)
    {
        var result = await _leadService.UpdateLeadStatusAsync(id, status);
        if (!result.Success)
        {
            return BadRequest(result);
        }
        return Ok(result);
    }

    [HttpPost("{id:guid}/dispose")]
    public async Task<ActionResult<ApiResponse<LeadDto>>> Dispose(Guid id, [FromBody] CreateDispositionRequest request)
    {
        var userId = GetCurrentUserId();
        if (userId == null)
        {
            return Unauthorized();
        }

        var result = await _leadService.DisposeLeadAsync(id, userId.Value, request);
        if (!result.Success)
        {
            return BadRequest(result);
        }
        return Ok(result);
    }
    
    /// <summary>
    /// Send an email to a lead using a template
    /// </summary>
    [HttpPost("{id:guid}/send-email")]
    public async Task<ActionResult<ApiResponse<bool>>> SendEmail(Guid id, [FromBody] SendEmailRequest request)
    {
        var agentId = GetCurrentUserId();
        var result = await _leadService.SendEmailToLeadAsync(id, request.TemplateId, agentId);
        return Ok(result);
    }
    
    public class SendEmailRequest
    {
        public string TemplateId { get; set; } = string.Empty;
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
}
