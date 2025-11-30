using System.Net;
using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using HelpdeskSystem.Data;
using HelpdeskSystem.Models;

namespace HelpdeskSystem.Services;

public class EmailService : IEmailService
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<EmailService> _logger;

    public EmailService(ApplicationDbContext context, ILogger<EmailService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task SendTicketCreatedEmailAsync(Ticket ticket)
    {
        await SendTemplateEmailAsync(ticket, TemplateAction.Created);
    }

    public async Task SendTicketUpdatedEmailAsync(Ticket ticket, string? customMessage = null)
    {
        var action = ticket.Status switch
        {
            TicketStatus.PendingUserInput => TemplateAction.MoreInformationRequired,
            TicketStatus.Resolved => TemplateAction.Resolved,
            TicketStatus.Closed => TemplateAction.Closed,
            _ => TemplateAction.Custom
        };

        await SendTemplateEmailAsync(ticket, action, customMessage);
    }

    public async Task SendCustomEmailAsync(string to, string subject, string body)
    {
        var smtpConfig = await GetActiveSmtpConfigAsync();
        if (smtpConfig == null)
        {
            _logger.LogWarning("No active SMTP configuration found. Email not sent.");
            return;
        }

        try
        {
            using var client = CreateSmtpClient(smtpConfig);
            var message = new MailMessage
            {
                From = new MailAddress(smtpConfig.FromEmail, smtpConfig.FromName),
                Subject = subject,
                Body = body,
                IsBodyHtml = true
            };
            message.To.Add(to);

            await client.SendMailAsync(message);
            _logger.LogInformation("Email sent to {Recipient}", to);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send email to {Recipient}", to);
        }
    }

    public async Task SendTemplateEmailAsync(Ticket ticket, TemplateAction action, string? customMessage = null)
    {
        var template = await _context.EmailTemplates
            .Where(t => t.IsActive && t.Action == action)
            .FirstOrDefaultAsync(t => t.IsDefault) 
            ?? await _context.EmailTemplates
                .Where(t => t.IsActive && t.Action == action)
                .FirstOrDefaultAsync();

        if (template == null)
        {
            _logger.LogWarning("No email template found for action {Action}", action);
            return;
        }

        var subject = ReplacePlaceholders(template.Subject, ticket, customMessage);
        var body = ReplacePlaceholders(template.Body, ticket, customMessage);

        await SendCustomEmailAsync(ticket.RequesterEmail, subject, body);
    }

    private async Task<SmtpConfiguration?> GetActiveSmtpConfigAsync()
    {
        return await _context.SmtpConfigurations
            .Where(s => s.IsActive)
            .FirstOrDefaultAsync();
    }

    private static SmtpClient CreateSmtpClient(SmtpConfiguration config)
    {
        var client = new SmtpClient(config.Host, config.Port)
        {
            EnableSsl = config.EnableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network
        };

        if (!string.IsNullOrEmpty(config.Username))
        {
            client.Credentials = new NetworkCredential(config.Username, config.Password);
        }

        return client;
    }

    private static string ReplacePlaceholders(string template, Ticket ticket, string? customMessage = null)
    {
        return template
            .Replace("{TicketNumber}", ticket.TicketNumber)
            .Replace("{Subject}", ticket.Subject)
            .Replace("{Description}", ticket.Description)
            .Replace("{RequesterName}", ticket.RequesterName ?? ticket.RequesterEmail)
            .Replace("{RequesterEmail}", ticket.RequesterEmail)
            .Replace("{Status}", ticket.Status.ToString())
            .Replace("{Priority}", ticket.Priority.ToString())
            .Replace("{ApplicationName}", ticket.Application?.Name ?? "N/A")
            .Replace("{CategoryName}", ticket.Category?.Name ?? "N/A")
            .Replace("{SubCategoryName}", ticket.SubCategory?.Name ?? "N/A")
            .Replace("{CreatedAt}", ticket.CreatedAt.ToString("g"))
            .Replace("{CustomMessage}", customMessage ?? string.Empty);
    }
}
