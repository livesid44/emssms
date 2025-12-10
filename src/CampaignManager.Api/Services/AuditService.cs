using CampaignManager.Data.Repositories;
using CampaignManager.Shared.Models;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;
using System.Text.Json;

namespace CampaignManager.Api.Services;

public interface IAuditService
{
    Task LogAsync(string action, string entityType, Guid? entityId = null, string? entityName = null, 
        object? oldValues = null, object? newValues = null, string? description = null);
    Task LogLoginAsync(Guid userId, string userEmail, string userRole, bool success);
    Task LogLogoutAsync(Guid userId, string userEmail, string userRole);
}

public class AuditService : IAuditService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public AuditService(IUnitOfWork unitOfWork, IHttpContextAccessor httpContextAccessor)
    {
        _unitOfWork = unitOfWork;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task LogAsync(string action, string entityType, Guid? entityId = null, string? entityName = null,
        object? oldValues = null, object? newValues = null, string? description = null)
    {
        try
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext == null) return;

            var user = httpContext.User;
            var projectId = GetProjectId(httpContext);
            var userId = GetUserId(user);
            var userEmail = user.FindFirst(ClaimTypes.Email)?.Value;
            var userRole = user.FindFirst(ClaimTypes.Role)?.Value;

            var auditLog = new AuditLog
            {
                Id = Guid.NewGuid(),
                ProjectId = projectId,
                UserId = userId,
                UserEmail = userEmail,
                UserRole = userRole,
                Action = action,
                EntityType = entityType,
                EntityId = entityId,
                EntityName = entityName,
                OldValues = oldValues != null ? JsonSerializer.Serialize(oldValues) : null,
                NewValues = newValues != null ? JsonSerializer.Serialize(newValues) : null,
                IpAddress = httpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = httpContext.Request.Headers["User-Agent"].FirstOrDefault(),
                Timestamp = DateTime.UtcNow,
                Description = description
            };

            await _unitOfWork.Repository<AuditLog>().AddAsync(auditLog);
            await _unitOfWork.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            // Log error but don't throw - audit logging should not break the application
            Console.WriteLine($"Audit logging failed: {ex.Message}");
        }
    }

    public async Task LogLoginAsync(Guid userId, string userEmail, string userRole, bool success)
    {
        try
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext == null) return;

            var projectId = GetProjectIdFromLoginRequest();

            var auditLog = new AuditLog
            {
                Id = Guid.NewGuid(),
                ProjectId = projectId,
                UserId = userId,
                UserEmail = userEmail,
                UserRole = userRole,
                Action = success ? "Login" : "LoginFailed",
                EntityType = "User",
                EntityId = userId,
                EntityName = userEmail,
                IpAddress = httpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = httpContext.Request.Headers["User-Agent"].FirstOrDefault(),
                Timestamp = DateTime.UtcNow,
                Description = success ? "User logged in successfully" : "User login failed"
            };

            await _unitOfWork.Repository<AuditLog>().AddAsync(auditLog);
            await _unitOfWork.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Login audit logging failed: {ex.Message}");
        }
    }

    public async Task LogLogoutAsync(Guid userId, string userEmail, string userRole)
    {
        try
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext == null) return;

            var projectId = GetProjectId(httpContext);

            var auditLog = new AuditLog
            {
                Id = Guid.NewGuid(),
                ProjectId = projectId,
                UserId = userId,
                UserEmail = userEmail,
                UserRole = userRole,
                Action = "Logout",
                EntityType = "User",
                EntityId = userId,
                EntityName = userEmail,
                IpAddress = httpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = httpContext.Request.Headers["User-Agent"].FirstOrDefault(),
                Timestamp = DateTime.UtcNow,
                Description = "User logged out"
            };

            await _unitOfWork.Repository<AuditLog>().AddAsync(auditLog);
            await _unitOfWork.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Logout audit logging failed: {ex.Message}");
        }
    }

    private Guid GetProjectId(HttpContext httpContext)
    {
        // Try X-Project-Id header first
        if (httpContext.Request.Headers.TryGetValue("X-Project-Id", out var headerValue) &&
            Guid.TryParse(headerValue.FirstOrDefault(), out var headerProjectId))
        {
            return headerProjectId;
        }

        // Try user claim
        var projectIdClaim = httpContext.User.FindFirst("ProjectId")?.Value;
        if (Guid.TryParse(projectIdClaim, out var projectId))
        {
            return projectId;
        }

        return Guid.Empty;
    }

    private Guid GetProjectIdFromLoginRequest()
    {
        var httpContext = _httpContextAccessor.HttpContext;
        if (httpContext == null) return Guid.Empty;

        // For login requests, we might need to extract from request body or use a default
        // For now, return Empty - this will be filled by login logic
        return Guid.Empty;
    }

    private Guid? GetUserId(ClaimsPrincipal user)
    {
        var userIdClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.TryParse(userIdClaim, out var userId) ? userId : null;
    }
}
