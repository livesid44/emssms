using System.ComponentModel.DataAnnotations;

namespace HelpdeskSystem.Models;

public enum TemplateAction
{
    Created = 0,
    MoreInformationRequired = 1,
    InProgress = 2,
    Resolved = 3,
    Closed = 4,
    Custom = 5
}

public class EmailTemplate
{
    public int Id { get; set; }
    
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;
    
    [Required]
    [MaxLength(256)]
    public string Subject { get; set; } = string.Empty;
    
    [Required]
    public string Body { get; set; } = string.Empty;
    
    public TemplateAction Action { get; set; } = TemplateAction.Custom;
    
    public bool IsActive { get; set; } = true;
    
    public bool IsDefault { get; set; } = false;
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    public DateTime? UpdatedAt { get; set; }
}
