namespace CampaignManager.Shared.Models;

public class SchedulerLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CampaignId { get; set; }
    public Guid? LeadId { get; set; }
    public SchedulerLogType LogType { get; set; }
    public string Channel { get; set; } = string.Empty; // Email or Call
    public string Status { get; set; } = string.Empty; // Success, Failed, Pending
    public string? Message { get; set; }
    public string? Details { get; set; } // JSON details or error stack trace
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public Campaign? Campaign { get; set; }
    public CampaignLead? Lead { get; set; }
}

public enum SchedulerLogType
{
    EmailSent = 1,
    EmailFailed = 2,
    CallInitiated = 3,
    CallFailed = 4,
    ApiTestSuccess = 5,
    ApiTestFailed = 6,
    SchedulerStarted = 7,
    SchedulerStopped = 8,
    Error = 9
}
