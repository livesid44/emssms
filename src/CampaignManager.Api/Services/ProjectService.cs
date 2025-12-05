using CampaignManager.Data.Repositories;
using CampaignManager.Shared.DTOs;
using CampaignManager.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace CampaignManager.Api.Services;

public interface IProjectService
{
    Task<ProjectDto?> GetByIdAsync(Guid id);
    Task<PagedResult<ProjectDto>> GetProjectsAsync(int page, int pageSize);
    Task<ApiResponse<ProjectDto>> CreateProjectAsync(CreateProjectRequest request);
    Task<ApiResponse<ProjectDto>> UpdateProjectAsync(Guid id, UpdateProjectRequest request);
    Task<ApiResponse<bool>> DeleteProjectAsync(Guid id);
    Task<LicenseDto?> GetLicenseAsync(Guid projectId);
    Task<string> GenerateLicenseKeyAsync(Guid projectId, int maxUsers, int maxCampaigns, DateTime expiryDate);
}

public class ProjectService : IProjectService
{
    private readonly IUnitOfWork _unitOfWork;

    public ProjectService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ProjectDto?> GetByIdAsync(Guid id)
    {
        var project = await _unitOfWork.Repository<Project>()
            .Query()
            .Include(p => p.License)
            .Include(p => p.Users)
            .Include(p => p.Campaigns)
            .FirstOrDefaultAsync(p => p.Id == id);

        return project != null ? MapToDto(project) : null;
    }

