using System.ComponentModel.DataAnnotations;

namespace CampaignManager.Shared.Models;

public class SavedReport
{
    [Key]
    public Guid Id { get; set; }
    
    public Guid UserId { get; set; }
    
    public Guid ProjectId { get; set; }
    
    [Required]
    [MaxLength(255)]
    public string Name { get; set; } = string.Empty;
    
    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;
    
    // JSON serialized report configuration
    public string Configuration { get; set; } = "{}";
    
    // Selected tables (comma-separated)
    public string SelectedTables { get; set; } = string.Empty;
    
    // Selected columns (JSON)
    public string SelectedColumns { get; set; } = "{}";
    
    // Filters (JSON)
    public string Filters { get; set; } = "{}";
    
    // Email scheduling
    public bool ScheduleEnabled { get; set; }
    public string ScheduleFrequency { get; set; } = string.Empty; // Daily, Weekly, Monthly
    public string ScheduleEmails { get; set; } = string.Empty; // Comma-separated emails
    public DateTime? NextRunAt { get; set; }
    public DateTime? LastRunAt { get; set; }
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
