using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace MailGraphSqlite.Services
{
    public class EmailPollingService : BackgroundService
    {
        private readonly ILogger<EmailPollingService> _logger;
        private readonly IConfiguration _configuration;
        private readonly ILoggerFactory _loggerFactory;
        private Timer? _timer;
        private bool _isProcessing = false;
        private readonly object _lockObject = new object();
        private string _logFilePath = "Logs";

        public EmailPollingService(ILogger<EmailPollingService> logger, IConfiguration configuration, ILoggerFactory loggerFactory)
        {
            _logger = logger;
            _configuration = configuration;
            _loggerFactory = loggerFactory;
            _logFilePath = configuration.GetValue<string>("AppSettings:LogFilePath") ?? "Logs";
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Email Polling Service is starting.");
            WriteToLogFile("========================================");
            WriteToLogFile("Email Polling Service started");

            // Wait a bit before first execution
            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

            var pollingIntervalSeconds = _configuration.GetValue<int>("AppSettings:PollingIntervalSeconds", 60);
            
            _timer = new Timer(DoWork, null, TimeSpan.Zero, TimeSpan.FromSeconds(pollingIntervalSeconds));

            // Keep the service running
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
            }
        }

        private void WriteToLogFile(string message)
        {
            try
            {
                Directory.CreateDirectory(_logFilePath);
                var logFile = Path.Combine(_logFilePath, $"EmailPolling_{DateTime.Now:yyyyMMdd}.log");
                var logLine = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}";
                File.AppendAllText(logFile, logLine + Environment.NewLine);
            }
            catch { /* Ignore logging failures */ }
        }

        private async void DoWork(object? state)
        {
            // Prevent concurrent executions
            lock (_lockObject)
            {
                if (_isProcessing)
                {
                    WriteToLogFile("SKIPPED: Previous polling cycle still running");
                    _logger.LogWarning("Skipping poll cycle - previous cycle still running");
                    return;
                }
                _isProcessing = true;
            }

            try
            {
                WriteToLogFile("========================================");
                WriteToLogFile("Email polling cycle started");
                _logger.LogInformation("Email polling cycle started at {Time}", DateTime.Now);

                var connString = _configuration.GetConnectionString("DefaultConnection");
                if (string.IsNullOrWhiteSpace(connString))
                {
                    WriteToLogFile("ERROR: Missing ConnectionStrings:DefaultConnection in configuration");
                    _logger.LogError("Missing ConnectionStrings:DefaultConnection in configuration");
                    return;
                }

                using var db = new Database(connString, _loggerFactory.CreateLogger<Database>());
                db.EnsureSchema();

                // Get all active email configurations
                var emailConfigs = db.GetActiveEmailConfigurations();
                WriteToLogFile($"Found {emailConfigs.Count} active email configurations");
                _logger.LogInformation("Found {Count} active email configurations", emailConfigs.Count);

                int successCount = 0;
                int failedCount = 0;
                int totalEmails = 0;

                foreach (var config in emailConfigs)
                {
                    try
                    {
                        WriteToLogFile("----------------------------------------");
                        var result = await ProcessEmailConfigurationSequentially(config, db);
                        if (result.success)
                        {
                            successCount++;
                            totalEmails += result.emailCount;
                        }
                        else
                        {
                            failedCount++;
                        }
                    }
                    catch (Exception ex)
                    {
                        failedCount++;
                        WriteToLogFile($"ERROR processing {config.MailboxUserPrincipalName}: {ex.Message}");
                        _logger.LogError(ex, "Error processing email configuration {EmailId}", config.EmailId);
                    }
                }

                WriteToLogFile("========================================");
                WriteToLogFile($"Email polling cycle completed: {successCount} succeeded, {failedCount} failed, {totalEmails} emails processed");
                _logger.LogInformation("Email polling cycle completed: {Success} succeeded, {Failed} failed, {Total} emails", successCount, failedCount, totalEmails);
            }
            catch (Exception ex)
            {
                WriteToLogFile($"CRITICAL ERROR in email polling service: {ex.Message}");
                _logger.LogError(ex, "Error in email polling service");
            }
            finally
            {
                lock (_lockObject)
                {
                    _isProcessing = false;
                }
            }
        }

        private async Task<(bool success, int emailCount)> ProcessEmailConfigurationSequentially(MailGraphSqlite.Models.EmailConfiguration config, Database db)
        {
            WriteToLogFile($"Processing mailbox: {config.MailboxUserPrincipalName} (ConfigId={config.Id})");
            _logger.LogInformation("Processing emails for {Mailbox} (ConfigId={ConfigId})", config.MailboxUserPrincipalName, config.Id);

            try
            {
                var settings = new AppSettings
                {
                    TenantId = config.TenantId,
                    ClientId = config.ClientId,
                    ClientSecret = config.ClientSecret,
                    MailboxUserPrincipalName = config.MailboxUserPrincipalName,
                    Scopes = new[] { "https://graph.microsoft.com/.default" },
                    PageSize = _configuration.GetValue<int>("AppSettings:PageSize", 50),
                    AttachmentStoragePath = _configuration.GetValue<string>("AppSettings:AttachmentStoragePath") ?? "Attachments"
                };

                // Step 1: Get Graph API token
                WriteToLogFile($"  Step 1: Getting Graph API token...");
                var authProvider = new GraphAuthProvider(settings.TenantId, settings.ClientId, settings.ClientSecret, settings.Scopes);
                
                try
                {
                    var token = await authProvider.GetAccessTokenAsync();
                    if (string.IsNullOrEmpty(token))
                    {
                        WriteToLogFile($"  ERROR: Failed to get Graph API token - token is empty");
                        return (false, 0);
                    }
                    WriteToLogFile($"  Step 1 completed: Token acquired successfully");
                }
                catch (Exception tokenEx)
                {
                    WriteToLogFile($"  ERROR: Failed to get Graph API token - {tokenEx.Message}");
                    _logger.LogError(tokenEx, "Failed to get token for {Mailbox}", config.MailboxUserPrincipalName);
                    return (false, 0);
                }

                // Step 2: Create Graph client and fetch emails from INBOX only
                // Note: Interactions are now created immediately when emails are inserted (with threading support)
                WriteToLogFile($"  Step 2: Fetching emails from INBOX folder via Graph API...");
                var graphClient = GraphHelper.CreateGraphClient(authProvider);
                var helper = new GraphHelper(graphClient, db, settings, _loggerFactory.CreateLogger<GraphHelper>());

                // Pass configId for separate metadata tracking per email configuration
                // Interactions are created/threaded immediately during email processing
                await helper.FetchAndStoreEmailsAsync(config.Id);
                
                // Step 3: Handle any orphaned emails (legacy fallback)
                WriteToLogFile($"  Step 3: Checking for any orphaned emails...");
                CreateInteractionsForUnassignedEmails(db, config.Id);
                
                WriteToLogFile($"  Completed processing emails for {config.MailboxUserPrincipalName}");
                _logger.LogInformation("Completed processing emails for {Mailbox}", config.MailboxUserPrincipalName);
                
                return (true, 0); // GraphHelper handles the email count internally
            }
            catch (Exception ex)
            {
                WriteToLogFile($"  ERROR: {ex.Message}");
                _logger.LogError(ex, "Error processing mailbox {Mailbox}", config.MailboxUserPrincipalName);
                return (false, 0);
            }
        }

        private void CreateInteractionsForUnassignedEmails(Database db, int configId)
        {
            try
            {
                var unassignedEmails = db.GetUnassignedEmails();
                int created = 0;
                int skipped = 0;
                
                foreach (var email in unassignedEmails)
                {
                    try
                    {
                        // CRITICAL: Re-check if email still has no interaction (race condition prevention)
                        // The GraphHelper creates interactions immediately when emails are inserted
                        // This check prevents duplicate interaction creation
                        var currentInteractionId = db.GetEmailInteractionId(email.Id);
                        if (currentInteractionId != null)
                        {
                            skipped++;
                            continue;
                        }
                        
                        // Generate ticket ID in format TKT-YYYYMMDD-XXXXX
                        var ticketId = $"TKT-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString().Substring(0, 5).ToUpper()}";
                        
                        var interaction = new MailGraphSqlite.Models.Interaction
                        {
                            Id = Guid.NewGuid().ToString(),
                            TicketId = ticketId,
                            Name = email.FromEmailId ?? "Unknown",
                            EmailId = email.FromEmailId ?? "",
                            Status = "Open",
                            Subject = email.Subject,
                            EmailConfigId = configId, // Set EmailConfigId for filtering
                            CreatedAt = DateTime.Now,
                            CreatedBy = "System"
                        };
                        
                        db.CreateInteraction(interaction);
                        db.UpdateEmailWithInteraction(email.Id, interaction.Id);
                        created++;
                        
                        WriteToLogFile($"    Created ticket {ticketId} for email from {email.FromEmailId}");
                    }
                    catch (Exception ex)
                    {
                        WriteToLogFile($"    ERROR creating interaction for email {email.Id}: {ex.Message}");
                    }
                }
                
                WriteToLogFile($"  Step 3 completed: Created {created} interactions, skipped {skipped} (already linked)");
            }
            catch (Exception ex)
            {
                WriteToLogFile($"  ERROR in CreateInteractionsForUnassignedEmails: {ex.Message}");
            }
        }

        public override async Task StopAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Email Polling Service is stopping.");
            WriteToLogFile("Email Polling Service stopped");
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
