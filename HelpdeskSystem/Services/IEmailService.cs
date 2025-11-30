using HelpdeskSystem.Models;

namespace HelpdeskSystem.Services;

public interface IEmailService
{
    Task SendTicketCreatedEmailAsync(Ticket ticket);
    Task SendTicketUpdatedEmailAsync(Ticket ticket, string? customMessage = null);
    Task SendCustomEmailAsync(string to, string subject, string body);
    Task SendTemplateEmailAsync(Ticket ticket, TemplateAction action, string? customMessage = null);
}
