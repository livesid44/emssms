using HelpdeskSystem.Models;

namespace HelpdeskSystem.Services;

public interface ISlaService
{
    Task<DateTime?> CalculateSlaDeadlineAsync(TicketPriority priority, int? categoryId = null);
    Task CheckSlaBreachesAsync();
}
