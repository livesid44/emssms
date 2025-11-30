using Microsoft.EntityFrameworkCore;
using HelpdeskSystem.Data;
using HelpdeskSystem.Models;

namespace HelpdeskSystem.Services;

public class SlaService : ISlaService
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<SlaService> _logger;

    public SlaService(ApplicationDbContext context, ILogger<SlaService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<DateTime?> CalculateSlaDeadlineAsync(TicketPriority priority, int? categoryId = null)
    {
        // Find the most specific SLA configuration
        var slaConfig = await _context.SlaConfigurations
            .Where(s => s.IsActive)
            .Where(s => s.Priority == priority)
            .Where(s => categoryId == null || s.CategoryId == null || s.CategoryId == categoryId)
            .OrderByDescending(s => s.CategoryId.HasValue)
            .FirstOrDefaultAsync();

        if (slaConfig != null)
        {
            return DateTime.UtcNow.AddHours(slaConfig.ResolutionTimeHours);
        }

        // Default SLA based on priority
        var defaultHours = priority switch
        {
            TicketPriority.Critical => 4,
            TicketPriority.High => 24,
            TicketPriority.Medium => 48,
            TicketPriority.Low => 120,
            _ => 48
        };

        return DateTime.UtcNow.AddHours(defaultHours);
    }

    public async Task CheckSlaBreachesAsync()
    {
        var now = DateTime.UtcNow;
        var ticketsToCheck = await _context.Tickets
            .Where(t => !t.SlaBreached)
            .Where(t => t.SlaDeadline.HasValue && t.SlaDeadline.Value < now)
            .Where(t => t.Status != TicketStatus.Resolved && 
                       t.Status != TicketStatus.Closed && 
                       t.Status != TicketStatus.Cancelled)
            .ToListAsync();

        foreach (var ticket in ticketsToCheck)
        {
            ticket.SlaBreached = true;
            _logger.LogWarning("Ticket {TicketNumber} has breached SLA", ticket.TicketNumber);
        }

        if (ticketsToCheck.Any())
        {
            await _context.SaveChangesAsync();
            _logger.LogInformation("{Count} tickets marked as SLA breached", ticketsToCheck.Count);
        }
    }
}
