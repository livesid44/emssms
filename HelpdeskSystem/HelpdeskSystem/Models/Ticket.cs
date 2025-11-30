using System.ComponentModel.DataAnnotations;

namespace HelpdeskSystem.Models;

public enum TicketStatus
{
    Created = 0,
    Open = 1,
    InProgress = 2,
    PendingUserInput = 3,
    Resolved = 4,
    Closed = 5,
    Cancelled = 6
}

public enum TicketPriority
{
    Low = 0,
    Medium = 1,
    High = 2,
    Critical = 3
}

public class Ticket
{
    public int Id { get; set; }
    
    [Required]
    [MaxLength(20)]
    public string TicketNumber { get; set; } = string.Empty;
    
    [Required]
    [MaxLength(500)]
    public string Subject { get; set; } = string.Empty;
    
    [Required]
    public string Description { get; set; } = string.Empty;
    
    public TicketStatus Status { get; set; } = TicketStatus.Created;
    
    public TicketPriority Priority { get; set; } = TicketPriority.Medium;
    
    public int ApplicationId { get; set; }
    
    public int CategoryId { get; set; }
    
    public int? SubCategoryId { get; set; }
    
    [Required]
    [MaxLength(256)]
    [EmailAddress]
    public string RequesterEmail { get; set; } = string.Empty;
    
    [MaxLength(100)]
    public string? RequesterName { get; set; }
    
    public string? AssignedToId { get; set; }
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    public DateTime? UpdatedAt { get; set; }
    
    public DateTime? ResolvedAt { get; set; }
    
    public DateTime? ClosedAt { get; set; }
    
    public DateTime? SlaDeadline { get; set; }
    
    public bool SlaBreached { get; set; } = false;
    
    public virtual Application Application { get; set; } = null!;
    public virtual Category Category { get; set; } = null!;
    public virtual SubCategory? SubCategory { get; set; }
    public virtual ApplicationUser? AssignedTo { get; set; }
    public virtual ICollection<TicketAttachment> Attachments { get; set; } = new List<TicketAttachment>();
    public virtual ICollection<TicketComment> Comments { get; set; } = new List<TicketComment>();
    public virtual ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();
}
