namespace HelpdeskSystem.Services;

public interface IAutoAssignmentService
{
    Task<string?> GetAssigneeAsync(int applicationId, int categoryId, int? subCategoryId);
}
