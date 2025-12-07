using System.Security.Claims;
using CampaignManager.Data.Context;
using CampaignManager.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace CampaignManager.Api.Services;

/// <summary>
/// Centralized service for Role-Based Access Control (RBAC) data filtering.
/// 
/// Access Levels:
/// - SuperAdmin: Full system access across all tenants
/// - SubAdmin: Full access within their tenant/project
/// - CampaignAdmin: Access to assigned campaigns only
/// - Supervisor: Access to their team's data (agents reporting to them)
/// - Agent: Access to their own data only
/// </summary>
public interface IDataAccessService
{
    /// <summary>
    /// Get the current user's ID from claims
    /// </summary>
    Guid? GetCurrentUserId(ClaimsPrincipal user);

    /// <summary>
    /// Get the current project/tenant ID
    /// </summary>
    Guid? GetCurrentProjectId(ClaimsPrincipal user, Microsoft.AspNetCore.Http.HttpRequest? request = null);

    /// <summary>
    /// Get the current user's role
    /// </summary>
    UserRole? GetCurrentUserRole(ClaimsPrincipal user);

    /// <summary>
    /// Get list of campaign IDs the user has access to
    /// </summary>
    Task<List<Guid>> GetAccessibleCampaignIdsAsync(Guid userId);

    /// <summary>
    /// Get list of user IDs the user can see (for supervisors - their team)
    /// </summary>
    Task<List<Guid>> GetAccessibleUserIdsAsync(Guid userId, UserRole role);

    /// <summary>
    /// Check if user has access to a specific campaign
    /// </summary>
    Task<bool> HasCampaignAccessAsync(Guid userId, Guid campaignId);

    /// <summary>
    /// Check if user has access to a specific lead
    /// </summary>
    Task<bool> HasLeadAccessAsync(Guid userId, Guid leadId);

    /// <summary>
    /// Filter campaigns query based on user's access level
    /// </summary>
    IQueryable<Campaign> FilterCampaigns(IQueryable<Campaign> query, Guid userId, UserRole role, Guid? projectId);

    /// <summary>
    /// Filter leads query based on user's access level
    /// </summary>
    IQueryable<CampaignLead> FilterLeads(IQueryable<CampaignLead> query, Guid userId, UserRole role, Guid? projectId);

    /// <summary>
    /// Filter dispositions query based on user's access level
    /// </summary>
    IQueryable<LeadDisposition> FilterDispositions(IQueryable<LeadDisposition> query, Guid userId, UserRole role, Guid? projectId);

    /// <summary>
    /// Filter users query based on user's access level
    /// </summary>
    IQueryable<User> FilterUsers(IQueryable<User> query, Guid userId, UserRole role, Guid? projectId);
}

public class DataAccessService : IDataAccessService
{
    private readonly CampaignDbContext _context;

    public DataAccessService(CampaignDbContext context)
    {
        _context = context;
    }

