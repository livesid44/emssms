using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Azure.Identity;
using Microsoft.Graph;
using Microsoft.Graph.Models;
using Microsoft.Graph.Users.Item.SendMail;
using Serilog;

namespace MailGraphSqlite.Services
{
    /// <summary>
    /// Hosted service wrapper for EmailSendingService
    /// </summary>
    public class EmailSendingHostedService : BackgroundService
    {
        private readonly IConfiguration _configuration;
        private Timer? _timer;
        private bool _isRunning = false;
        private readonly string _logDirectory;
        private int _cycleCount = 0;
        
        public EmailSendingHostedService(IConfiguration config)
        {
            _configuration = config;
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
        
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            Log.Information("Email Sending Service starting");
            LogToFile("INF] Email Sending Service starting");
            
            // Wait a bit before starting
            await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken);
            
            var interval = _configuration.GetValue<int>("AppSettings:EmailSendingIntervalSeconds", 60);
            
            _timer = new Timer(
                async _ => await DoSendingWork(),
                null,
                TimeSpan.FromSeconds(10),
                TimeSpan.FromSeconds(interval)
            );
            
            // Keep running until cancelled
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
        
        private async Task DoSendingWork()
        {
            if (_isRunning)
            {
                Log.Warning("Previous email sending cycle still running, skipping this cycle");
                LogToFile("WRN] Previous email sending cycle still running, skipping this cycle");
                return;
            }

            _isRunning = true;
            _cycleCount++;
            var startTime = DateTime.Now;

            try
            {
                Log.Information("Email sending cycle {Cycle} started at {Time}", _cycleCount, startTime);
                LogToFile($"INF] Email sending cycle {_cycleCount} started at {startTime}");

                var connectionString = _configuration.GetConnectionString("DefaultConnection");
                if (string.IsNullOrEmpty(connectionString))
                {
                    Log.Error("No connection string configured");
                    LogToFile("ERR] No connection string configured");
                    return;
                }

                // Get pending outgoing emails
                var pendingEmails = await GetPendingOutgoingEmails(connectionString);

                if (pendingEmails.Count == 0)
                {
                    Log.Information("No pending outgoing emails to send");
                    LogToFile("INF] No pending outgoing emails to send");
                    return;
                }

                Log.Information("Found {Count} pending outgoing emails to send", pendingEmails.Count);
                LogToFile($"INF] Found {pendingEmails.Count} pending outgoing emails to send");

                // Get email configurations for sending
                var emailConfigs = await GetActiveEmailConfigurations(connectionString);

                if (emailConfigs.Count == 0)
                {
                    Log.Error("No active email configurations found");
                    LogToFile("ERR] No active email configurations found");
                    return;
                }

                int sentCount = 0;
                int failedCount = 0;

                foreach (var email in pendingEmails)
                {
                    try
                    {
                        // CRITICAL: Find the appropriate email config to send from based on EmailConfigId
                        // This MUST match to ensure we send from the correct mailbox
                        EmailConfigData? config = null;
                        
                        if (email.EmailConfigId.HasValue)
                        {
                            config = emailConfigs.FirstOrDefault(c => c.Id == email.EmailConfigId.Value);
                        }
                        
                        // FOOLPROOF VALIDATION: Do NOT fallback if no match - this prevents sending from wrong mailbox
                        if (config == null)
                        {
                            var errorMsg = email.EmailConfigId.HasValue
                                ? $"No matching email config found for EmailConfigId {email.EmailConfigId}. Cannot send email to prevent misconfiguration."
                                : $"Email has no EmailConfigId set. Cannot send email to prevent misconfiguration.";
                            
                            Log.Error(errorMsg + " Subject: {Subject}", email.Subject);
                            LogToFile($"ERR] {errorMsg} Subject: {email.Subject}");
                            
                            // Skip this email - don't attempt to send without proper configuration
                            failedCount++;
                            continue;
                        }
                        
                        Log.Information("Using email config {ConfigId}: {Email} to send", config.Id, config.MailboxUserPrincipalName);
                        LogToFile($"INF] Using email config {config.Id}: {config.MailboxUserPrincipalName} to send");

                        Log.Information("Sending email to {To}: {Subject}", email.ToEmailId, email.Subject);
                        LogToFile($"INF] Sending email to {email.ToEmailId}: {email.Subject}");

                        // Send the email via Graph API
                        await SendEmailViaGraph(config, email);

                        // Update the email as sent
                        await MarkEmailAsSent(connectionString, email.Id);

                        // Create action record
                        await CreateSendActionRecord(connectionString, email);

                        sentCount++;
                        Log.Information("Successfully sent email: {Subject}", email.Subject);
                        LogToFile($"INF] Successfully sent email: {email.Subject}");
                    }
                    catch (Exception ex)
                    {
                        failedCount++;
                        Log.Error(ex, "Error sending email: {Subject}", email.Subject);
                        LogToFile($"ERR] Error sending email: {email.Subject} - {ex.Message}");
                        LogToFile($"ERR] Full exception: {ex}");
                    }
                }

                var duration = DateTime.Now - startTime;
                Log.Information("Email sending cycle {Cycle} completed in {Duration}ms: {Sent} sent, {Failed} failed",
                    _cycleCount, duration.TotalMilliseconds, sentCount, failedCount);
                LogToFile($"INF] Email sending cycle {_cycleCount} completed in {duration.TotalMilliseconds}ms: {sentCount} sent, {failedCount} failed");
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Error in email sending cycle {Cycle}", _cycleCount);
                LogToFile($"ERR] Error in email sending cycle {_cycleCount}: {ex.Message}");
                LogToFile($"ERR] Full exception: {ex}");
            }
            finally
            {
                _isRunning = false;
            }
        }

        private async Task<List<PendingEmailData>> GetPendingOutgoingEmails(string connectionString)
        {
            var emails = new List<PendingEmailData>();

            using var conn = new SqlConnection(connectionString);
            await conn.OpenAsync();

            using var cmd = conn.CreateCommand();
            // Join with Interactions to get the EmailConfigId so we know which mailbox to send from
            cmd.CommandText = @"
                SELECT TOP 50 e.Id, e.FromEmailId, e.ToEmailId, e.Subject, e.BodyHtml, e.BodyPlainText, 
                       e.InteractionId, e.CreatedBy, i.EmailConfigId
                FROM dbo.EmailDump e
                LEFT JOIN dbo.Interactions i ON e.InteractionId = i.Id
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
                    CreatedBy = reader.IsDBNull(7) ? "System" : reader.GetString(7),
                    EmailConfigId = reader.IsDBNull(8) ? (int?)null : reader.GetInt32(8)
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
            Log.Information("Creating Graph client for {UPN}", config.MailboxUserPrincipalName);
            LogToFile($"INF] Creating Graph client for {config.MailboxUserPrincipalName}");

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

            Log.Information("Email sent via Graph API to {To}", email.ToEmailId);
            LogToFile($"INF] Email sent via Graph API to {email.ToEmailId}");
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
        
        public override Task StopAsync(CancellationToken cancellationToken)
        {
            Log.Information("Email Sending Service stopping");
            LogToFile("INF] Email Sending Service stopping");
            _timer?.Dispose();
            return base.StopAsync(cancellationToken);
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
            public int? EmailConfigId { get; set; }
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
