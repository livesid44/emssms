using System.Collections.Concurrent;
using Microsoft.Data.SqlClient;
using Azure.Identity;
using Microsoft.Graph;
using Microsoft.Graph.Models;
using Microsoft.Graph.Users.Item.SendMail;

namespace EmailManagementAPI.Services
{
    public class EmailSendingBackgroundService : BackgroundService
    {
        private readonly ILogger<EmailSendingBackgroundService> _logger;
        private readonly IConfiguration _configuration;
        private readonly IServiceProvider _serviceProvider;
        private Timer? _timer;
        private int _sendingIntervalSeconds = 60; // Default 1 minute
        private bool _isEnabled = false;
        private DateTime? _lastRunTime;
        private string _lastRunStatus = "Not started";
        private int _lastSentCount = 0;
        private int _lastFailedCount = 0;
        private readonly string _logDirectory;

        // Static instance for accessing from controller
        private static EmailSendingBackgroundService? _instance;
        public static EmailSendingBackgroundService? Instance => _instance;

        public EmailSendingBackgroundService(
            ILogger<EmailSendingBackgroundService> logger,
            IConfiguration configuration,
            IServiceProvider serviceProvider)
        {
            _logger = logger;
            _configuration = configuration;
            _serviceProvider = serviceProvider;
            _instance = this;
            
            // Load initial settings
            _sendingIntervalSeconds = configuration.GetValue<int>("EmailSending:IntervalSeconds", 60);
            _isEnabled = configuration.GetValue<bool>("EmailSending:Enabled", false);
            
            // Setup log directory
            _logDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Logs");
            Directory.CreateDirectory(_logDirectory);
        }
        
        private void LogToFile(string message)
        {
            try
            {
                var logFile = Path.Combine(_logDirectory, $"EmailSending_{DateTime.Now:yyyyMMdd}.log");
                var logLine = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}";
                File.AppendAllText(logFile, logLine + Environment.NewLine);
            }
            catch { /* Ignore file logging errors */ }
        }
        
        private void LogInfo(string message)
        {
            _logger.LogInformation(message);
            LogToFile($"INF] {message}");
        }
        
        private void LogError(string message, Exception? ex = null)
        {
            _logger.LogError(ex, message);
            LogToFile($"ERR] {message}" + (ex != null ? $" - {ex.Message}" : ""));
        }
        
        private void LogWarning(string message)
        {
            _logger.LogWarning(message);
            LogToFile($"WRN] {message}");
        }

        public bool IsEnabled => _isEnabled;
        public int SendingIntervalSeconds => _sendingIntervalSeconds;
        public DateTime? LastRunTime => _lastRunTime;
        public string LastRunStatus => _lastRunStatus;
        public int LastSentCount => _lastSentCount;
        public int LastFailedCount => _lastFailedCount;

        public void SetEnabled(bool enabled)
        {
            _isEnabled = enabled;
            if (enabled)
            {
                StartTimer();
                LogInfo("Email sending service enabled");
            }
            else
            {
                StopTimer();
                LogInfo("Email sending service disabled");
            }
        }

        public void SetInterval(int seconds)
        {
            if (seconds < 30) seconds = 30; // Minimum 30 seconds
            if (seconds > 3600) seconds = 3600; // Maximum 1 hour
            
            _sendingIntervalSeconds = seconds;
            if (_isEnabled)
            {
                // Restart timer with new interval
                StartTimer();
            }
            LogInfo($"Email sending interval set to {seconds} seconds");
        }

        public async Task TriggerManualSend()
        {
            LogInfo("Manual email send triggered");
            await DoSendingWork();
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            LogInfo("Email Sending Background Service starting");

            // Wait a bit before first execution
            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);

            // Load settings from database if available
            await LoadSettingsFromDatabase();

            if (_isEnabled)
            {
                StartTimer();
            }

