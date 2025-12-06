using CampaignManager.Data.Repositories;
using CampaignManager.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace CampaignManager.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AuditLogsController : ControllerBase
{
    private readonly IUnitOfWork _unitOfWork;

    public AuditLogsController(IUnitOfWork unitOfWork)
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

    private string GetCurrentUserRole()
    {
        return User.FindFirst(ClaimTypes.Role)?.Value ?? "";
    }

    [HttpGet]
    public async Task<ActionResult<AuditLogResponse>> GetAll([FromQuery] AuditLogFilter filter)
    {
        var userRole = GetCurrentUserRole();
        var projectId = GetCurrentProjectId();

        IEnumerable<AuditLog> logs;

        if (userRole == "SuperAdmin")
        {
            // SuperAdmin can see all or filter by tenant
            logs = filter.ProjectId.HasValue
                ? await _unitOfWork.Repository<AuditLog>().FindAsync(l => l.ProjectId == filter.ProjectId.Value)
                : await _unitOfWork.Repository<AuditLog>().GetAllAsync();
        }
        else
        {
            // SubAdmin and others can only see their tenant
            if (projectId == Guid.Empty)
                return BadRequest("Project ID is required");

            logs = await _unitOfWork.Repository<AuditLog>().FindAsync(l => l.ProjectId == projectId);
        }

        // Apply filters
        if (filter.UserId.HasValue)
        {
            logs = logs.Where(l => l.UserId == filter.UserId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Action))
        {
            logs = logs.Where(l => l.Action.Contains(filter.Action, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(filter.EntityType))
        {
            logs = logs.Where(l => l.EntityType.Contains(filter.EntityType, StringComparison.OrdinalIgnoreCase));
        }

        if (filter.StartDate.HasValue)
        {
            logs = logs.Where(l => l.Timestamp >= filter.StartDate.Value);
        }

        if (filter.EndDate.HasValue)
        {
            logs = logs.Where(l => l.Timestamp <= filter.EndDate.Value);
        }

        // Order and paginate
        var orderedLogs = logs.OrderByDescending(l => l.Timestamp).ToList();
        var totalCount = orderedLogs.Count;

        var page = filter.Page ?? 1;
        var pageSize = filter.PageSize ?? 50;
        var pagedLogs = orderedLogs.Skip((page - 1) * pageSize).Take(pageSize);

        return Ok(new AuditLogResponse
        {
            Logs = pagedLogs,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        });
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<AuditLog>> GetById(Guid id)
    {
        var log = await _unitOfWork.Repository<AuditLog>().GetByIdAsync(id);
        if (log == null)
            return NotFound();

        return Ok(log);
    }

    [HttpGet("actions")]
    public ActionResult<IEnumerable<string>> GetActionTypes()
    {
        var actions = new[]
        {
            "Login",
            "Logout",
            "Create",
            "Update",
            "Delete",
            "Export",
            "Import",
            "Upload",
            "Download",
            "Activate",
            "Deactivate",
            "PasswordChange",
            "PasswordReset"
        };

        return Ok(actions);
    }

    [HttpGet("entities")]
    public ActionResult<IEnumerable<string>> GetEntityTypes()
    {
        var entities = new[]
        {
            "User",
            "Project",
            "Campaign",
            "Lead",
            "Disposition",
            "EmailTemplate",
            "DncEntry",
            "Report",
            "Settings"
        };

        return Ok(entities);
    }

    [HttpPost]
    public async Task<ActionResult<AuditLog>> Create([FromBody] AuditLog log)
    {
        log.Id = Guid.NewGuid();
        log.Timestamp = DateTime.UtcNow;
        log.IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        log.UserAgent = Request.Headers["User-Agent"].FirstOrDefault();

        await _unitOfWork.Repository<AuditLog>().AddAsync(log);
        await _unitOfWork.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = log.Id }, log);
    }
}

public class AuditLogFilter
{
    public Guid? ProjectId { get; set; }
    public Guid? UserId { get; set; }
    public string? Action { get; set; }
    public string? EntityType { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public int? Page { get; set; }
    public int? PageSize { get; set; }
}

public class AuditLogResponse
{
    public IEnumerable<AuditLog> Logs { get; set; } = new List<AuditLog>();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}
