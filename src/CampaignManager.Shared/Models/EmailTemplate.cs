using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CampaignManager.Shared.Models;

/// <summary>
/// Represents an email template for a campaign or system-wide use
/// </summary>
public class EmailTemplate
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Project/Tenant ID for the template. Null or Empty for system-wide templates.
    /// </summary>
    public Guid? ProjectId { get; set; }

    /// <summary>
    /// Campaign ID for campaign-specific templates. Null for system templates.
    /// </summary>
    public Guid? CampaignId { get; set; }

    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    public string Subject { get; set; } = string.Empty;

    /// <summary>
    /// HTML body of the email template with placeholders like {{FieldName}}
    /// </summary>
    [Required]
    public string Body { get; set; } = string.Empty;

    /// <summary>
    /// Template type: System (ForgotPassword, Welcome, etc.) or Campaign
    /// </summary>
    [MaxLength(50)]
    public string TemplateType { get; set; } = "Campaign";

    public bool IsDefault { get; set; } = false;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    // Navigation properties
    [ForeignKey(nameof(ProjectId))]
    public virtual Project? Project { get; set; }

    [ForeignKey(nameof(CampaignId))]
    public virtual Campaign? Campaign { get; set; }
}
