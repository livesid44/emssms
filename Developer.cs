using System;

public class Developer
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string EmployeeId { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Role { get; set; } = ""; // Developer, Lead, Architect, Manager, etc.
    public string Skills { get; set; } = ""; // Comma-separated or JSON
    public string Team { get; set; } = "";
    public string Status { get; set; } = "Active"; // Active, Inactive, On Leave
    
    public DateTime CreatedDateUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastModifiedDateUtc { get; set; }
    public string CreatedBy { get; set; } = "";
    public string LastModifiedBy { get; set; } = "";
}
