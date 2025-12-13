using System;

public class TaskRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string TaskNumber { get; set; } = ""; // Auto-generated task number like TASK-001
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Status { get; set; } = "Open"; // Open, In Progress, On Hold, Completed, Closed
    public string Priority { get; set; } = "Medium"; // Low, Medium, High, Critical
    public string TaskType { get; set; } = "Task"; // Task, Bug, Enhancement, Support
    
    // Assignment
    public string AssignedToId { get; set; } = ""; // Developer ID
    public string AssignedToName { get; set; } = "";
    public string ReportedById { get; set; } = "";
    public string ReportedByName { get; set; } = "";
    
    // Related entities
    public string ApplicationId { get; set; } = "";
    public string ServerId { get; set; } = "";
    public string EmailId { get; set; } = ""; // Reference to Email if created from helpdesk ticket
    
    // Dates
    public DateTime CreatedDateUtc { get; set; } = DateTime.UtcNow;
    public DateTime? DueDateUtc { get; set; }
    public DateTime? StartDateUtc { get; set; }
    public DateTime? CompletedDateUtc { get; set; }
    public DateTime? LastModifiedDateUtc { get; set; }
    
    // Additional fields
    public string EstimatedHours { get; set; } = "";
    public string ActualHours { get; set; } = "";
    public string Comments { get; set; } = "";
    public string CreatedBy { get; set; } = "";
    public string LastModifiedBy { get; set; } = "";
}
