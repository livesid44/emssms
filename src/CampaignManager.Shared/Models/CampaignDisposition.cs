using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CampaignManager.Shared.Models;

/// <summary>
/// Represents a disposition code configuration at campaign level
/// </summary>
public class CampaignDisposition
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    public Guid CampaignId { get; set; }

    [Required]
    [MaxLength(100)]
    public string Code { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Parent disposition ID for sub-dispositions
    /// </summary>
    public Guid? ParentId { get; set; }

    /// <summary>
    /// Whether this disposition marks lead as qualified
    /// </summary>
    public bool IsQualified { get; set; } = false;

    /// <summary>
    /// Whether this disposition requires a callback
    /// </summary>
    public bool RequiresCallback { get; set; } = false;

    /// <summary>
    /// Whether this disposition closes the lead
    /// </summary>
    public bool ClosesLead { get; set; } = false;

    public int DisplayOrder { get; set; } = 0;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    [ForeignKey(nameof(CampaignId))]
    public virtual Campaign? Campaign { get; set; }

    [ForeignKey(nameof(ParentId))]
    public virtual CampaignDisposition? Parent { get; set; }

    public virtual ICollection<CampaignDisposition> SubDispositions { get; set; } = new List<CampaignDisposition>();
}
