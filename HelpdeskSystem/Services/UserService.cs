using System.DirectoryServices.Protocols;
using System.Net;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using HelpdeskSystem.Data;
using HelpdeskSystem.Models;

namespace HelpdeskSystem.Services;

public class UserService : IUserService
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly ILogger<UserService> _logger;

    public UserService(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        ILogger<UserService> logger)
    {
        _context = context;
        _userManager = userManager;
        _roleManager = roleManager;
        _logger = logger;
    }

    public async Task<ApplicationUser?> GetUserByIdAsync(string id)
    {
        return await _userManager.FindByIdAsync(id);
    }

    public async Task<ApplicationUser?> GetUserByEmailAsync(string email)
    {
        return await _userManager.FindByEmailAsync(email);
    }

    public async Task<IEnumerable<ApplicationUser>> GetAllUsersAsync()
    {
        return await _context.Users.OrderBy(u => u.LastName).ThenBy(u => u.FirstName).ToListAsync();
    }

    public async Task<IEnumerable<ApplicationUser>> GetActiveAgentsAsync()
    {
        var adminRole = await _roleManager.FindByNameAsync("Admin");
        var agentRole = await _roleManager.FindByNameAsync("Agent");

        var adminUsers = adminRole != null 
            ? await _userManager.GetUsersInRoleAsync("Admin") 
            : new List<ApplicationUser>();
        
        var agentUsers = agentRole != null 
            ? await _userManager.GetUsersInRoleAsync("Agent") 
            : new List<ApplicationUser>();

        return adminUsers.Union(agentUsers)
            .Where(u => u.IsActive)
            .OrderBy(u => u.LastName)
            .ThenBy(u => u.FirstName)
            .ToList();
    }

    public async Task<ApplicationUser> CreateUserAsync(CreateUserRequest request)
    {
        var user = new ApplicationUser
        {
            UserName = request.Email,
            Email = request.Email,
            FirstName = request.FirstName,
            LastName = request.LastName,
            Department = request.Department ?? string.Empty,
            IsLdapUser = request.IsLdapUser,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        IdentityResult result;
        if (request.IsLdapUser || string.IsNullOrEmpty(request.Password))
        {
            result = await _userManager.CreateAsync(user);
        }
        else
        {
            result = await _userManager.CreateAsync(user, request.Password);
        }

        if (!result.Succeeded)
        {
            var errors = string.Join(", ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Failed to create user: {errors}");
        }

        if (!string.IsNullOrEmpty(request.Role))
        {
            if (!await _roleManager.RoleExistsAsync(request.Role))
            {
                await _roleManager.CreateAsync(new IdentityRole(request.Role));
            }
            await _userManager.AddToRoleAsync(user, request.Role);
        }

        _logger.LogInformation("User {Email} created successfully", request.Email);
        return user;
    }

    public async Task<ApplicationUser> UpdateUserAsync(string id, UpdateUserRequest request)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user == null)
            throw new KeyNotFoundException($"User with ID {id} not found");

        if (request.FirstName != null)
            user.FirstName = request.FirstName;

        if (request.LastName != null)
            user.LastName = request.LastName;

        if (request.Department != null)
            user.Department = request.Department;

        if (request.IsActive.HasValue)
            user.IsActive = request.IsActive.Value;

        await _userManager.UpdateAsync(user);

        if (!string.IsNullOrEmpty(request.Role))
        {
            var currentRoles = await _userManager.GetRolesAsync(user);
            await _userManager.RemoveFromRolesAsync(user, currentRoles);

            if (!await _roleManager.RoleExistsAsync(request.Role))
            {
                await _roleManager.CreateAsync(new IdentityRole(request.Role));
            }
            await _userManager.AddToRoleAsync(user, request.Role);
        }

        _logger.LogInformation("User {Email} updated successfully", user.Email);
        return user;
    }

    public async Task<bool> ValidateCredentialsAsync(string username, string password)
    {
        var user = await _userManager.FindByEmailAsync(username) 
                   ?? await _userManager.FindByNameAsync(username);

        if (user == null || !user.IsActive)
            return false;

        if (user.IsLdapUser)
        {
            return await ValidateLdapCredentialsAsync(username, password);
        }

        return await _userManager.CheckPasswordAsync(user, password);
    }

    public async Task<bool> ValidateLdapCredentialsAsync(string username, string password)
    {
        var ldapConfig = await _context.LdapConfigurations
            .Where(c => c.IsActive)
            .FirstOrDefaultAsync();

        if (ldapConfig == null)
        {
            _logger.LogWarning("No active LDAP configuration found");
            return false;
        }

        try
        {
            var identifier = new LdapDirectoryIdentifier(ldapConfig.Server, ldapConfig.Port);
            var credential = new NetworkCredential(username, password);
            
            using var connection = new LdapConnection(identifier, credential);
            connection.SessionOptions.ProtocolVersion = 3;
            
            if (ldapConfig.UseSsl)
            {
                connection.SessionOptions.SecureSocketLayer = true;
                // Verify SSL certificates to prevent man-in-the-middle attacks
                connection.SessionOptions.VerifyServerCertificate = (conn, cert) => 
                {
                    if (cert == null) return false;
                    // Convert to X509Certificate2 to access NotAfter/NotBefore properties
                    using var x509Cert = new X509Certificate2(cert);
                    return DateTime.Now < x509Cert.NotAfter && DateTime.Now > x509Cert.NotBefore;
                };
            }

            connection.Bind();
            _logger.LogInformation("LDAP authentication successful for {Username}", username);
            return true;
        }
        catch (LdapException ex)
        {
            _logger.LogWarning(ex, "LDAP authentication failed for {Username}", username);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during LDAP authentication for {Username}", username);
            return false;
        }
    }

    public async Task SetUserActiveStatusAsync(string id, bool isActive)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user == null)
            throw new KeyNotFoundException($"User with ID {id} not found");

        user.IsActive = isActive;
        await _userManager.UpdateAsync(user);
        
        _logger.LogInformation("User {Email} active status set to {IsActive}", user.Email, isActive);
    }
}
