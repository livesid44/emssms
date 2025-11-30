using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using HelpdeskSystem.Data;
using HelpdeskSystem.Models;

namespace HelpdeskSystem.Services;

public interface IDataSeederService
{
    Task SeedAsync();
}

public class DataSeederService : IDataSeederService
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly ILogger<DataSeederService> _logger;

    public DataSeederService(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        ILogger<DataSeederService> logger)
    {
        _context = context;
        _userManager = userManager;
        _roleManager = roleManager;
        _logger = logger;
    }

    public async Task SeedAsync()
    {
        _logger.LogInformation("Starting database seeding...");

        // Ensure database is created and migrations are applied
        await _context.Database.MigrateAsync();

        // Seed roles
        await SeedRolesAsync();

        // Seed default admin user
        await SeedAdminUserAsync();

        // Seed sample applications
        await SeedApplicationsAsync();

        // Seed sample categories
        await SeedCategoriesAsync();

        _logger.LogInformation("Database seeding completed.");
    }

    private async Task SeedRolesAsync()
    {
        var roles = new[] { "Admin", "Agent", "User" };

        foreach (var role in roles)
        {
            if (!await _roleManager.RoleExistsAsync(role))
            {
                await _roleManager.CreateAsync(new IdentityRole(role));
                _logger.LogInformation("Role '{Role}' created", role);
            }
        }
    }

    private async Task SeedAdminUserAsync()
    {
        const string adminEmail = "admin@helpdesk.local";
        const string adminPassword = "Admin@123";

        var adminUser = await _userManager.FindByEmailAsync(adminEmail);
        if (adminUser == null)
        {
            adminUser = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FirstName = "System",
                LastName = "Administrator",
                Department = "IT",
                IsActive = true,
                EmailConfirmed = true,
                CreatedAt = DateTime.UtcNow
            };

            var result = await _userManager.CreateAsync(adminUser, adminPassword);
            if (result.Succeeded)
            {
                await _userManager.AddToRoleAsync(adminUser, "Admin");
                _logger.LogInformation("Default admin user created: {Email}", adminEmail);
            }
            else
            {
                var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                _logger.LogError("Failed to create admin user: {Errors}", errors);
            }
        }
    }

    private async Task SeedApplicationsAsync()
    {
        if (await _context.Applications.AnyAsync())
            return;

        var applications = new[]
        {
            new Application { Name = "Email System", Description = "Microsoft Outlook and Exchange issues", IsActive = true },
            new Application { Name = "HR Portal", Description = "Human Resources management system", IsActive = true },
            new Application { Name = "ERP System", Description = "Enterprise Resource Planning", IsActive = true },
            new Application { Name = "CRM", Description = "Customer Relationship Management", IsActive = true },
            new Application { Name = "Network", Description = "Network and connectivity issues", IsActive = true },
            new Application { Name = "Hardware", Description = "Computer and peripheral hardware", IsActive = true },
            new Application { Name = "Other", Description = "Other applications and general IT support", IsActive = true }
        };

        _context.Applications.AddRange(applications);
        await _context.SaveChangesAsync();
        _logger.LogInformation("Sample applications seeded");
    }

    private async Task SeedCategoriesAsync()
    {
        if (await _context.Categories.AnyAsync())
            return;

        var categories = new[]
        {
            new Category
            {
                Name = "Access Issue",
                Description = "Login, password, and access-related problems",
                IsActive = true,
                SubCategories = new List<SubCategory>
                {
                    new SubCategory { Name = "Password Reset", Description = "Reset forgotten password", IsActive = true },
                    new SubCategory { Name = "Account Locked", Description = "Unlock locked account", IsActive = true },
                    new SubCategory { Name = "New Access Request", Description = "Request access to application", IsActive = true },
                    new SubCategory { Name = "Permission Change", Description = "Modify existing permissions", IsActive = true }
                }
            },
            new Category
            {
                Name = "Bug/Error",
                Description = "Application bugs and errors",
                IsActive = true,
                SubCategories = new List<SubCategory>
                {
                    new SubCategory { Name = "Application Crash", Description = "Application crashes or freezes", IsActive = true },
                    new SubCategory { Name = "Error Message", Description = "Unexpected error messages", IsActive = true },
                    new SubCategory { Name = "Data Issue", Description = "Incorrect or missing data", IsActive = true },
                    new SubCategory { Name = "Performance Issue", Description = "Slow application performance", IsActive = true }
                }
            },
            new Category
            {
                Name = "Feature Request",
                Description = "New feature requests and enhancements",
                IsActive = true,
                SubCategories = new List<SubCategory>
                {
                    new SubCategory { Name = "New Feature", Description = "Request for new functionality", IsActive = true },
                    new SubCategory { Name = "Enhancement", Description = "Improvement to existing feature", IsActive = true },
                    new SubCategory { Name = "UI Change", Description = "User interface modification", IsActive = true }
                }
            },
            new Category
            {
                Name = "How-To",
                Description = "Questions and guidance requests",
                IsActive = true,
                SubCategories = new List<SubCategory>
                {
                    new SubCategory { Name = "Training", Description = "Training request", IsActive = true },
                    new SubCategory { Name = "Documentation", Description = "Documentation request", IsActive = true },
                    new SubCategory { Name = "General Question", Description = "General how-to question", IsActive = true }
                }
            },
            new Category
            {
                Name = "Hardware",
                Description = "Hardware-related issues",
                IsActive = true,
                SubCategories = new List<SubCategory>
                {
                    new SubCategory { Name = "Computer Issue", Description = "Desktop or laptop problems", IsActive = true },
                    new SubCategory { Name = "Printer Issue", Description = "Printer-related problems", IsActive = true },
                    new SubCategory { Name = "Peripheral Issue", Description = "Mouse, keyboard, monitor issues", IsActive = true },
                    new SubCategory { Name = "New Equipment", Description = "New hardware request", IsActive = true }
                }
            }
        };

        _context.Categories.AddRange(categories);
        await _context.SaveChangesAsync();
        _logger.LogInformation("Sample categories and subcategories seeded");
    }
}
