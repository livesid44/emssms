using Microsoft.EntityFrameworkCore;
using HelpdeskSystem.Data;

namespace HelpdeskSystem.Services;

public class AutoAssignmentService : IAutoAssignmentService
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<AutoAssignmentService> _logger;

    public AutoAssignmentService(ApplicationDbContext context, ILogger<AutoAssignmentService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<string?> GetAssigneeAsync(int applicationId, int categoryId, int? subCategoryId)
    {
        // Find the most specific matching rule
        var rules = await _context.AutoAssignmentRules
            .Where(r => r.IsActive)
            .OrderByDescending(r => r.Priority)
            .ThenByDescending(r => r.SubCategoryId.HasValue)
            .ThenByDescending(r => r.CategoryId.HasValue)
            .ThenByDescending(r => r.ApplicationId.HasValue)
            .ToListAsync();

        foreach (var rule in rules)
        {
            bool matches = true;

            if (rule.ApplicationId.HasValue && rule.ApplicationId.Value != applicationId)
                matches = false;

            if (rule.CategoryId.HasValue && rule.CategoryId.Value != categoryId)
                matches = false;

            if (rule.SubCategoryId.HasValue && rule.SubCategoryId.Value != subCategoryId)
                matches = false;

            if (matches)
            {
                // Get next user from round-robin list
                var userIds = rule.AssignToUserIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (userIds.Length == 0)
                {
                    _logger.LogWarning("Auto-assignment rule '{RuleName}' has no users assigned", rule.Name);
                    continue;
                }

                // Round-robin: get next user index
                var nextIndex = (rule.LastAssignedIndex + 1) % userIds.Length;
                var assignedUserId = userIds[nextIndex];

                // Update the rule with the new index
                rule.LastAssignedIndex = nextIndex;
                await _context.SaveChangesAsync();

                _logger.LogInformation("Auto-assignment rule '{RuleName}' matched. Round-robin assigning to user {UserId} (index {Index} of {Total})", 
                    rule.Name, assignedUserId, nextIndex + 1, userIds.Length);
                return assignedUserId;
            }
        }

        _logger.LogDebug("No auto-assignment rule matched for Application={AppId}, Category={CatId}, SubCategory={SubCatId}",
            applicationId, categoryId, subCategoryId);
        return null;
    }
}
