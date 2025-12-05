using System;
using System.ComponentModel.DataAnnotations;

namespace CampaignManager.Shared.Models;

public class DncEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    
    [Required]
    public Guid ProjectId { get; set; }
    
    public Guid? CampaignId { get; set; }
    
    [Required]
    [MaxLength(255)]
    public string Value { get; set; } = string.Empty;
    
    [Required]
    [MaxLength(20)]
    public string Type { get; set; } = "Email"; // Email, Phone
    
    [Required]
    [MaxLength(20)]
    public string Scope { get; set; } = "Tenant"; // Tenant, Campaign
    
    [MaxLength(100)]
    public string? Source { get; set; }
    
    [MaxLength(500)]
    public string? Reason { get; set; }
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    public Guid? CreatedBy { get; set; }
    
    public bool IsActive { get; set; } = true;
}
