using System.ComponentModel.DataAnnotations;

namespace HelpdeskSystem.Models;

public class LdapConfiguration
{
    public int Id { get; set; }
    
    [Required]
    [MaxLength(255)]
    public string Server { get; set; } = string.Empty;
    
    public int Port { get; set; } = 389;
    
    public bool UseSsl { get; set; } = false;
    
    [Required]
    [MaxLength(500)]
    public string BaseDn { get; set; } = string.Empty;
    
    [MaxLength(500)]
    public string? BindDn { get; set; }
    
    [MaxLength(255)]
    public string? BindPassword { get; set; }
    
    [MaxLength(100)]
    public string UserSearchFilter { get; set; } = "(sAMAccountName={0})";
    
    public bool IsActive { get; set; } = true;
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    public DateTime? UpdatedAt { get; set; }
}
