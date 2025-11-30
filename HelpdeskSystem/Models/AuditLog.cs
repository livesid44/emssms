using System.ComponentModel.DataAnnotations;

namespace HelpdeskSystem.Models;

public class AuditLog
{
    public int Id { get; set; }
    
    public int? TicketId { get; set; }
    
    [Required]
    [MaxLength(100)]
    public string Action { get; set; } = string.Empty;
    
    [Required]
    public string Details { get; set; } = string.Empty;
    
    public string? OldValue { get; set; }
    
    public string? NewValue { get; set; }
    
    public string? PerformedById { get; set; }
    
    [MaxLength(256)]
    public string? PerformedByEmail { get; set; }
    
    [MaxLength(50)]
    public string? IpAddress { get; set; }
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    public virtual Ticket? Ticket { get; set; }
    public virtual ApplicationUser? PerformedBy { get; set; }
}
