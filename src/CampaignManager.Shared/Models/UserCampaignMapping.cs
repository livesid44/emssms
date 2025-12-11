using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CampaignManager.Shared.Models;

/// <summary>
/// Maps users to campaigns for data-level access control.
/// Used primarily for CampaignAdmin role but can also restrict other roles.
/// </summary>
public class UserCampaignMapping
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    public Guid UserId { get; set; }

    [Required]
    public Guid CampaignId { get; set; }

    /// <summary>
    /// Access level within the campaign:
    /// - Admin: Full access (create, edit, delete, view all)
    /// - Manager: Can manage leads and dispositions
    /// - ReadOnly: View only access
    /// </summary>
    public CampaignAccessLevel AccessLevel { get; set; } = CampaignAccessLevel.Manager;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Guid? CreatedBy { get; set; }

    // Navigation properties
    [ForeignKey(nameof(UserId))]
    public virtual User? User { get; set; }

    [ForeignKey(nameof(CampaignId))]
    public virtual Campaign? Campaign { get; set; }
}

public enum CampaignAccessLevel
{
    ReadOnly = 0,
    Manager = 1,
    Admin = 2
}
