using HelpdeskSystem.Models;

namespace HelpdeskSystem.Services;

public interface IAuditLogService
{
    Task LogAsync(AuditLog log);
    Task<IEnumerable<AuditLog>> GetLogsAsync(int? ticketId = null, int take = 100);
    Task<IEnumerable<AuditLog>> GetLogsForTicketAsync(int ticketId);
}
