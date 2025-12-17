using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using System;
using System.Threading;
using System.Threading.Tasks;
using MailGraphSqlite.Models;

namespace MailGraphSqlite.Services
{
    public class InteractionCreationService : BackgroundService
    {
        private readonly ILogger<InteractionCreationService> _logger;
        private readonly IConfiguration _configuration;
        private readonly ILoggerFactory _loggerFactory;
        private Timer? _timer;
        private static readonly Random _random = new Random(); // Shared Random instance

        public InteractionCreationService(ILogger<InteractionCreationService> logger, IConfiguration configuration, ILoggerFactory loggerFactory)
        {
            _logger = logger;
            _configuration = configuration;
            _loggerFactory = loggerFactory;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // DISABLED: Interactions are now created via SQL Job (sp_CreateInteractionsFromEmails)
            // This service is kept for backward compatibility but does not run
            _logger.LogInformation("Interaction Creation Service is DISABLED. Use SQL Job sp_CreateInteractionsFromEmails instead.");
            
            // Just wait indefinitely - don't run any interaction creation
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(60), stoppingToken);
            }
        }

        private void DoWork(object? state)
        {
            try
            {
                _logger.LogInformation("Interaction creation cycle started at {Time}", DateTime.UtcNow);

                var connString = _configuration.GetConnectionString("DefaultConnection");
                if (string.IsNullOrWhiteSpace(connString))
                {
                    _logger.LogError("Missing ConnectionStrings:DefaultConnection in configuration");
                    return;
                }

                using var db = new Database(connString, _loggerFactory.CreateLogger<Database>());

                // Get emails without interactions
                var unassignedEmails = db.GetUnassignedEmails();
                _logger.LogInformation("Found {Count} emails without interactions", unassignedEmails.Count);

                foreach (var email in unassignedEmails)
                {
                    try
                    {
                        CreateInteractionFromEmail(email, db);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error creating interaction for email {MessageId}", email.MessageId);
                    }
                }

                _logger.LogInformation("Interaction creation cycle completed at {Time}", DateTime.UtcNow);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in interaction creation service");
            }
        }

        private void CreateInteractionFromEmail(EmailDump email, Database db)
        {
            try
            {
                // CRITICAL: Re-check if email still has no interaction (race condition prevention)
                var currentInteractionId = db.GetEmailInteractionId(email.Id);
                if (currentInteractionId != null)
                {
                    _logger.LogDebug("Skipping email {EmailId} - already has interaction {InteractionId}", email.Id, currentInteractionId);
                    return;
                }
                
                // EMAIL THREADING: Check if this email belongs to an existing conversation
                // If so, link to existing Interaction instead of creating a new one
                if (!string.IsNullOrEmpty(email.ConversationId))
                {
                    var existingInteractionId = db.FindInteractionByConversationId(email.ConversationId);
                    if (existingInteractionId != null)
                    {
                        // Thread this email under existing interaction
                        db.LinkEmailToInteraction(email.Id, existingInteractionId);
                        _logger.LogInformation("Threaded email {EmailId} to existing interaction {InteractionId}", email.Id, existingInteractionId);
                        return;
                    }
                }
                
                // Generate ticket ID
                var ticketId = GenerateTicketId();

                // Extract name from email address (use part before @)
                var name = ExtractNameFromEmail(email.FromEmailId);

                var interaction = new Interaction
                {
                    Id = Guid.NewGuid().ToString(),
                    TicketId = ticketId,
                    Name = name,
                    EmailId = email.FromEmailId,
                    Status = "Open",
                    Subject = email.Subject,
                    AssignedToUserId = null,
                    EmailConfigId = email.EmailConfigId, // CRITICAL: Preserve EmailConfigId from the email
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = "System",
                    UpdatedAt = null,
                    UpdatedBy = null,
                    ResolvedAt = null
                };

                db.CreateInteraction(interaction);
                db.UpdateEmailWithInteraction(email.Id, interaction.Id);

                _logger.LogInformation("Created interaction {TicketId} for email from {FromEmail}", ticketId, email.FromEmailId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating interaction for email {MessageId}", email.MessageId);
                throw;
            }
        }

        private string GenerateTicketId()
        {
            // Generate ticket ID in format: TKT-YYYYMMDD-XXXXX
            var datePart = DateTime.UtcNow.ToString("yyyyMMdd");
            var randomPart = _random.Next(10000, 99999);
            return $"TKT-{datePart}-{randomPart}";
        }

        private string ExtractNameFromEmail(string email)
        {
            if (string.IsNullOrEmpty(email)) return "Unknown";

            var atIndex = email.IndexOf('@');
            if (atIndex > 0)
            {
                var localPart = email.Substring(0, atIndex);
                // Capitalize first letter only if localPart is not empty
                if (localPart.Length > 0)
                {
                    return char.ToUpper(localPart[0]) + (localPart.Length > 1 ? localPart.Substring(1) : "");
                }
            }

            return email;
        }

        public override async Task StopAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Interaction Creation Service is stopping.");
            _timer?.Change(Timeout.Infinite, 0);
            await base.StopAsync(stoppingToken);
        }

        public override void Dispose()
        {
            _timer?.Dispose();
            base.Dispose();
        }
    }
}
