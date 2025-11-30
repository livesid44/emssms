using Microsoft.EntityFrameworkCore;
using HelpdeskSystem.Data;
using HelpdeskSystem.Models;

namespace HelpdeskSystem.Services;

public class TicketService : ITicketService
{
    private readonly ApplicationDbContext _context;
    private readonly IAuditLogService _auditLogService;
    private readonly IAutoAssignmentService _autoAssignmentService;
    private readonly ISlaService _slaService;
    private readonly IEmailService _emailService;
    private readonly ILogger<TicketService> _logger;

    public TicketService(
        ApplicationDbContext context,
        IAuditLogService auditLogService,
        IAutoAssignmentService autoAssignmentService,
        ISlaService slaService,
        IEmailService emailService,
        ILogger<TicketService> logger)
    {
        _context = context;
        _auditLogService = auditLogService;
        _autoAssignmentService = autoAssignmentService;
        _slaService = slaService;
        _emailService = emailService;
        _logger = logger;
    }

    public async Task<Ticket> CreateTicketAsync(CreateTicketRequest request)
    {
        var ticketNumber = await GenerateTicketNumberAsync();
        var slaDeadline = await _slaService.CalculateSlaDeadlineAsync(request.Priority, request.CategoryId);

        var ticket = new Ticket
        {
            TicketNumber = ticketNumber,
            Subject = request.Subject,
            Description = request.Description,
            ApplicationId = request.ApplicationId,
            CategoryId = request.CategoryId,
            SubCategoryId = request.SubCategoryId,
            RequesterEmail = request.RequesterEmail,
            RequesterName = request.RequesterName,
            Priority = request.Priority,
            Status = TicketStatus.Created,
            SlaDeadline = slaDeadline,
            CreatedAt = DateTime.UtcNow
        };

        // Auto-assign if rule exists
        var assigneeId = await _autoAssignmentService.GetAssigneeAsync(
            request.ApplicationId, request.CategoryId, request.SubCategoryId);
        if (!string.IsNullOrEmpty(assigneeId))
        {
            ticket.AssignedToId = assigneeId;
            ticket.Status = TicketStatus.Open;
        }

        _context.Tickets.Add(ticket);
        await _context.SaveChangesAsync();

        // Add attachments if any
        if (request.Attachments != null && request.Attachments.Any())
        {
            foreach (var attachment in request.Attachments)
            {
                var ticketAttachment = new TicketAttachment
                {
                    TicketId = ticket.Id,
                    FileName = attachment.FileName,
                    ContentType = attachment.ContentType,
                    FileContent = attachment.Content,
                    FileSize = attachment.Content.Length,
                    IsFromRequester = true,
                    UploadedAt = DateTime.UtcNow
                };
                _context.TicketAttachments.Add(ticketAttachment);
            }
            await _context.SaveChangesAsync();
        }

        // Log the creation
        await _auditLogService.LogAsync(new AuditLog
        {
            TicketId = ticket.Id,
            Action = "Ticket Created",
            Details = $"Ticket {ticketNumber} created by {request.RequesterEmail}",
            PerformedByEmail = request.RequesterEmail,
            CreatedAt = DateTime.UtcNow
        });

        // Send email notification
        await _emailService.SendTicketCreatedEmailAsync(ticket);

        _logger.LogInformation("Ticket {TicketNumber} created successfully", ticketNumber);

        return ticket;
    }

    public async Task<Ticket?> GetTicketByIdAsync(int id)
    {
        return await _context.Tickets
            .Include(t => t.Application)
            .Include(t => t.Category)
            .Include(t => t.SubCategory)
            .Include(t => t.AssignedTo)
            .Include(t => t.Comments.OrderByDescending(c => c.CreatedAt))
            .Include(t => t.Attachments)
            .FirstOrDefaultAsync(t => t.Id == id);
    }

