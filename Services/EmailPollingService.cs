using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using System;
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

        public EmailPollingService(ILogger<EmailPollingService> logger, IConfiguration configuration, ILoggerFactory loggerFactory)
        {
            _logger = logger;
            _configuration = configuration;
            _loggerFactory = loggerFactory;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Email Polling Service is starting.");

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

        private async void DoWork(object? state)
        {
            try
            {
                _logger.LogInformation("Email polling cycle started at {Time}", DateTime.UtcNow);

                var connString = _configuration.GetConnectionString("DefaultConnection");
                if (string.IsNullOrWhiteSpace(connString))
                {
                    _logger.LogError("Missing ConnectionStrings:DefaultConnection in configuration");
                    return;
                }

                using var db = new Database(connString, _loggerFactory.CreateLogger<Database>());
                db.EnsureSchema();

                // Get all active email configurations
                var emailConfigs = db.GetActiveEmailConfigurations();
                _logger.LogInformation("Found {Count} active email configurations", emailConfigs.Count);

                foreach (var config in emailConfigs)
                {
                    try
                    {
                        await ProcessEmailConfiguration(config, db);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error processing email configuration {EmailId}", config.EmailId);
                    }
                }

                _logger.LogInformation("Email polling cycle completed at {Time}", DateTime.UtcNow);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in email polling service");
            }
        }

        private async Task ProcessEmailConfiguration(MailGraphSqlite.Models.EmailConfiguration config, Database db)
        {
            try
            {
                _logger.LogInformation("Processing emails for {Mailbox}", config.MailboxUserPrincipalName);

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

                var authProvider = new GraphAuthProvider(settings.TenantId, settings.ClientId, settings.ClientSecret, settings.Scopes);
                var graphClient = GraphHelper.CreateGraphClient(authProvider);
                var helper = new GraphHelper(graphClient, db, settings, _loggerFactory.CreateLogger<GraphHelper>());

                await helper.FetchAndStoreEmailsAsync();
                
                _logger.LogInformation("Completed processing emails for {Mailbox}", config.MailboxUserPrincipalName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing mailbox {Mailbox}", config.MailboxUserPrincipalName);
            }
        }

        public override async Task StopAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Email Polling Service is stopping.");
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
