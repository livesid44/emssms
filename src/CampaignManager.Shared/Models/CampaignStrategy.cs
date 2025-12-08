using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CampaignManager.Shared.Models;

/// <summary>
/// Represents the strategy/scheduling configuration for a campaign
/// </summary>
public class CampaignStrategy
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    public Guid CampaignId { get; set; }

    public int MaxEmailAttempts { get; set; } = 3;

    public int MaxCallAttempts { get; set; } = 3;

    public int EmailRetryIntervalMinutes { get; set; } = 60;

    public int CallRetryIntervalMinutes { get; set; } = 30;

    // Journey Sequencing - Email and Voice timing
    [MaxLength(20)]
    public string ChannelSequence { get; set; } = "Both"; // EmailFirst, VoiceFirst, Both
    
    public int DelayAfterUploadMinutes { get; set; } = 0; // Delay from data upload before first trigger
    
    public int DelayBetweenChannelsMinutes { get; set; } = 0; // Delay between Email and Voice

    // Working hours for calling
    public TimeSpan? CallStartTime { get; set; }
    public TimeSpan? CallEndTime { get; set; }

    // Working Window - Scheduler auto-start/stop settings
    /// <summary>
    /// Start time of working window (when scheduler should auto-start)
    /// </summary>
    public TimeSpan? WorkingWindowStart { get; set; }
    
    /// <summary>
    /// End time of working window (when scheduler should auto-stop)
    /// </summary>
    public TimeSpan? WorkingWindowEnd { get; set; }
    
    /// <summary>
    /// When true, scheduler will auto-start within working window
    /// </summary>
    public bool AutoStartScheduler { get; set; } = true;

    // Days of week for scheduling (stored as comma-separated: "Mon,Tue,Wed")
    [MaxLength(100)]
    public string? WorkingDays { get; set; }

    /// <summary>
    /// Day-wise scheduler settings stored as JSON
    /// Format: { "Monday": { "Start": "09:00", "End": "17:00", "Enabled": true }, ... }
    /// </summary>
    public string? DayWiseScheduleJson { get; set; }

    // Strategy rules stored as JSON
    public string? StrategyRulesJson { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    // Navigation property
    [ForeignKey(nameof(CampaignId))]
    public virtual Campaign? Campaign { get; set; }
}