    public async Task<Ticket?> GetTicketByNumberAsync(string ticketNumber)
    {
        return await _context.Tickets
            .Include(t => t.Application)
            .Include(t => t.Category)
            .Include(t => t.SubCategory)
            .Include(t => t.AssignedTo)
            .Include(t => t.Comments.Where(c => !c.IsInternal).OrderByDescending(c => c.CreatedAt))
            .Include(t => t.Attachments)
            .FirstOrDefaultAsync(t => t.TicketNumber == ticketNumber);
    }

    public async Task<IEnumerable<Ticket>> GetTicketsByEmailAsync(string email)
    {
        return await _context.Tickets
            .Include(t => t.Application)
            .Include(t => t.Category)
            .Where(t => t.RequesterEmail.ToLower() == email.ToLower())
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync();
    }

    public async Task<IEnumerable<Ticket>> GetAllTicketsAsync()
    {
        return await _context.Tickets
            .Include(t => t.Application)
            .Include(t => t.Category)
            .Include(t => t.AssignedTo)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync();
    }

    public async Task<IEnumerable<Ticket>> GetAssignedTicketsAsync(string userId)
    {
        return await _context.Tickets
            .Include(t => t.Application)
            .Include(t => t.Category)
            .Include(t => t.AssignedTo)
            .Where(t => t.AssignedToId == userId)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync();
    }

    public async Task<Ticket> UpdateTicketAsync(int id, UpdateTicketRequest request)
    {
        var ticket = await _context.Tickets.FindAsync(id);
        if (ticket == null)
            throw new KeyNotFoundException($"Ticket with ID {id} not found");

        var changes = new List<string>();

        if (request.Subject != null && ticket.Subject != request.Subject)
        {
            changes.Add($"Subject changed from '{ticket.Subject}' to '{request.Subject}'");
            ticket.Subject = request.Subject;
        }

        if (request.Description != null && ticket.Description != request.Description)
        {
            changes.Add("Description updated");
            ticket.Description = request.Description;
        }

        if (request.Status.HasValue && ticket.Status != request.Status.Value)
        {
            changes.Add($"Status changed from {ticket.Status} to {request.Status.Value}");
            ticket.Status = request.Status.Value;

            if (request.Status.Value == TicketStatus.Resolved)
                ticket.ResolvedAt = DateTime.UtcNow;
            else if (request.Status.Value == TicketStatus.Closed)
                ticket.ClosedAt = DateTime.UtcNow;
        }

        if (request.Priority.HasValue && ticket.Priority != request.Priority.Value)
        {
            changes.Add($"Priority changed from {ticket.Priority} to {request.Priority.Value}");
            ticket.Priority = request.Priority.Value;
        }

        if (request.AssignedToId != null && ticket.AssignedToId != request.AssignedToId)
        {
            changes.Add($"Assigned to changed to {request.AssignedToId}");
            ticket.AssignedToId = request.AssignedToId;
        }

        ticket.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        if (changes.Any())
        {
            await _auditLogService.LogAsync(new AuditLog
            {
                TicketId = ticket.Id,
                Action = "Ticket Updated",
                Details = string.Join("; ", changes),
                PerformedById = request.UpdatedBy,
                CreatedAt = DateTime.UtcNow
            });
        }

        _logger.LogInformation("Ticket {TicketNumber} updated", ticket.TicketNumber);

        return ticket;
    }

    public async Task<Ticket> UpdateStatusAsync(int id, TicketStatus status, string? userId = null)
    {
        var ticket = await _context.Tickets.FindAsync(id);
        if (ticket == null)
            throw new KeyNotFoundException($"Ticket with ID {id} not found");

        var oldStatus = ticket.Status;
        ticket.Status = status;
        ticket.UpdatedAt = DateTime.UtcNow;

        if (status == TicketStatus.Resolved)
            ticket.ResolvedAt = DateTime.UtcNow;
        else if (status == TicketStatus.Closed)
            ticket.ClosedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        await _auditLogService.LogAsync(new AuditLog
        {
            TicketId = ticket.Id,
            Action = "Status Changed",
            Details = $"Status changed from {oldStatus} to {status}",
            OldValue = oldStatus.ToString(),
            NewValue = status.ToString(),
            PerformedById = userId,
            CreatedAt = DateTime.UtcNow
        });

        return ticket;
    }

