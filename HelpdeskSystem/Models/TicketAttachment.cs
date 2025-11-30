using System.ComponentModel.DataAnnotations;

namespace HelpdeskSystem.Models;

public class TicketAttachment
{
    public int Id { get; set; }
    
    public int TicketId { get; set; }
    
    [Required]
    [MaxLength(255)]
    public string FileName { get; set; } = string.Empty;
    
    [Required]
    [MaxLength(100)]
    public string ContentType { get; set; } = string.Empty;
    
    public long FileSize { get; set; }
    
    [Required]
    public byte[] FileContent { get; set; } = Array.Empty<byte>();
    
    public string? UploadedBy { get; set; }
    
    public bool IsFromRequester { get; set; } = true;
    
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
    
    public virtual Ticket Ticket { get; set; } = null!;
}
