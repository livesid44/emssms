using HelpdeskSystem.Models;

namespace HelpdeskSystem.Services;

public interface IUserService
{
    Task<ApplicationUser?> GetUserByIdAsync(string id);
    Task<ApplicationUser?> GetUserByEmailAsync(string email);
    Task<IEnumerable<ApplicationUser>> GetAllUsersAsync();
    Task<IEnumerable<ApplicationUser>> GetActiveAgentsAsync();
    Task<ApplicationUser> CreateUserAsync(CreateUserRequest request);
    Task<ApplicationUser> UpdateUserAsync(string id, UpdateUserRequest request);
    Task<bool> ValidateCredentialsAsync(string username, string password);
    Task<bool> ValidateLdapCredentialsAsync(string username, string password);
    Task SetUserActiveStatusAsync(string id, bool isActive);
}

public class CreateUserRequest
{
    public string Email { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? Department { get; set; }
    public string? Password { get; set; }
    public bool IsLdapUser { get; set; }
    public string? Role { get; set; }
}

public class UpdateUserRequest
{
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Department { get; set; }
    public bool? IsActive { get; set; }
    public string? Role { get; set; }
}
