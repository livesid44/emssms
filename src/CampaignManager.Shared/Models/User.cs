using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CampaignManager.Shared.Models;

/// <summary>
/// User roles in the system with hierarchical data access levels:
/// - SuperAdmin: Full system access across all tenants
/// - SubAdmin: Full access within their tenant/project
/// - CampaignAdmin: Access to assigned campaigns only (can be assigned to multiple campaigns)
/// - Supervisor: Access to their team's data (agents reporting to them)
/// - Agent: Access to their own data only
/// </summary>
public enum UserRole
{
    SuperAdmin = 0,
    SubAdmin = 1,
    CampaignAdmin = 2,
    Supervisor = 3,
    Agent = 4
}

/// <summary>
/// Represents a user in the system
/// </summary>
public class User
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid? ProjectId { get; set; }

    [Required]
    [MaxLength(100)]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    [MaxLength(256)]
    public string PasswordHash { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string FirstName { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string LastName { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.Agent;

    public Guid? SupervisorId { get; set; }

    public bool IsActive { get; set; } = true;

    public bool IsOnline { get; set; } = false;

    public bool MustChangePassword { get; set; } = false;

    public DateTime? LastLoginAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    // Navigation properties
    [ForeignKey(nameof(ProjectId))]
    public virtual Project? Project { get; set; }

    [ForeignKey(nameof(SupervisorId))]
    public virtual User? Supervisor { get; set; }

    public virtual ICollection<User> Subordinates { get; set; } = new List<User>();

    /// <summary>
    /// Campaign mappings for data-level access control (primarily for CampaignAdmin role)
    /// </summary>
    public virtual ICollection<UserCampaignMapping> CampaignMappings { get; set; } = new List<UserCampaignMapping>();
}