            // Keep the service running
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }

        private async Task LoadSettingsFromDatabase()
        {
            try
            {
                var connectionString = _configuration.GetConnectionString("DefaultConnection");
                if (string.IsNullOrEmpty(connectionString)) return;

                using var conn = new SqlConnection(connectionString);
                await conn.OpenAsync();

                // Load enabled state
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT [Value] FROM dbo.Metadata WHERE [Key] = 'EmailSending.Enabled'";
                var result = await cmd.ExecuteScalarAsync();
                if (result != null && bool.TryParse(result.ToString(), out var enabled))
                {
                    _isEnabled = enabled;
                }

                // Load interval
                cmd.CommandText = "SELECT [Value] FROM dbo.Metadata WHERE [Key] = 'EmailSending.IntervalSeconds'";
                result = await cmd.ExecuteScalarAsync();
                if (result != null && int.TryParse(result.ToString(), out var interval))
                {
                    _sendingIntervalSeconds = interval;
                }

                LogInfo($"Email sending settings loaded: Enabled={_isEnabled}, Interval={_sendingIntervalSeconds}s");
            }
            catch (Exception ex)
            {
                LogWarning($"Could not load email sending settings from database, using defaults: {ex.Message}");
            }
        }

        public async Task SaveSettingsToDatabase()
        {
            try
            {
                var connectionString = _configuration.GetConnectionString("DefaultConnection");
                if (string.IsNullOrEmpty(connectionString)) return;

                using var conn = new SqlConnection(connectionString);
                await conn.OpenAsync();

                // Save enabled state
                await UpsertMetadata(conn, "EmailSending.Enabled", _isEnabled.ToString());
                await UpsertMetadata(conn, "EmailSending.IntervalSeconds", _sendingIntervalSeconds.ToString());
            }
            catch (Exception ex)
            {
                LogError("Error saving email sending settings to database", ex);
            }
        }

        private async Task UpsertMetadata(SqlConnection conn, string key, string value)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                IF EXISTS (SELECT 1 FROM dbo.Metadata WHERE [Key] = @Key)
                    UPDATE dbo.Metadata SET [Value] = @Value WHERE [Key] = @Key
                ELSE
                    INSERT INTO dbo.Metadata ([Key], [Value]) VALUES (@Key, @Value)";
            cmd.Parameters.AddWithValue("@Key", key);
            cmd.Parameters.AddWithValue("@Value", value);
            await cmd.ExecuteNonQueryAsync();
        }

        private void StartTimer()
        {
            _timer?.Dispose();
            _timer = new Timer(
                async _ => await DoSendingWork(),
                null,
                TimeSpan.FromSeconds(5), // Start after 5 seconds
                TimeSpan.FromSeconds(_sendingIntervalSeconds)
            );
            LogInfo($"Email sending timer started with interval {_sendingIntervalSeconds} seconds");
        }

        private void StopTimer()
        {
            _timer?.Dispose();
            _timer = null;
            LogInfo("Email sending timer stopped");
        }

        private async Task DoSendingWork()
        {
            if (!_isEnabled)
            {
                return;
            }

            LogInfo($"Email sending cycle started at {DateTime.UtcNow}");
            _lastRunTime = DateTime.UtcNow;
            _lastSentCount = 0;
            _lastFailedCount = 0;

            try
            {
                var connectionString = _configuration.GetConnectionString("DefaultConnection");
                if (string.IsNullOrEmpty(connectionString))
                {
                    _lastRunStatus = "Error: No connection string";
                    LogError("No connection string configured");
                    return;
                }

                // Get pending outgoing emails
                var pendingEmails = await GetPendingOutgoingEmails(connectionString);
                
                if (pendingEmails.Count == 0)
                {
                    _lastRunStatus = "Completed: No pending emails";
                    LogInfo("No pending outgoing emails to send");
                    return;
                }

                LogInfo($"Found {pendingEmails.Count} pending outgoing emails to send");

                // Get email configurations for sending
                var emailConfigs = await GetActiveEmailConfigurations(connectionString);
                
                if (emailConfigs.Count == 0)
                {
                    _lastRunStatus = "Error: No email configurations";
                    LogError("No active email configurations found");
                    return;
                }

                foreach (var email in pendingEmails)
                {
                    try
                    {
                        // Find the appropriate email config to send from
                        // Use the first active config or match based on interaction's email config
                        var config = emailConfigs.FirstOrDefault();
                        
                        if (config == null)
                        {
                            LogWarning("No active email configuration found for sending");
                            _lastFailedCount++;
                            continue;
                        }

                        LogInfo($"Sending email to {email.ToEmailId}: {email.Subject}");

                        // Send the email via Graph API
                        await SendEmailViaGraph(config, email);

                        // Update the email as sent (IsPendingSend = 0)
                        await MarkEmailAsSent(connectionString, email.Id);

                        // Create action record
                        await CreateSendActionRecord(connectionString, email);

                        _lastSentCount++;
                        LogInfo($"Successfully sent email: {email.Subject}");
                    }
                    catch (Exception ex)
                    {
                        _lastFailedCount++;
                        LogError($"Error sending email: {email.Subject}", ex);
                    }
                }

                _lastRunStatus = $"Completed: {_lastSentCount} sent, {_lastFailedCount} failed";
            }
            catch (Exception ex)
            {
                _lastRunStatus = $"Error: {ex.Message}";
                LogError("Error in email sending cycle", ex);
            }

            LogInfo($"Email sending cycle completed at {DateTime.UtcNow}");
        }

        private async Task<List<PendingEmailData>> GetPendingOutgoingEmails(string connectionString)
        {
            var emails = new List<PendingEmailData>();

            using var conn = new SqlConnection(connectionString);
            await conn.OpenAsync();

            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT TOP 50 e.Id, e.FromEmailId, e.ToEmailId, e.Subject, e.BodyHtml, e.BodyPlainText, 
                       e.InteractionId, e.CreatedBy
                FROM dbo.EmailDump e
                WHERE e.Direction = 'Outgoing' AND e.IsPendingSend = 1
                ORDER BY e.CreatedAt ASC";

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                emails.Add(new PendingEmailData
                {
                    Id = reader.GetString(0),
                    FromEmailId = reader.IsDBNull(1) ? "" : reader.GetString(1),
                    ToEmailId = reader.IsDBNull(2) ? "" : reader.GetString(2),
                    Subject = reader.IsDBNull(3) ? "" : reader.GetString(3),
                    BodyHtml = reader.IsDBNull(4) ? "" : reader.GetString(4),
                    BodyPlainText = reader.IsDBNull(5) ? "" : reader.GetString(5),
                    InteractionId = reader.IsDBNull(6) ? null : reader.GetString(6),
                    CreatedBy = reader.IsDBNull(7) ? "System" : reader.GetString(7)
                });
            }

            return emails;
        }

        private async Task<List<EmailConfigData>> GetActiveEmailConfigurations(string connectionString)
        {
            var configs = new List<EmailConfigData>();

            using var conn = new SqlConnection(connectionString);
            await conn.OpenAsync();

            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT Id, EmailId, TenantId, ClientId, ClientSecret, MailboxUserPrincipalName
                FROM dbo.EmailConfiguration
                WHERE IsActive = 1";

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                configs.Add(new EmailConfigData
                {
                    Id = reader.GetInt32(0),
                    EmailId = reader.GetString(1),
                    TenantId = reader.GetString(2),
                    ClientId = reader.GetString(3),
                    ClientSecret = reader.GetString(4),
                    MailboxUserPrincipalName = reader.GetString(5)
                });
            }

            return configs;
        }

        private async Task SendEmailViaGraph(EmailConfigData config, PendingEmailData email)
        {
            LogInfo($"Creating Graph client for {config.MailboxUserPrincipalName}");
            
            // Create Graph client with the email configuration
            var credential = new ClientSecretCredential(
                config.TenantId,
                config.ClientId,
                config.ClientSecret
            );

            var graphClient = new GraphServiceClient(credential);

            // Create the email message
            var message = new Message
            {
                Subject = email.Subject,
                Body = new ItemBody
                {
                    ContentType = BodyType.Html,
                    Content = email.BodyHtml ?? email.BodyPlainText
                },
                ToRecipients = new List<Recipient>
                {
                    new Recipient
                    {
                        EmailAddress = new EmailAddress
                        {
                            Address = email.ToEmailId
                        }
                    }
                }
            };

            // Send the email
            await graphClient.Users[config.MailboxUserPrincipalName]
                .SendMail
                .PostAsync(new SendMailPostRequestBody
                {
                    Message = message,
                    SaveToSentItems = true
                });

            LogInfo($"Email sent via Graph API to {email.ToEmailId}");
        }

        private async Task MarkEmailAsSent(string connectionString, string emailId)
        {
            using var conn = new SqlConnection(connectionString);
            await conn.OpenAsync();

            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                UPDATE dbo.EmailDump 
                SET IsPendingSend = 0, SentDateTimeUtc = @SentDate
                WHERE Id = @EmailId";
            cmd.Parameters.AddWithValue("@EmailId", emailId);
            cmd.Parameters.AddWithValue("@SentDate", DateTime.UtcNow);
            await cmd.ExecuteNonQueryAsync();
        }

        private async Task CreateSendActionRecord(string connectionString, PendingEmailData email)
        {
            if (string.IsNullOrEmpty(email.InteractionId)) return;

            using var conn = new SqlConnection(connectionString);
            await conn.OpenAsync();

            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                INSERT INTO dbo.Actions (Id, InteractionId, ActionType, Remarks, ActionDateTime, 
                                         PerformedByUserId, PerformedByName, CreatedAt, CreatedBy)
                VALUES (@Id, @InteractionId, 'EmailSent', @Remarks, @ActionDateTime, 
                        1, @PerformedByName, @CreatedAt, 'System')";
            
            cmd.Parameters.AddWithValue("@Id", Guid.NewGuid().ToString());
            cmd.Parameters.AddWithValue("@InteractionId", email.InteractionId);
            cmd.Parameters.AddWithValue("@Remarks", $"Email sent to {email.ToEmailId}: {email.Subject}");
            cmd.Parameters.AddWithValue("@ActionDateTime", DateTime.UtcNow);
            cmd.Parameters.AddWithValue("@PerformedByName", email.CreatedBy);
            cmd.Parameters.AddWithValue("@CreatedAt", DateTime.UtcNow);
            
            await cmd.ExecuteNonQueryAsync();
        }

        public override async Task StopAsync(CancellationToken cancellationToken)
        {
            LogInfo("Email Sending Background Service stopping");
            StopTimer();
            await base.StopAsync(cancellationToken);
        }

        public override void Dispose()
        {
            _timer?.Dispose();
            base.Dispose();
        }

        // Internal classes for data
        private class PendingEmailData
        {
            public string Id { get; set; } = "";
            public string FromEmailId { get; set; } = "";
            public string ToEmailId { get; set; } = "";
            public string Subject { get; set; } = "";
            public string BodyHtml { get; set; } = "";
            public string BodyPlainText { get; set; } = "";
            public string? InteractionId { get; set; }
            public string CreatedBy { get; set; } = "";
        }

        private class EmailConfigData
        {
            public int Id { get; set; }
            public string EmailId { get; set; } = "";
            public string TenantId { get; set; } = "";
            public string ClientId { get; set; } = "";
            public string ClientSecret { get; set; } = "";
            public string MailboxUserPrincipalName { get; set; } = "";
        }
    }
}
