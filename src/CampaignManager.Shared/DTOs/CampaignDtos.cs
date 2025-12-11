using CampaignManager.Shared.Models;

namespace CampaignManager.Shared.DTOs;

public class CampaignDto
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    /// <summary>
    /// Multiple channels enabled for this campaign (flags enum)
    /// </summary>
    public ChannelType Channels { get; set; }
    /// <summary>
    /// Legacy single channel property for backward compatibility
    /// </summary>
    public ChannelType Channel { get => Channels; set => Channels = value; }
    public CampaignStatus Status { get; set; }
    public bool IsSchedulerEnabled { get; set; }
    public DateTime? LastProcessedAt { get; set; }
    public DateTime? NextScheduledAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CreatedByName { get; set; }
    public int LeadCount { get; set; }
    public CampaignApiConfigDto? ApiConfig { get; set; }
    public CampaignStrategyDto? Strategy { get; set; }
    public List<CampaignFieldDto> Fields { get; set; } = new();
}

public class CreateCampaignRequest
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    /// <summary>
    /// Multiple channels to enable (can combine: Email | Call)
    /// </summary>
    public ChannelType Channels { get; set; } = ChannelType.Email;
    /// <summary>
    /// Legacy single channel property for backward compatibility
    /// </summary>
    public ChannelType Channel { get => Channels; set => Channels = value; }
}

public class UpdateCampaignRequest
{
    public string? Name { get; set; }
    public string? Description { get; set; }
    public ChannelType? Channels { get; set; }
    public ChannelType? Channel { get => Channels; set => Channels = value; }
    public CampaignStatus? Status { get; set; }
    public bool? IsSchedulerEnabled { get; set; }
}

public class CampaignFieldDto
{
    public Guid Id { get; set; }
    public string FieldName { get; set; } = string.Empty;
    public string? DisplayName { get; set; }
    public FieldType FieldType { get; set; }
    public bool IsRequired { get; set; }
    public int DisplayOrder { get; set; }
    public bool UseForEmail { get; set; }
    public bool UseForVoice { get; set; }
}

public class CreateCampaignFieldRequest
{
    public string FieldName { get; set; } = string.Empty;
    public string? DisplayName { get; set; }
    public FieldType FieldType { get; set; }
    public bool IsRequired { get; set; }
    public int DisplayOrder { get; set; }
    public bool UseForEmail { get; set; }
    public bool UseForVoice { get; set; }
}

public class CampaignApiConfigDto
{
    public Guid Id { get; set; }
    public string? SendGridApiKey { get; set; }
    public string? SendGridFromEmail { get; set; }
    public string? SendGridFromName { get; set; }
    public string? SendGridTemplateId { get; set; }
    public string? EmailTemplateHtml { get; set; }
    public string? EmailSubject { get; set; }
    public string? WebExCurl { get; set; }
    public string? WebExApiEndpoint { get; set; }
    public string? WebExAuthToken { get; set; }
    public string? VoiceRequestTemplate { get; set; }
    public string? VoiceHttpMethod { get; set; }
    public string? VoiceHeaders { get; set; }
    public string? DialerMode { get; set; } // Manual, Predictive, Progressive
    public string? ParameterMappings { get; set; }
    public string? TokenGenerationConfig { get; set; }
    
    // Encryption settings for delivery
    public bool EnableDeliveryEncryption { get; set; }
    public string? EncryptedFields { get; set; } // Comma-separated field names
    public bool EncryptEntirePayload { get; set; }
}

public class UpdateApiConfigRequest
{
    public string? SendGridApiKey { get; set; }
    public string? SendGridFromEmail { get; set; }
    public string? SendGridFromName { get; set; }
    public string? SendGridTemplateId { get; set; }
    public string? EmailTemplateHtml { get; set; }
    public string? EmailSubject { get; set; }
    public string? WebExCurl { get; set; }
    public string? WebExApiEndpoint { get; set; }
    public string? WebExAuthToken { get; set; }
    public string? VoiceRequestTemplate { get; set; }
    public string? VoiceHttpMethod { get; set; }
    public string? VoiceHeaders { get; set; }
    public string? DialerMode { get; set; } // Manual, Predictive, Progressive
    public string? ParameterMappings { get; set; }
    public string? TokenGenerationConfig { get; set; }
    
    // Encryption settings for delivery
    public bool? EnableDeliveryEncryption { get; set; }
    public string? EncryptedFields { get; set; }
    public bool? EncryptEntirePayload { get; set; }
}

public class CampaignStrategyDto
{
    public Guid Id { get; set; }
    public int MaxEmailAttempts { get; set; }
    public int MaxCallAttempts { get; set; }
    public int EmailRetryIntervalMinutes { get; set; }
    public int CallRetryIntervalMinutes { get; set; }
    public TimeSpan? CallStartTime { get; set; }
    public TimeSpan? CallEndTime { get; set; }
    public TimeSpan? WorkingWindowStart { get; set; }
    public TimeSpan? WorkingWindowEnd { get; set; }
    public bool AutoStartScheduler { get; set; } = true;
    public string? WorkingDays { get; set; }
    public string? StrategyRulesJson { get; set; }
    public string? DayWiseScheduleJson { get; set; }
    public List<DayScheduleDto>? DayWiseSchedule { get; set; } // Parsed version
    
    // Journey Sequencing
    public string ChannelSequence { get; set; } = "Both";
    public int DelayAfterUploadMinutes { get; set; }
    public int DelayBetweenChannelsMinutes { get; set; }
}

public class DayScheduleDto
{
    public string DayOfWeek { get; set; } = string.Empty; // Monday, Tuesday, etc.
    public string StartTime { get; set; } = "09:00"; // HH:mm format
    public string EndTime { get; set; } = "17:00"; // HH:mm format
    public bool Enabled { get; set; } = true;
}

public class UpdateStrategyRequest
{
    public int? MaxEmailAttempts { get; set; }
    public int? MaxCallAttempts { get; set; }
    public int? EmailRetryIntervalMinutes { get; set; }
    public int? CallRetryIntervalMinutes { get; set; }
    public TimeSpan? CallStartTime { get; set; }
    public TimeSpan? CallEndTime { get; set; }
    public TimeSpan? WorkingWindowStart { get; set; }
    public TimeSpan? WorkingWindowEnd { get; set; }
    public bool? AutoStartScheduler { get; set; }
    public string? WorkingDays { get; set; }
    public string? StrategyRulesJson { get; set; }
    public string? DayWiseScheduleJson { get; set; }
    public List<DayScheduleDto>? DayWiseSchedule { get; set; }
    
    // Journey Sequencing
    public string? ChannelSequence { get; set; } // EmailFirst, VoiceFirst, Both
    public int? DelayAfterUploadMinutes { get; set; }
    public int? DelayBetweenChannelsMinutes { get; set; }
}

// Scheduler Log DTOs
public class SchedulerLogDto
{
    public Guid Id { get; set; }
    public Guid CampaignId { get; set; }
    public string? CampaignName { get; set; }
    public Guid? LeadId { get; set; }
    public string LogType { get; set; } = string.Empty;
    public string Channel { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? Message { get; set; }
    public string? Details { get; set; }
    public DateTime CreatedAt { get; set; }
}

// Test API Request/Response
public class TestApiRequest
{
    public string? TestEmail { get; set; }
    public string? TestPhone { get; set; }
}

public class TestApiResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? Details { get; set; }
    public string? ApiResponse { get; set; }
}