    public Guid? GetCurrentUserId(ClaimsPrincipal user)
    {
        var userIdClaim = user.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim != null && Guid.TryParse(userIdClaim.Value, out var userId))
        {
            return userId;
        }
        return null;
    }

    public Guid? GetCurrentProjectId(ClaimsPrincipal user, Microsoft.AspNetCore.Http.HttpRequest? request = null)
    {
        // First check header
        if (request != null && request.Headers.TryGetValue("X-Project-Id", out var projectIdHeader))
        {
            var headerValue = projectIdHeader.ToString();
            if (!string.IsNullOrEmpty(headerValue) && Guid.TryParse(headerValue, out var headerProjectId))
            {
                return headerProjectId;
            }
        }

        // Fallback to JWT claim
        var projectIdClaim = user.FindFirst("ProjectId");
        if (projectIdClaim != null && !string.IsNullOrEmpty(projectIdClaim.Value) && Guid.TryParse(projectIdClaim.Value, out var projectId))
        {
            return projectId;
        }
        return null;
    }

    public UserRole? GetCurrentUserRole(ClaimsPrincipal user)
    {
        var roleClaim = user.FindFirst(ClaimTypes.Role);
        if (roleClaim != null && Enum.TryParse<UserRole>(roleClaim.Value, out var role))
        {
            return role;
        }
        return null;
    }

    public async Task<List<Guid>> GetAccessibleCampaignIdsAsync(Guid userId)
    {
        var user = await _context.Users
            .Include(u => u.CampaignMappings)
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user == null) return new List<Guid>();

        switch (user.Role)
        {
            case UserRole.SuperAdmin:
                // SuperAdmin can access all campaigns
                return await _context.Campaigns.Select(c => c.Id).ToListAsync();

            case UserRole.SubAdmin:
                // SubAdmin can access all campaigns in their project
                return await _context.Campaigns
                    .Where(c => c.ProjectId == user.ProjectId)
                    .Select(c => c.Id)
                    .ToListAsync();

            case UserRole.CampaignAdmin:
                // CampaignAdmin can only access mapped campaigns
                return user.CampaignMappings.Select(m => m.CampaignId).ToList();

            case UserRole.Supervisor:
            case UserRole.Agent:
                // Supervisors and Agents access campaigns through their assignments
                // For now, return campaigns they have mappings to, or all in project if no mappings
                var mappedCampaigns = user.CampaignMappings.Select(m => m.CampaignId).ToList();
                if (mappedCampaigns.Any()) return mappedCampaigns;
                
                // Fallback to project campaigns
                return await _context.Campaigns
                    .Where(c => c.ProjectId == user.ProjectId)
                    .Select(c => c.Id)
                    .ToListAsync();

            default:
                return new List<Guid>();
        }
    }

    public async Task<List<Guid>> GetAccessibleUserIdsAsync(Guid userId, UserRole role)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null) return new List<Guid>();

        switch (role)
        {
            case UserRole.SuperAdmin:
                return await _context.Users.Select(u => u.Id).ToListAsync();

            case UserRole.SubAdmin:
            case UserRole.CampaignAdmin:
                return await _context.Users
                    .Where(u => u.ProjectId == user.ProjectId)
                    .Select(u => u.Id)
                    .ToListAsync();

            case UserRole.Supervisor:
                // Supervisor can see themselves and their subordinates
                var subordinates = await _context.Users
                    .Where(u => u.SupervisorId == userId)
                    .Select(u => u.Id)
                    .ToListAsync();
                subordinates.Add(userId);
                return subordinates;

            case UserRole.Agent:
                // Agent can only see themselves
                return new List<Guid> { userId };

            default:
                return new List<Guid>();
        }
    }

    public async Task<bool> HasCampaignAccessAsync(Guid userId, Guid campaignId)
    {
        var user = await _context.Users
            .Include(u => u.CampaignMappings)
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user == null) return false;

        switch (user.Role)
        {
            case UserRole.SuperAdmin:
                return true;

            case UserRole.SubAdmin:
                var campaign = await _context.Campaigns.FindAsync(campaignId);
                return campaign?.ProjectId == user.ProjectId;

            case UserRole.CampaignAdmin:
                return user.CampaignMappings.Any(m => m.CampaignId == campaignId);

            case UserRole.Supervisor:
            case UserRole.Agent:
                // Check if they have a mapping or if they're in the same project
                if (user.CampaignMappings.Any(m => m.CampaignId == campaignId)) return true;
                var camp = await _context.Campaigns.FindAsync(campaignId);
                return camp?.ProjectId == user.ProjectId;

            default:
                return false;
        }
    }

    public async Task<bool> HasLeadAccessAsync(Guid userId, Guid leadId)
    {
        var lead = await _context.CampaignLeads.FindAsync(leadId);
        if (lead == null) return false;

        var user = await _context.Users
            .Include(u => u.CampaignMappings)
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user == null) return false;

        switch (user.Role)
        {
            case UserRole.SuperAdmin:
                return true;

            case UserRole.SubAdmin:
                var campaign = await _context.Campaigns.FindAsync(lead.CampaignId);
                return campaign?.ProjectId == user.ProjectId;

            case UserRole.CampaignAdmin:
                return user.CampaignMappings.Any(m => m.CampaignId == lead.CampaignId);

            case UserRole.Supervisor:
                // Supervisor can access leads worked by their team
                var subordinateIds = await _context.Users
                    .Where(u => u.SupervisorId == userId)
                    .Select(u => u.Id)
                    .ToListAsync();
                subordinateIds.Add(userId);
                
                // Check if lead is assigned to supervisor or subordinates
                return lead.AssignedAgentId.HasValue && subordinateIds.Contains(lead.AssignedAgentId.Value);

            case UserRole.Agent:
                // Agent can only access leads assigned to them
                return lead.AssignedAgentId == userId;

            default:
                return false;
        }
    }

    public IQueryable<Campaign> FilterCampaigns(IQueryable<Campaign> query, Guid userId, UserRole role, Guid? projectId)
    {
        switch (role)
        {
            case UserRole.SuperAdmin:
                // SuperAdmin sees all campaigns (optionally filtered by selected project)
                if (projectId.HasValue)
                    return query.Where(c => c.ProjectId == projectId.Value);
                return query;

            case UserRole.SubAdmin:
                // SubAdmin sees all campaigns in their project
                if (projectId.HasValue)
                    return query.Where(c => c.ProjectId == projectId.Value);
                return query.Where(c => false); // No project = no access

            case UserRole.CampaignAdmin:
                // CampaignAdmin only sees mapped campaigns
                var campaignAdminMappings = _context.Set<UserCampaignMapping>()
                    .Where(m => m.UserId == userId)
                    .Select(m => m.CampaignId);
                return query.Where(c => campaignAdminMappings.Contains(c.Id));

            case UserRole.Supervisor:
            case UserRole.Agent:
                // Supervisors and Agents see campaigns they're mapped to, or all in project
                var userMappings = _context.Set<UserCampaignMapping>()
                    .Where(m => m.UserId == userId)
                    .Select(m => m.CampaignId);
                
                if (projectId.HasValue)
                {
                    // If they have mappings, use those; otherwise show project campaigns
                    return query.Where(c => 
                        userMappings.Contains(c.Id) || 
                        (c.ProjectId == projectId.Value && !_context.Set<UserCampaignMapping>().Any(m => m.UserId == userId)));
                }
                return query.Where(c => userMappings.Contains(c.Id));

            default:
                return query.Where(c => false);
        }
    }

    public IQueryable<CampaignLead> FilterLeads(IQueryable<CampaignLead> query, Guid userId, UserRole role, Guid? projectId)
    {
        switch (role)
        {
            case UserRole.SuperAdmin:
                return query;

            case UserRole.SubAdmin:
                if (projectId.HasValue)
                {
                    var projectCampaignIds = _context.Campaigns
                        .Where(c => c.ProjectId == projectId.Value)
                        .Select(c => c.Id);
                    return query.Where(l => projectCampaignIds.Contains(l.CampaignId));
                }
                return query.Where(l => false);

            case UserRole.CampaignAdmin:
                var adminMappings = _context.Set<UserCampaignMapping>()
                    .Where(m => m.UserId == userId)
                    .Select(m => m.CampaignId);
                return query.Where(l => adminMappings.Contains(l.CampaignId));

            case UserRole.Supervisor:
                // Supervisor sees leads assigned to themselves or their subordinates
                var subordinateIds = _context.Users
                    .Where(u => u.SupervisorId == userId)
                    .Select(u => u.Id)
                    .ToList();
                subordinateIds.Add(userId);
                return query.Where(l => l.AssignedAgentId.HasValue && subordinateIds.Contains(l.AssignedAgentId.Value));

            case UserRole.Agent:
                // Agent only sees their own assigned leads
                return query.Where(l => l.AssignedAgentId == userId);

            default:
                return query.Where(l => false);
        }
    }

    public IQueryable<LeadDisposition> FilterDispositions(IQueryable<LeadDisposition> query, Guid userId, UserRole role, Guid? projectId)
    {
        switch (role)
        {
            case UserRole.SuperAdmin:
                return query;

            case UserRole.SubAdmin:
                if (projectId.HasValue)
                {
                    var projectCampaignIds = _context.Campaigns
                        .Where(c => c.ProjectId == projectId.Value)
                        .Select(c => c.Id);
                    var projectLeadIds = _context.CampaignLeads
                        .Where(l => projectCampaignIds.Contains(l.CampaignId))
                        .Select(l => l.Id);
                    return query.Where(d => projectLeadIds.Contains(d.LeadId));
                }
                return query.Where(d => false);

            case UserRole.CampaignAdmin:
                var adminMappings = _context.Set<UserCampaignMapping>()
                    .Where(m => m.UserId == userId)
                    .Select(m => m.CampaignId);
                var campaignLeadIds = _context.CampaignLeads
                    .Where(l => adminMappings.Contains(l.CampaignId))
                    .Select(l => l.Id);
                return query.Where(d => campaignLeadIds.Contains(d.LeadId));

            case UserRole.Supervisor:
                // Supervisor sees dispositions by themselves or their subordinates
                var subordinateIds = _context.Users
                    .Where(u => u.SupervisorId == userId)
                    .Select(u => u.Id)
                    .ToList();
                subordinateIds.Add(userId);
                return query.Where(d => d.DisposedById.HasValue && subordinateIds.Contains(d.DisposedById.Value));

            case UserRole.Agent:
                // Agent only sees their own dispositions
                return query.Where(d => d.DisposedById == userId);

            default:
                return query.Where(d => false);
        }
    }

    public IQueryable<User> FilterUsers(IQueryable<User> query, Guid userId, UserRole role, Guid? projectId)
    {
        switch (role)
        {
            case UserRole.SuperAdmin:
                if (projectId.HasValue)
                    return query.Where(u => u.ProjectId == projectId.Value);
                return query;

            case UserRole.SubAdmin:
            case UserRole.CampaignAdmin:
                if (projectId.HasValue)
                    return query.Where(u => u.ProjectId == projectId.Value);
                return query.Where(u => false);

            case UserRole.Supervisor:
                // Supervisor sees themselves and their subordinates
                return query.Where(u => u.Id == userId || u.SupervisorId == userId);

            case UserRole.Agent:
                // Agent only sees themselves
                return query.Where(u => u.Id == userId);

            default:
                return query.Where(u => false);
        }
    }
}
