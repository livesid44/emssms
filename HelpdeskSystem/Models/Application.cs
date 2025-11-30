using System.ComponentModel.DataAnnotations;

namespace HelpdeskSystem.Models;

public class Application
{
    public int Id { get; set; }
    
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;
    
    [MaxLength(500)]
    public string? Description { get; set; }
    
    public bool IsActive { get; set; } = true;
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    public virtual ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();
}
