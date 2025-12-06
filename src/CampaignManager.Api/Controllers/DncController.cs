using CampaignManager.Data.Repositories;
using CampaignManager.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace CampaignManager.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class DncController : ControllerBase
{
    private readonly IUnitOfWork _unitOfWork;

    public DncController(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    private Guid GetCurrentProjectId()
    {
        // Check X-Project-Id header first
        if (Request.Headers.TryGetValue("X-Project-Id", out var headerValue) && 
            Guid.TryParse(headerValue.FirstOrDefault(), out var headerProjectId))
        {
            return headerProjectId;
        }
        
        var projectIdClaim = User.FindFirst("ProjectId")?.Value;
        return Guid.TryParse(projectIdClaim, out var projectId) ? projectId : Guid.Empty;
    }

    private Guid GetCurrentUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.TryParse(userIdClaim, out var userId) ? userId : Guid.Empty;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<DncEntry>>> GetAll([FromQuery] Guid? campaignId = null, [FromQuery] string? search = null)
    {
        var projectId = GetCurrentProjectId();
        if (projectId == Guid.Empty)
            return BadRequest("Project ID is required");

        var entries = await _unitOfWork.Repository<DncEntry>()
            .FindAsync(e => e.ProjectId == projectId && e.IsActive);

        if (campaignId.HasValue)
        {
            entries = entries.Where(e => e.CampaignId == campaignId.Value || e.Scope == "Tenant");
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            entries = entries.Where(e => e.Value.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        return Ok(entries.OrderByDescending(e => e.CreatedAt));
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<DncEntry>> GetById(Guid id)
    {
        var entry = await _unitOfWork.Repository<DncEntry>().GetByIdAsync(id);
        if (entry == null)
            return NotFound();

        return Ok(entry);
    }

    [HttpPost]
    public async Task<ActionResult<DncEntry>> Create([FromBody] DncEntry entry)
    {
        var projectId = GetCurrentProjectId();
        if (projectId == Guid.Empty)
            return BadRequest("Project ID is required");

        entry.Id = Guid.NewGuid();
        entry.ProjectId = projectId;
        entry.CreatedBy = GetCurrentUserId();
        entry.CreatedAt = DateTime.UtcNow;

        await _unitOfWork.Repository<DncEntry>().AddAsync(entry);
        await _unitOfWork.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = entry.Id }, entry);
    }

    [HttpPost("bulk")]
    public async Task<ActionResult<BulkDncResult>> BulkCreate([FromBody] BulkDncRequest request)
    {
        var projectId = GetCurrentProjectId();
        if (projectId == Guid.Empty)
            return BadRequest("Project ID is required");

        var userId = GetCurrentUserId();
        var result = new BulkDncResult();

        // Get existing entries to check for duplicates
        var existingEntries = await _unitOfWork.Repository<DncEntry>()
            .FindAsync(e => e.ProjectId == projectId && e.IsActive);
        var existingValues = existingEntries.Select(e => e.Value.ToLower()).ToHashSet();

        foreach (var value in request.Values)
        {
            var trimmedValue = value.Trim();
            if (string.IsNullOrWhiteSpace(trimmedValue))
                continue;

            if (existingValues.Contains(trimmedValue.ToLower()))
            {
                result.Duplicates++;
                continue;
            }

            var entry = new DncEntry
            {
                Id = Guid.NewGuid(),
                ProjectId = projectId,
                CampaignId = request.CampaignId,
                Value = trimmedValue,
                Type = request.Type ?? "Email",
                Scope = request.Scope ?? "Tenant",
                Source = request.Source ?? "Bulk Upload",
                Reason = request.Reason,
                CreatedBy = userId,
                CreatedAt = DateTime.UtcNow
            };

            await _unitOfWork.Repository<DncEntry>().AddAsync(entry);
            existingValues.Add(trimmedValue.ToLower());
            result.Added++;
        }

        await _unitOfWork.SaveChangesAsync();
        result.Total = request.Values.Count();

        return Ok(result);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var entry = await _unitOfWork.Repository<DncEntry>().GetByIdAsync(id);
        if (entry == null)
            return NotFound();

        entry.IsActive = false;
        _unitOfWork.Repository<DncEntry>().Update(entry);
        await _unitOfWork.SaveChangesAsync();

        return NoContent();
    }

    [HttpGet("check")]
    public async Task<ActionResult<bool>> CheckDnc([FromQuery] string value, [FromQuery] Guid? campaignId = null)
    {
        var projectId = GetCurrentProjectId();
        if (projectId == Guid.Empty)
            return BadRequest("Project ID is required");

        var normalizedValue = value.Trim().ToLower();
        var entries = await _unitOfWork.Repository<DncEntry>()
            .FindAsync(e => e.ProjectId == projectId && 
                           e.IsActive && 
                           e.Value.ToLower() == normalizedValue);

        var isDnc = entries.Any(e => e.Scope == "Tenant" || e.CampaignId == campaignId);
        return Ok(isDnc);
    }
}

public class BulkDncRequest
{
    public IEnumerable<string> Values { get; set; } = new List<string>();
    public Guid? CampaignId { get; set; }
    public string? Type { get; set; }
    public string? Scope { get; set; }
    public string? Source { get; set; }
    public string? Reason { get; set; }
}

public class BulkDncResult
{
    public int Total { get; set; }
    public int Added { get; set; }
    public int Duplicates { get; set; }
}
