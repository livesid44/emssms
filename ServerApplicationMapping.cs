using System;

public class ServerApplicationMapping
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string ServerId { get; set; } = "";
    public string ApplicationId { get; set; } = "";
    public string DeploymentType { get; set; } = ""; // Primary, Secondary, Backup
    public string Notes { get; set; } = "";
    public DateTime CreatedDateUtc { get; set; } = DateTime.UtcNow;
    public string CreatedBy { get; set; } = "";
}
