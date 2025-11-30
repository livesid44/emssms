using HelpdeskSystem.Models;

namespace HelpdeskSystem.Services;

public interface ITicketService
{
    Task<Ticket> CreateTicketAsync(CreateTicketRequest request);
    Task<Ticket?> GetTicketByIdAsync(int id);
    Task<Ticket?> GetTicketByNumberAsync(string ticketNumber);
    Task<IEnumerable<Ticket>> GetTicketsByEmailAsync(string email);
    Task<IEnumerable<Ticket>> GetAllTicketsAsync();
    Task<IEnumerable<Ticket>> GetAssignedTicketsAsync(string userId);
    Task<Ticket> UpdateTicketAsync(int id, UpdateTicketRequest request);
    Task<Ticket> UpdateStatusAsync(int id, TicketStatus status, string? userId = null);
    Task<Ticket> AssignTicketAsync(int id, string assigneeId, string? assignedBy = null);
    Task<TicketComment> AddCommentAsync(int ticketId, AddCommentRequest request);
    Task<TicketAttachment> AddAttachmentAsync(int ticketId, AddAttachmentRequest request);
    Task<IEnumerable<TicketAttachment>> GetAttachmentsAsync(int ticketId);
    Task<TicketAttachment?> GetAttachmentAsync(int attachmentId);
    Task<DashboardStats> GetDashboardStatsAsync();
    Task<IEnumerable<Ticket>> SearchTicketsAsync(TicketSearchRequest request);
}

public class CreateTicketRequest
{
    public string Subject { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int ApplicationId { get; set; }
    public int CategoryId { get; set; }
    public int? SubCategoryId { get; set; }
    public string RequesterEmail { get; set; } = string.Empty;
    public string? RequesterName { get; set; }
    public TicketPriority Priority { get; set; } = TicketPriority.Medium;
    public List<AttachmentData>? Attachments { get; set; }
}

public class AttachmentData
{
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public byte[] Content { get; set; } = Array.Empty<byte>();
}

public class UpdateTicketRequest
{
    public string? Subject { get; set; }
    public string? Description { get; set; }
    public TicketStatus? Status { get; set; }
    public TicketPriority? Priority { get; set; }
    public string? AssignedToId { get; set; }
    public string? UpdatedBy { get; set; }
}

public class AddCommentRequest
{
    public string Comment { get; set; } = string.Empty;
    public bool IsInternal { get; set; }
    public bool IsFromRequester { get; set; }
    public string? CreatedById { get; set; }
    public string? CreatedByEmail { get; set; }
}

public class AddAttachmentRequest
{
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public byte[] Content { get; set; } = Array.Empty<byte>();
    public string? UploadedBy { get; set; }
    public bool IsFromRequester { get; set; }
}

public class TicketSearchRequest
{
    public string? TicketNumber { get; set; }
    public string? RequesterEmail { get; set; }
    public TicketStatus? Status { get; set; }
    public TicketPriority? Priority { get; set; }
    public int? ApplicationId { get; set; }
    public int? CategoryId { get; set; }
    public string? AssignedToId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public bool? SlaBreached { get; set; }
}

public class DashboardStats
{
    public int TotalTickets { get; set; }
    public int OpenTickets { get; set; }
    public int InProgressTickets { get; set; }
    public int ResolvedTickets { get; set; }
    public int ClosedTickets { get; set; }
    public int PendingUserInputTickets { get; set; }
    public int SlaBreachedTickets { get; set; }
    public int TicketsCreatedToday { get; set; }
    public int TicketsResolvedToday { get; set; }
    public Dictionary<string, int> TicketsByCategory { get; set; } = new();
    public Dictionary<string, int> TicketsByPriority { get; set; } = new();
    public Dictionary<string, int> TicketsByApplication { get; set; } = new();
}
