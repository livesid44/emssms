using System;

public class ApplicationDeveloperMapping
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string ApplicationId { get; set; } = "";
    public string DeveloperId { get; set; } = "";
    public string Role { get; set; } = ""; // Owner, Contributor, Reviewer
    public DateTime AssignedDateUtc { get; set; } = DateTime.UtcNow;
    public string AssignedBy { get; set; } = "";
}
