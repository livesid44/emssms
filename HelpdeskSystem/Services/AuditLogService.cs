using Microsoft.EntityFrameworkCore;
using HelpdeskSystem.Data;
using HelpdeskSystem.Models;

namespace HelpdeskSystem.Services;

public class AuditLogService : IAuditLogService
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<AuditLogService> _logger;

    public AuditLogService(ApplicationDbContext context, ILogger<AuditLogService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task LogAsync(AuditLog log)
    {
        try
        {
            _context.AuditLogs.Add(log);
            await _context.SaveChangesAsync();
            _logger.LogDebug("Audit log created: {Action} for Ticket {TicketId}", log.Action, log.TicketId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create audit log");
        }
    }

    public async Task<IEnumerable<AuditLog>> GetLogsAsync(int? ticketId = null, int take = 100)
    {
        var query = _context.AuditLogs
            .Include(a => a.PerformedBy)
            .AsQueryable();

        if (ticketId.HasValue)
            query = query.Where(a => a.TicketId == ticketId.Value);

        return await query
            .OrderByDescending(a => a.CreatedAt)
            .Take(take)
            .ToListAsync();
    }

    public async Task<IEnumerable<AuditLog>> GetLogsForTicketAsync(int ticketId)
    {
        return await _context.AuditLogs
            .Include(a => a.PerformedBy)
            .Where(a => a.TicketId == ticketId)
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync();
    }
}
