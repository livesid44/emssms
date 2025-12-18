namespace EmailManagementAPI.DTOs
{
    public class LoginRequest
    {
        public string Username { get; set; } = "";
        public string Password { get; set; } = "";
    }

    public class LoginResponse
    {
        public string Token { get; set; } = "";
        public string Username { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Role { get; set; } = "";
        public string Email { get; set; } = "";
    }

    public class AssignTicketRequest
    {
        public string InteractionId { get; set; } = "";
        public int AssignedToUserId { get; set; }
    }

    public class RecordActionRequest
    {
        public string InteractionId { get; set; } = "";
        public string ActionType { get; set; } = ""; // Forward/Resolve/Reply
        public int? DispositionId { get; set; }
        public int? SubDispositionId { get; set; }
        public string Remarks { get; set; } = "";
    }

    public class ReplyEmailRequest
    {
        public string InteractionId { get; set; } = "";
        public string ToEmailId { get; set; } = "";
        public string Subject { get; set; } = "";
        public string BodyHtml { get; set; } = "";
        public string BodyPlainText { get; set; } = "";
    }

    public class ForwardEmailRequest
    {
        public string InteractionId { get; set; } = "";
        public int ForwardToEmailConfigId { get; set; }
        public string Remarks { get; set; } = "";
    }

    public class ForwardEmailMasterRequest
    {
        public string InteractionId { get; set; } = "";
        public int ForwardToEmailId { get; set; }
        public string Remarks { get; set; } = "";
    }

    public class InteractionDto
    {
        public string Id { get; set; } = "";
        public string TicketId { get; set; } = "";
        public string Name { get; set; } = "";
        public string EmailId { get; set; } = "";
        public string Status { get; set; } = "";
        public string Subject { get; set; } = "";
        public int? AssignedToUserId { get; set; }
        public string? AssignedToUserName { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public DateTime? ResolvedAt { get; set; }
        public int EmailCount { get; set; }
    }

    public class EmailDto
    {
        public string Id { get; set; } = "";
        public string FromEmailId { get; set; } = "";
        public string ToEmailId { get; set; } = "";
        public string Subject { get; set; } = "";
        public string BodyHtml { get; set; } = "";
        public string BodyPlainText { get; set; } = "";
        public string Direction { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public List<AttachmentDto> Attachments { get; set; } = new();
    }

    public class AttachmentDto
    {
        public string Id { get; set; } = "";
        public string FileName { get; set; } = "";
        public long FileSize { get; set; }
        public string ContentType { get; set; } = "";
        public string FilePath { get; set; } = "";
    }

    public class DispositionDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public bool IsActive { get; set; } = true;
        public int DisplayOrder { get; set; }
        public List<SubDispositionDto> SubDispositions { get; set; } = new();
    }

    public class SubDispositionDto
    {
        public int Id { get; set; }
        public int DispositionId { get; set; }
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public bool IsActive { get; set; } = true;
        public int DisplayOrder { get; set; }
    }

    // Action History DTO
    public class ActionHistoryDto
    {
        public string Id { get; set; } = "";
        public string InteractionId { get; set; } = "";
        public string ActionType { get; set; } = "";
        public int? DispositionId { get; set; }
        public string? DispositionName { get; set; }
        public int? SubDispositionId { get; set; }
        public string? SubDispositionName { get; set; }
        public string Remarks { get; set; } = "";
        public DateTime ActionDateTime { get; set; }
        public int PerformedByUserId { get; set; }
        public string PerformedByName { get; set; } = "";
    }

    // Dashboard DTOs
    public class DashboardSummaryDto
    {
        public int TotalTickets { get; set; }
        public int OpenTickets { get; set; }
        public int AssignedTickets { get; set; }
        public int ResolvedTickets { get; set; }
        public int ClosedTickets { get; set; }
        public List<StatusCountDto> StatusCounts { get; set; } = new();
        public List<TrendDataDto> DailyTrend { get; set; } = new();
        public List<TrendDataDto> WeeklyTrend { get; set; } = new();
        public List<TrendDataDto> MonthlyTrend { get; set; } = new();
        public List<AgentPerformanceDto> AgentPerformance { get; set; } = new();
        public List<DispositionStatusDto> DispositionStats { get; set; } = new();
        public List<EmailConfigDto> EmailConfigurations { get; set; } = new();
    }

    public class StatusCountDto
    {
        public string Status { get; set; } = "";
        public int Count { get; set; }
        public string Color { get; set; } = "";
    }

    public class TrendDataDto
    {
        public string Period { get; set; } = "";
        public int Open { get; set; }
        public int Assigned { get; set; }
        public int Resolved { get; set; }
        public int Closed { get; set; }
        public int Total { get; set; }
    }

    public class AgentPerformanceDto
    {
        public int AgentId { get; set; }
        public string AgentName { get; set; } = "";
        public int TotalAssigned { get; set; }
        public int Open { get; set; }
        public int Resolved { get; set; }
        public int Closed { get; set; }
        public double AvgResolutionTimeHours { get; set; }
    }

    public class DispositionStatusDto
    {
        public string DispositionName { get; set; } = "";
        public int Open { get; set; }
        public int Assigned { get; set; }
        public int Resolved { get; set; }
        public int Closed { get; set; }
        public int Total { get; set; }
    }

    public class EmailConfigDto
    {
        public int Id { get; set; }
        public string EmailAddress { get; set; } = "";
        public string DisplayName { get; set; } = "";
    }

    public class DashboardFilterDto
    {
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public int? EmailConfigId { get; set; }
        public int? AgentId { get; set; }
    }

    // User Management DTOs
    public class UserDto
    {
        public int Id { get; set; }
        public string Username { get; set; } = "";
        public string Email { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Role { get; set; } = "";
        public bool IsActive { get; set; }
        public bool IsLocked { get; set; }
        public int FailedLoginAttempts { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? LastLoginAt { get; set; }
    }

    public class CreateUserRequest
    {
        public string Username { get; set; } = "";
        public string Password { get; set; } = "";
        public string Email { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Role { get; set; } = "Agent";
    }

    public class UpdateUserRequest
    {
        public string? Email { get; set; }
        public string? FullName { get; set; }
        public string? Role { get; set; }
        public bool? IsActive { get; set; }
    }

    public class ResetPasswordRequest
    {
        public string NewPassword { get; set; } = "";
    }

    // Email Configuration DTOs (matches existing EmailConfiguration table used by Graph API polling)
    public class CreateEmailConfigRequest
    {
        public string EmailId { get; set; } = "";  // Email address
        public string TenantId { get; set; } = "";
        public string ClientId { get; set; } = "";
        public string ClientSecret { get; set; } = "";
        public string MailboxUserPrincipalName { get; set; } = "";
    }

    public class UpdateEmailConfigRequest
    {
        public string? EmailId { get; set; }
        public string? TenantId { get; set; }
        public string? ClientId { get; set; }
        public string? ClientSecret { get; set; }
        public string? MailboxUserPrincipalName { get; set; }
        public bool? IsActive { get; set; }
    }

    public class EmailConfigFullDto
    {
        public int Id { get; set; }
        public string EmailId { get; set; } = "";
        public string TenantId { get; set; } = "";
        public string ClientId { get; set; } = "";
        public string ClientSecret { get; set; } = "";  // Will be masked for display
        public string MailboxUserPrincipalName { get; set; } = "";
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? CreatedBy { get; set; }
        public string? UpdatedBy { get; set; }
    }

    // Template DTOs
    public class TemplateDto
    {
        public int Id { get; set; }
        public string Title { get; set; } = "";
        public string HtmlContent { get; set; } = "";
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public string? CreatedByName { get; set; }
    }

    public class CreateTemplateRequest
    {
        public string Title { get; set; } = "";
        public string HtmlContent { get; set; } = "";
    }

    public class UpdateTemplateRequest
    {
        public string? Title { get; set; }
        public string? HtmlContent { get; set; }
        public bool? IsActive { get; set; }
    }

    // Auto-Assignment DTOs
    public class AutoAssignmentSettingsDto
    {
        public int MaxTicketsPerAgent { get; set; } = 50;
        public string ExcludedAgentIds { get; set; } = "";  // Comma-separated
        public string AssignmentLogic { get; set; } = "ROUND_ROBIN"; // FIFO, LIFO, ROUND_ROBIN
        public bool IsEnabled { get; set; }
        public DateTime? LastRunAt { get; set; }
        public string? LastRunStatus { get; set; }
        public int IntervalSeconds { get; set; } = 300;
    }

    public class UpdateAutoAssignmentRequest
    {
        public int? MaxTicketsPerAgent { get; set; }
        public string? ExcludedAgentIds { get; set; }
        public string? AssignmentLogic { get; set; }
        public bool? IsEnabled { get; set; }
        public int? IntervalSeconds { get; set; }
    }

    // Ageing Report DTOs
    public class AgeingReportDto
    {
        public List<TicketAgeingDto> TicketAgeing { get; set; } = new();
        public List<AgentAgeingDto> AgentAgeing { get; set; } = new();
        public AgeingSummaryDto Summary { get; set; } = new();
    }

    public class TicketAgeingDto
    {
        public string TicketId { get; set; } = "";
        public string Status { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public DateTime? AssignedAt { get; set; }
        public DateTime? ResolvedAt { get; set; }
        public double? CreatedToAssignedHours { get; set; }
        public double? CreatedToResolvedHours { get; set; }
        public double? AssignedToResolvedHours { get; set; }
        public string AgeingStatus { get; set; } = ""; // Green, Yellow, Red
    }

    public class AgentAgeingDto
    {
        public int AgentId { get; set; }
        public string AgentName { get; set; } = "";
        public int TotalTickets { get; set; }
        public double AvgCreatedToAssignedHours { get; set; }
        public double AvgCreatedToResolvedHours { get; set; }
        public double AvgAssignedToResolvedHours { get; set; }
        public int OpenTickets { get; set; }
        public int ResolvedTickets { get; set; }
    }

    public class AgeingSummaryDto
    {
        public double AvgCreatedToAssignedHours { get; set; }
        public double AvgCreatedToResolvedHours { get; set; }
        public double AvgAssignedToResolvedHours { get; set; }
        public int GreenCount { get; set; }  // < 24 hours
        public int YellowCount { get; set; } // 24-48 hours
        public int RedCount { get; set; }    // > 48 hours
    }

    // Interaction Log DTO
    public class InteractionLogDto
    {
        public int Id { get; set; }
        public string InteractionId { get; set; } = "";
        public string Action { get; set; } = "";
        public string? OldValue { get; set; }
        public string? NewValue { get; set; }
        public DateTime PerformedAt { get; set; }
        public string? PerformedByName { get; set; }
        public string? Remarks { get; set; }
    }

    // Forward Email Master Data DTOs
    public class ForwardEmailDto
    {
        public int Id { get; set; }
        public string EmailAddress { get; set; } = "";
        public string Department { get; set; } = "";
        public string? Description { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? CreatedBy { get; set; }
        public string? UpdatedBy { get; set; }
    }

    public class CreateForwardEmailRequest
    {
        public string EmailAddress { get; set; } = "";
        public string Department { get; set; } = "";
        public string? Description { get; set; }
    }

    public class UpdateForwardEmailRequest
    {
        public string? EmailAddress { get; set; }
        public string? Department { get; set; }
        public string? Description { get; set; }
        public bool? IsActive { get; set; }
    }

    public class TicketReportDto
    {
        public string Id { get; set; } = ""; // Interaction ID for navigation
        public string TicketId { get; set; } = "";
        public string Subject { get; set; } = "";
        public string? Disposition { get; set; }
        public string? SubDisposition { get; set; }
        public DateTime CreatedOn { get; set; }
        public string? AssignedToUser { get; set; }
        public string? AssignedToUserLogin { get; set; } // User login ID (username)
        public DateTime? AssignedOn { get; set; }
        public DateTime? ResolvedAt { get; set; }
        public string? ResolvedBy { get; set; }
        public string Status { get; set; } = "";
        public string CustomerName { get; set; } = "";
        public string CustomerEmail { get; set; } = "";
        public int? EmailConfigId { get; set; } // Email configuration ID
        public string? EmailConfigName { get; set; } // Email configuration display name
    }

    public class TicketReportResponse
    {
        public List<TicketReportDto> Tickets { get; set; } = new();
        public int TotalCount { get; set; }
        public int OpenCount { get; set; }
        public int ClosedCount { get; set; }
        public int InProgressCount { get; set; }
    }
}
