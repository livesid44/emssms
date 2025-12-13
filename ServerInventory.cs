using System;

public class ServerInventory
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string ServerName { get; set; } = "";
    public string IpAddress { get; set; } = "";
    public string OperatingSystem { get; set; } = "";
    public string Environment { get; set; } = ""; // Dev, Test, Staging, Production
    public string Location { get; set; } = "";
    public string Status { get; set; } = "Active"; // Active, Inactive, Maintenance
    
    // Credentials (should be encrypted in production)
    public string Username { get; set; } = "";
    public string EncryptedPassword { get; set; } = "";
    public string AccessDetails { get; set; } = ""; // Additional access information
    
    public string Description { get; set; } = "";
    public DateTime CreatedDateUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastModifiedDateUtc { get; set; }
    public string CreatedBy { get; set; } = "";
    public string LastModifiedBy { get; set; } = "";
}
