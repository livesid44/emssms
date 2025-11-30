using System.ComponentModel.DataAnnotations;

namespace HelpdeskSystem.Models;

public class SlaConfiguration
{
    public int Id { get; set; }
    
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;
    
    public TicketPriority Priority { get; set; } = TicketPriority.Medium;
    
    public int? CategoryId { get; set; }
    
    /// <summary>
    /// Response time in hours
    /// </summary>
    public int ResponseTimeHours { get; set; } = 24;
    
    /// <summary>
    /// Resolution time in hours
    /// </summary>
    public int ResolutionTimeHours { get; set; } = 72;
    
    public bool IsActive { get; set; } = true;
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    public DateTime? UpdatedAt { get; set; }
    
    public virtual Category? Category { get; set; }
}