    public async Task<PagedResult<ProjectDto>> GetProjectsAsync(int page, int pageSize)
    {
        var query = _unitOfWork.Repository<Project>().Query();

        var totalCount = await query.CountAsync();
        var projects = await query
            .Include(p => p.License)
            .Include(p => p.Users)
            .Include(p => p.Campaigns)
            .OrderByDescending(p => p.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResult<ProjectDto>
        {
            Items = projects.Select(MapToDto).ToList(),
            TotalCount = totalCount,
            PageNumber = page,
            PageSize = pageSize
        };
    }

    public async Task<ApiResponse<ProjectDto>> CreateProjectAsync(CreateProjectRequest request)
    {
        // Validate admin email is provided
        if (string.IsNullOrWhiteSpace(request.AdminEmail))
        {
            return ApiResponse<ProjectDto>.ErrorResponse("Admin email is required for project creation");
        }

        // Check if admin email already exists
        var existingUser = await _unitOfWork.Repository<User>()
            .FirstOrDefaultAsync(u => u.Email == request.AdminEmail);
        if (existingUser != null)
        {
            return ApiResponse<ProjectDto>.ErrorResponse($"Email {request.AdminEmail} is already registered");
        }

        var project = new Project
        {
            Name = request.Name,
            Description = request.Description,
            IsActive = true,
            TimeZoneId = request.TimeZoneId,
            AuthenticationType = (AuthenticationType)request.AuthenticationType,
            Enable2FA = request.Enable2FA,
            ComplianceHipaa = request.ComplianceHipaa,
            ComplianceGdpr = request.ComplianceGdpr,
            ComplianceDpdpa = request.ComplianceDpdpa,
            ComplianceNotes = request.ComplianceNotes,
            EnableDataEncryption = request.EnableDataEncryption,
            EncryptionKey = request.EncryptionKey,
            EncryptionAlgorithm = request.EncryptionAlgorithm,
            CreatedAt = DateTime.UtcNow
        };

        await _unitOfWork.Repository<Project>().AddAsync(project);

        // Create license
        var license = new License
        {
            ProjectId = project.Id,
            LicenseKey = GenerateLicenseKey(),
            MaxUsers = request.MaxUsers,
            MaxCampaigns = request.MaxCampaigns,
            ExpiryDate = request.LicenseExpiryDate,
            CreatedAt = DateTime.UtcNow
        };

        await _unitOfWork.Repository<License>().AddAsync(license);

        // Create SubAdmin user for this tenant
        var tempPassword = GenerateTemporaryPassword();
        var adminUser = new User
        {
            Id = Guid.NewGuid(),
            ProjectId = project.Id,
            Email = request.AdminEmail,
            FirstName = request.AdminFirstName ?? "Admin",
            LastName = request.AdminLastName ?? "User",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(tempPassword),
            Role = UserRole.SubAdmin,
            IsActive = true,
            MustChangePassword = true,
            CreatedAt = DateTime.UtcNow
        };

        await _unitOfWork.Repository<User>().AddAsync(adminUser);
        await _unitOfWork.SaveChangesAsync();

        project.License = license;

        // TODO: Send welcome email to admin with temporary password
        // The temporary password is: tempPassword

        return ApiResponse<ProjectDto>.SuccessResponse(MapToDto(project), 
            $"Project created successfully. Admin user created with email: {request.AdminEmail}. Temporary password: {tempPassword}");
    }

    public async Task<ApiResponse<ProjectDto>> UpdateProjectAsync(Guid id, UpdateProjectRequest request)
    {
        var project = await _unitOfWork.Repository<Project>()
            .Query()
            .Include(p => p.License)
            .Include(p => p.Users)
            .Include(p => p.Campaigns)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (project == null)
        {
            return ApiResponse<ProjectDto>.ErrorResponse("Project not found");
        }

        if (request.Name != null) project.Name = request.Name;
        if (request.Description != null) project.Description = request.Description;
        if (request.IsActive.HasValue) project.IsActive = request.IsActive.Value;
        if (request.TimeZoneId != null) project.TimeZoneId = request.TimeZoneId;
        if (request.AuthenticationType.HasValue) project.AuthenticationType = (AuthenticationType)request.AuthenticationType.Value;
        if (request.Enable2FA.HasValue) project.Enable2FA = request.Enable2FA.Value;
        
        // Compliance
        if (request.ComplianceHipaa.HasValue) project.ComplianceHipaa = request.ComplianceHipaa.Value;
        if (request.ComplianceGdpr.HasValue) project.ComplianceGdpr = request.ComplianceGdpr.Value;
        if (request.ComplianceDpdpa.HasValue) project.ComplianceDpdpa = request.ComplianceDpdpa.Value;
        if (request.ComplianceNotes != null) project.ComplianceNotes = request.ComplianceNotes;
        
        // Encryption
        if (request.EnableDataEncryption.HasValue) project.EnableDataEncryption = request.EnableDataEncryption.Value;
        if (request.EncryptionKey != null) project.EncryptionKey = request.EncryptionKey;
        if (request.EncryptionAlgorithm != null) project.EncryptionAlgorithm = request.EncryptionAlgorithm;

        project.UpdatedAt = DateTime.UtcNow;

        _unitOfWork.Repository<Project>().Update(project);
        await _unitOfWork.SaveChangesAsync();

        return ApiResponse<ProjectDto>.SuccessResponse(MapToDto(project));
    }

    public async Task<ApiResponse<bool>> DeleteProjectAsync(Guid id)
    {
        var project = await _unitOfWork.Repository<Project>().GetByIdAsync(id);
        if (project == null)
        {
            return ApiResponse<bool>.ErrorResponse("Project not found");
        }

        _unitOfWork.Repository<Project>().Remove(project);
        await _unitOfWork.SaveChangesAsync();

        return ApiResponse<bool>.SuccessResponse(true);
    }

    public async Task<LicenseDto?> GetLicenseAsync(Guid projectId)
    {
        var license = await _unitOfWork.Repository<License>()
            .FirstOrDefaultAsync(l => l.ProjectId == projectId);

        return license != null ? MapLicenseToDto(license) : null;
    }

    public async Task<string> GenerateLicenseKeyAsync(Guid projectId, int maxUsers, int maxCampaigns, DateTime expiryDate)
    {
        var existingLicense = await _unitOfWork.Repository<License>()
            .FirstOrDefaultAsync(l => l.ProjectId == projectId);

        if (existingLicense != null)
        {
            existingLicense.LicenseKey = GenerateLicenseKey();
            existingLicense.MaxUsers = maxUsers;
            existingLicense.MaxCampaigns = maxCampaigns;
            existingLicense.ExpiryDate = expiryDate;
            _unitOfWork.Repository<License>().Update(existingLicense);
        }
        else
        {
            var license = new License
            {
                ProjectId = projectId,
                LicenseKey = GenerateLicenseKey(),
                MaxUsers = maxUsers,
                MaxCampaigns = maxCampaigns,
                ExpiryDate = expiryDate,
                CreatedAt = DateTime.UtcNow
            };
            await _unitOfWork.Repository<License>().AddAsync(license);
        }

        await _unitOfWork.SaveChangesAsync();

        return (await _unitOfWork.Repository<License>()
            .FirstOrDefaultAsync(l => l.ProjectId == projectId))!.LicenseKey;
    }

    private static string GenerateLicenseKey()
    {
        return $"{Guid.NewGuid():N}"[..8].ToUpper() + "-" +
               $"{Guid.NewGuid():N}"[..4].ToUpper() + "-" +
               $"{Guid.NewGuid():N}"[..4].ToUpper() + "-" +
               $"{Guid.NewGuid():N}"[..8].ToUpper();
    }

    private static string GenerateTemporaryPassword()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789!@#$%";
        var random = new Random();
        return new string(Enumerable.Repeat(chars, 12)
            .Select(s => s[random.Next(s.Length)]).ToArray());
    }

    private static ProjectDto MapToDto(Project project)
    {
        return new ProjectDto
        {
            Id = project.Id,
            Name = project.Name,
            Description = project.Description,
            IsActive = project.IsActive,
            TimeZoneId = project.TimeZoneId,
            AuthenticationType = project.AuthenticationType,
            Enable2FA = project.Enable2FA,
            ComplianceHipaa = project.ComplianceHipaa,
            ComplianceGdpr = project.ComplianceGdpr,
            ComplianceDpdpa = project.ComplianceDpdpa,
            ComplianceNotes = project.ComplianceNotes,
            EnableDataEncryption = project.EnableDataEncryption,
            EncryptionKey = project.EncryptionKey,
            EncryptionAlgorithm = project.EncryptionAlgorithm,
            CreatedAt = project.CreatedAt,
            License = project.License != null ? MapLicenseToDto(project.License) : null,
            UserCount = project.Users?.Count ?? 0,
            CampaignCount = project.Campaigns?.Count ?? 0
        };
    }

    private static LicenseDto MapLicenseToDto(License license)
    {
        return new LicenseDto
        {
            Id = license.Id,
            LicenseKey = license.LicenseKey,
            MaxUsers = license.MaxUsers,
            MaxCampaigns = license.MaxCampaigns,
            ExpiryDate = license.ExpiryDate,
            IsActivated = license.IsActivated,
            ActivatedAt = license.ActivatedAt
        };
    }
}
