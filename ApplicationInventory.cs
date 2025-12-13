using System;

public class ApplicationInventory
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string ApplicationName { get; set; } = "";
    public string ApplicationCode { get; set; } = "";
    public string Version { get; set; } = "";
    public string Description { get; set; } = "";
    public string Technology { get; set; } = ""; // .NET, Java, Python, etc.
    public string Status { get; set; } = "Active"; // Active, Deprecated, In Development
    public string RepositoryUrl { get; set; } = "";
    public string DocumentationUrl { get; set; } = "";
    
    public DateTime CreatedDateUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastModifiedDateUtc { get; set; }
    public string CreatedBy { get; set; } = "";
    public string LastModifiedBy { get; set; } = "";
}