    public async Task<Ticket> AssignTicketAsync(int id, string assigneeId, string? assignedBy = null)
    {
        var ticket = await _context.Tickets.FindAsync(id);
        if (ticket == null)
            throw new KeyNotFoundException($"Ticket with ID {id} not found");

        var oldAssignee = ticket.AssignedToId;
        ticket.AssignedToId = assigneeId;
        ticket.UpdatedAt = DateTime.UtcNow;

        if (ticket.Status == TicketStatus.Created)
            ticket.Status = TicketStatus.Open;

        await _context.SaveChangesAsync();

        await _auditLogService.LogAsync(new AuditLog
        {
            TicketId = ticket.Id,
            Action = "Ticket Assigned",
            Details = $"Ticket assigned to {assigneeId}",
            OldValue = oldAssignee,
            NewValue = assigneeId,
            PerformedById = assignedBy,
            CreatedAt = DateTime.UtcNow
        });

        return ticket;
    }

    public async Task<TicketComment> AddCommentAsync(int ticketId, AddCommentRequest request)
    {
        var ticket = await _context.Tickets.FindAsync(ticketId);
        if (ticket == null)
            throw new KeyNotFoundException($"Ticket with ID {ticketId} not found");

        var comment = new TicketComment
        {
            TicketId = ticketId,
            Comment = request.Comment,
            IsInternal = request.IsInternal,
            IsFromRequester = request.IsFromRequester,
            CreatedById = request.CreatedById,
            CreatedByEmail = request.CreatedByEmail,
            CreatedAt = DateTime.UtcNow
        };

        _context.TicketComments.Add(comment);
        ticket.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        await _auditLogService.LogAsync(new AuditLog
        {
            TicketId = ticketId,
            Action = request.IsInternal ? "Internal Comment Added" : "Comment Added",
            Details = $"Comment added by {request.CreatedByEmail ?? request.CreatedById}",
            PerformedById = request.CreatedById,
            PerformedByEmail = request.CreatedByEmail,
            CreatedAt = DateTime.UtcNow
        });

        return comment;
    }

    public async Task<TicketAttachment> AddAttachmentAsync(int ticketId, AddAttachmentRequest request)
    {
        var ticket = await _context.Tickets.FindAsync(ticketId);
        if (ticket == null)
            throw new KeyNotFoundException($"Ticket with ID {ticketId} not found");

        var attachment = new TicketAttachment
        {
            TicketId = ticketId,
            FileName = request.FileName,
            ContentType = request.ContentType,
            FileContent = request.Content,
            FileSize = request.Content.Length,
            UploadedBy = request.UploadedBy,
            IsFromRequester = request.IsFromRequester,
            UploadedAt = DateTime.UtcNow
        };

        _context.TicketAttachments.Add(attachment);
        ticket.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        await _auditLogService.LogAsync(new AuditLog
        {
            TicketId = ticketId,
            Action = "Attachment Added",
            Details = $"File '{request.FileName}' uploaded",
            PerformedById = request.UploadedBy,
            CreatedAt = DateTime.UtcNow
        });

        return attachment;
    }

    public async Task<IEnumerable<TicketAttachment>> GetAttachmentsAsync(int ticketId)
    {
        return await _context.TicketAttachments
            .Where(a => a.TicketId == ticketId)
            .OrderByDescending(a => a.UploadedAt)
            .ToListAsync();
    }

    public async Task<TicketAttachment?> GetAttachmentAsync(int attachmentId)
    {
        return await _context.TicketAttachments.FindAsync(attachmentId);
    }

