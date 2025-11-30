using System.ComponentModel.DataAnnotations;

namespace HelpdeskSystem.Models;

public class SmtpConfiguration
{
    public int Id { get; set; }
    
    [Required]
    [MaxLength(255)]
    public string Host { get; set; } = string.Empty;
    
    public int Port { get; set; } = 587;
    
    public bool EnableSsl { get; set; } = true;
    
    [MaxLength(255)]
    public string? Username { get; set; }
    
    [MaxLength(255)]
    public string? Password { get; set; }
    
    [Required]
    [MaxLength(256)]
    [EmailAddress]
    public string FromEmail { get; set; } = string.Empty;
    
    [MaxLength(100)]
    public string? FromName { get; set; }
    
    public bool IsActive { get; set; } = true;
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    public DateTime? UpdatedAt { get; set; }
}
