using System.ComponentModel.DataAnnotations;

namespace HelpdeskSystem.Models;

public class AutoAssignmentRule
{
    public int Id { get; set; }
    
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;
    
    public int? ApplicationId { get; set; }
    
    public int? CategoryId { get; set; }
    
    public int? SubCategoryId { get; set; }
    
    /// <summary>
    /// Comma-separated list of user IDs for round-robin assignment
    /// </summary>
    [Required]
    public string AssignToUserIds { get; set; } = string.Empty;
    
    /// <summary>
    /// Index of the last assigned user for round-robin distribution
    /// </summary>
    public int LastAssignedIndex { get; set; } = 0;
    
    public int Priority { get; set; } = 0;
    
    public bool IsActive { get; set; } = true;
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    public DateTime? UpdatedAt { get; set; }
    
    public virtual Application? Application { get; set; }
    public virtual Category? Category { get; set; }
    public virtual SubCategory? SubCategory { get; set; }
}
