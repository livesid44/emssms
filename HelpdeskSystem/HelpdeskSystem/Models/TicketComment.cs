using System.ComponentModel.DataAnnotations;

namespace HelpdeskSystem.Models;

public class TicketComment
{
    public int Id { get; set; }
    
    public int TicketId { get; set; }
    
    [Required]
    public string Comment { get; set; } = string.Empty;
    
    public bool IsInternal { get; set; } = false;
    
    public bool IsFromRequester { get; set; } = false;
    
    public string? CreatedById { get; set; }
    
    [MaxLength(256)]
    public string? CreatedByEmail { get; set; }
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    public virtual Ticket Ticket { get; set; } = null!;
    public virtual ApplicationUser? CreatedBy { get; set; }
}