    public async Task<DashboardStats> GetDashboardStatsAsync()
    {
        var today = DateTime.UtcNow.Date;
        var tickets = await _context.Tickets
            .Include(t => t.Category)
            .Include(t => t.Application)
            .ToListAsync();

        return new DashboardStats
        {
            TotalTickets = tickets.Count,
            OpenTickets = tickets.Count(t => t.Status == TicketStatus.Open),
            InProgressTickets = tickets.Count(t => t.Status == TicketStatus.InProgress),
            ResolvedTickets = tickets.Count(t => t.Status == TicketStatus.Resolved),
            ClosedTickets = tickets.Count(t => t.Status == TicketStatus.Closed),
            PendingUserInputTickets = tickets.Count(t => t.Status == TicketStatus.PendingUserInput),
            SlaBreachedTickets = tickets.Count(t => t.SlaBreached),
            TicketsCreatedToday = tickets.Count(t => t.CreatedAt.Date == today),
            TicketsResolvedToday = tickets.Count(t => t.ResolvedAt.HasValue && t.ResolvedAt.Value.Date == today),
            TicketsByCategory = tickets
                .GroupBy(t => t.Category?.Name ?? "Unknown")
                .ToDictionary(g => g.Key, g => g.Count()),
            TicketsByPriority = tickets
                .GroupBy(t => t.Priority.ToString())
                .ToDictionary(g => g.Key, g => g.Count()),
            TicketsByApplication = tickets
                .GroupBy(t => t.Application?.Name ?? "Unknown")
                .ToDictionary(g => g.Key, g => g.Count())
        };
    }

    public async Task<IEnumerable<Ticket>> SearchTicketsAsync(TicketSearchRequest request)
    {
        var query = _context.Tickets
            .Include(t => t.Application)
            .Include(t => t.Category)
            .Include(t => t.AssignedTo)
            .AsQueryable();

        if (!string.IsNullOrEmpty(request.TicketNumber))
            query = query.Where(t => t.TicketNumber.Contains(request.TicketNumber));

        if (!string.IsNullOrEmpty(request.RequesterEmail))
            query = query.Where(t => t.RequesterEmail.ToLower().Contains(request.RequesterEmail.ToLower()));

        if (request.Status.HasValue)
            query = query.Where(t => t.Status == request.Status.Value);

        if (request.Priority.HasValue)
            query = query.Where(t => t.Priority == request.Priority.Value);

        if (request.ApplicationId.HasValue)
            query = query.Where(t => t.ApplicationId == request.ApplicationId.Value);

        if (request.CategoryId.HasValue)
            query = query.Where(t => t.CategoryId == request.CategoryId.Value);

        if (!string.IsNullOrEmpty(request.AssignedToId))
            query = query.Where(t => t.AssignedToId == request.AssignedToId);

        if (request.FromDate.HasValue)
            query = query.Where(t => t.CreatedAt >= request.FromDate.Value);

        if (request.ToDate.HasValue)
            query = query.Where(t => t.CreatedAt <= request.ToDate.Value);

        if (request.SlaBreached.HasValue)
            query = query.Where(t => t.SlaBreached == request.SlaBreached.Value);

        return await query.OrderByDescending(t => t.CreatedAt).ToListAsync();
    }

    private async Task<string> GenerateTicketNumberAsync()
    {
        var today = DateTime.UtcNow;
        var prefix = $"TKT{today:yyyyMMdd}";
        
        var lastTicket = await _context.Tickets
            .Where(t => t.TicketNumber.StartsWith(prefix))
            .OrderByDescending(t => t.TicketNumber)
            .FirstOrDefaultAsync();

        int sequence = 1;
        if (lastTicket != null)
        {
            var lastNumber = lastTicket.TicketNumber.Replace(prefix, "");
            if (int.TryParse(lastNumber, out int lastSeq))
                sequence = lastSeq + 1;
        }

        return $"{prefix}{sequence:D4}";
    }
}
