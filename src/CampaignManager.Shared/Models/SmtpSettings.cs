using System.ComponentModel.DataAnnotations;

namespace CampaignManager.Shared.Models;

public class SmtpSettings
{
    [Key]
    public Guid Id { get; set; }
    
    public Guid ProjectId { get; set; }
    
    [Required]
    [MaxLength(255)]
    public string Host { get; set; } = string.Empty;
    
    public int Port { get; set; } = 587;
    
    [MaxLength(255)]
    public string Username { get; set; } = string.Empty;
    
    [MaxLength(255)]
    public string Password { get; set; } = string.Empty;
    
    public bool EnableSsl { get; set; } = true;
    
    [MaxLength(255)]
    public string FromEmail { get; set; } = string.Empty;
    
    [MaxLength(255)]
    public string FromName { get; set; } = string.Empty;
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
