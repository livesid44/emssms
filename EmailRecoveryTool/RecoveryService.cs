using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Azure.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Graph;
using Microsoft.Graph.Models;

namespace EmailRecoveryTool
{
    public class RecoveryService
    {
        private readonly string _connectionString;
        private readonly IConfiguration _configuration;
        private readonly ILogger<RecoveryService> _logger;
        private const string RECOVERY_CUTOFF_DATE = "2024-12-22"; // Dec 22, 2024

        public RecoveryService(string connectionString, IConfiguration configuration, ILoggerFactory loggerFactory)
        {
            _connectionString = connectionString ?? throw new ArgumentNullException(nameof(connectionString));
            _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
            _logger = loggerFactory.CreateLogger<RecoveryService>();
        }

        public async Task RecoverEmailsAsync()
        {
            _logger.LogInformation("Step 1: Querying EmailAudit for duplicate entries since {CutoffDate}", RECOVERY_CUTOFF_DATE);
            
            var duplicateEmails = await GetDuplicateEmailsFromAuditAsync();
            
            if (duplicateEmails.Count == 0)
            {
                _logger.LogInformation("No duplicate emails found in EmailAudit since {CutoffDate}", RECOVERY_CUTOFF_DATE);
                return;
            }

            _logger.LogInformation("Found {Count} duplicate email entries to recover", duplicateEmails.Count);
            _logger.LogInformation("");

            // Get all active email configurations
            var allConfigs = await GetAllActiveEmailConfigurationsAsync();
            if (allConfigs.Count == 0)
            {
                _logger.LogError("No active EmailConfigurations found in database");
                return;
            }

            _logger.LogInformation("Found {Count} active email configurations to search", allConfigs.Count);
            _logger.LogInformation("");

            int totalRecovered = 0;
            int totalFailed = 0;
            int totalSkipped = 0;

            // For each duplicate email, try all email configurations until we find the email
            foreach (var auditEmail in duplicateEmails)
            {
                var recovered = false;

                // If EmailConfigId is specified, try that one first
                if (auditEmail.EmailConfigId > 0)
                {
                    var primaryConfig = allConfigs.FirstOrDefault(c => c.Id == auditEmail.EmailConfigId);
                    if (primaryConfig != null)
                    {
                        try
                        {
                            var graphClient = CreateGraphClient(primaryConfig);
                            await RecoverSingleEmailAsync(graphClient, primaryConfig, auditEmail);
                            totalRecovered++;
                            recovered = true;
                            continue;
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "Failed to recover from primary config {ConfigId}, will try other configs", auditEmail.EmailConfigId);
                        }
                    }
                }

                // If EmailConfigId is null or recovery failed, try all configurations
                if (!recovered)
                {
                    foreach (var config in allConfigs)
                    {
                        try
                        {
                            var graphClient = CreateGraphClient(config);
                            var found = await TryRecoverSingleEmailAsync(graphClient, config, auditEmail);
                            if (found)
                            {
                                totalRecovered++;
                                recovered = true;
                                break; // Found it, move to next email
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogDebug(ex, "Email not found in config {ConfigId}, trying next", config.Id);
                        }
                    }
                }

                if (!recovered)
                {
                    _logger.LogWarning("Could not recover email: MessageId={MessageId}, From={From}, Subject={Subject} - not found in any mailbox", 
                        auditEmail.MessageId, auditEmail.FromEmail, auditEmail.Subject?.Substring(0, Math.Min(50, auditEmail.Subject?.Length ?? 0)));
                    totalFailed++;
                }
            }

            _logger.LogInformation("");
            _logger.LogInformation("========== Recovery Summary ==========");
            _logger.LogInformation("Total emails processed: {Total}", duplicateEmails.Count);
            _logger.LogInformation("Successfully recovered: {Recovered}", totalRecovered);
            _logger.LogInformation("Failed (not found): {Failed}", totalFailed);
            _logger.LogInformation("======================================");
        }

        private async Task<List<AuditEmail>> GetDuplicateEmailsFromAuditAsync()
        {
            var emails = new List<AuditEmail>();

            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            var sql = @"
                SELECT 
                    EmailConfigId,
                    MessageId,
                    InternetMessageId,
                    FromEmail,
                    Subject,
                    ReceivedDateTimeUtc
                FROM dbo.EmailAudit
                WHERE ProcessingStatus = 'Duplicate'
                  AND ReceivedDateTimeUtc >= @CutoffDate
                ORDER BY ReceivedDateTimeUtc ASC";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@CutoffDate", DateTime.Parse(RECOVERY_CUTOFF_DATE));

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                emails.Add(new AuditEmail
                {
                    EmailConfigId = reader.IsDBNull(0) ? 0 : reader.GetInt32(0),
                    MessageId = reader.IsDBNull(1) ? null : reader.GetString(1),
                    InternetMessageId = reader.IsDBNull(2) ? null : reader.GetString(2),
                    FromEmail = reader.IsDBNull(3) ? null : reader.GetString(3),
                    Subject = reader.IsDBNull(4) ? null : reader.GetString(4),
                    ReceivedDateTimeUtc = reader.IsDBNull(5) ? DateTime.MinValue : reader.GetDateTime(5)
                });
            }

            return emails;
        }

        private async Task<List<EmailConfiguration>> GetAllActiveEmailConfigurationsAsync()
        {
            var configs = new List<EmailConfiguration>();

            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            var sql = @"
                SELECT Id, EmailId, TenantId, ClientId, ClientSecret, MailboxUserPrincipalName
                FROM dbo.EmailConfiguration
                WHERE IsActive = 1
                ORDER BY Id";

            using var cmd = new SqlCommand(sql, conn);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                configs.Add(new EmailConfiguration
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

        private GraphServiceClient CreateGraphClient(EmailConfiguration config)
        {
            var credential = new ClientSecretCredential(
                config.TenantId,
                config.ClientId,
                config.ClientSecret);

            return new GraphServiceClient(credential);
        }

        private async Task RecoverSingleEmailAsync(GraphServiceClient graphClient, EmailConfiguration config, AuditEmail auditEmail)
        {
            var found = await TryRecoverSingleEmailAsync(graphClient, config, auditEmail);
            if (!found)
            {
                throw new Exception($"Email not found in mailbox {config.MailboxUserPrincipalName}");
            }
        }

        private async Task<bool> TryRecoverSingleEmailAsync(GraphServiceClient graphClient, EmailConfiguration config, AuditEmail auditEmail)
        {
            _logger.LogInformation("Attempting recovery from {Mailbox}: MessageId={MessageId}, From={From}, Subject={Subject}", 
                config.MailboxUserPrincipalName,
                auditEmail.MessageId, 
                auditEmail.FromEmail, 
                auditEmail.Subject?.Substring(0, Math.Min(50, auditEmail.Subject?.Length ?? 0)));

            // Fetch the email from Graph API using MessageId
            if (string.IsNullOrEmpty(auditEmail.MessageId))
            {
                _logger.LogWarning("MessageId is null, cannot fetch from Graph API");
                return false;
            }

            var selectFields = new[]
            {
                "id",
                "internetMessageId",
                "conversationId",
                "subject",
                "body",
                "bodyPreview",
                "sentDateTime",
                "receivedDateTime",
                "from",
                "toRecipients",
                "ccRecipients",
                "bccRecipients",
                "hasAttachments"
            };

            try
            {
                var message = await graphClient.Users[config.MailboxUserPrincipalName]
                    .Messages[auditEmail.MessageId]
                    .GetAsync(requestConfiguration =>
                    {
                        requestConfiguration.QueryParameters.Select = selectFields;
                    });

                if (message == null)
                {
                    _logger.LogDebug("Email not found in mailbox {Mailbox}", config.MailboxUserPrincipalName);
                    return false;
                }

                // Insert into EmailDump
                await InsertEmailIntoDumpAsync(message, config.Id);

                // Download and save attachments if any
                if (message.HasAttachments == true)
                {
                    await DownloadAttachmentsAsync(graphClient, config.MailboxUserPrincipalName, message);
                }

                _logger.LogInformation("✓ Successfully recovered from {Mailbox}: {Subject}", 
                    config.MailboxUserPrincipalName, message.Subject);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Email not found in mailbox {Mailbox}", config.MailboxUserPrincipalName);
                return false;
            }
        }

        private async Task InsertEmailIntoDumpAsync(Message message, int emailConfigId)
        {
            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            var sql = @"
                INSERT INTO dbo.EmailDump (
                    Id, MessageId, InternetMessageId, ConversationId,
                    FromEmailId, ToEmailId, CcEmailId, BccEmailId,
                    Subject, BodyPlainText, BodyHtml,
                    IsActive, Direction, CreatedAt, CreatedBy,
                    SentDateTimeUtc, ReceivedDateTimeUtc, EmailConfigId
                )
                VALUES (
                    @Id, @MessageId, @InternetMessageId, @ConversationId,
                    @FromEmailId, @ToEmailId, @CcEmailId, @BccEmailId,
                    @Subject, @BodyPlainText, @BodyHtml,
                    1, 'Incoming', GETUTCDATE(), 'RecoveryTool',
                    @SentDateTimeUtc, @ReceivedDateTimeUtc, @EmailConfigId
                )";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Id", message.Id ?? Guid.NewGuid().ToString());
            cmd.Parameters.AddWithValue("@MessageId", message.Id ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@InternetMessageId", message.InternetMessageId ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@ConversationId", message.ConversationId ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@FromEmailId", message.From?.EmailAddress?.Address ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@ToEmailId", string.Join("; ", message.ToRecipients?.Select(r => r.EmailAddress?.Address ?? "") ?? Array.Empty<string>()));
            cmd.Parameters.AddWithValue("@CcEmailId", string.Join("; ", message.CcRecipients?.Select(r => r.EmailAddress?.Address ?? "") ?? Array.Empty<string>()));
            cmd.Parameters.AddWithValue("@BccEmailId", string.Join("; ", message.BccRecipients?.Select(r => r.EmailAddress?.Address ?? "") ?? Array.Empty<string>()));
            cmd.Parameters.AddWithValue("@Subject", message.Subject ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@BodyPlainText", message.Body?.ContentType == BodyType.Text ? message.Body.Content : (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@BodyHtml", message.Body?.ContentType == BodyType.Html ? message.Body.Content : (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@SentDateTimeUtc", message.SentDateTime?.UtcDateTime ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@ReceivedDateTimeUtc", message.ReceivedDateTime?.UtcDateTime ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@EmailConfigId", emailConfigId);

            await cmd.ExecuteNonQueryAsync();
        }

        private async Task DownloadAttachmentsAsync(GraphServiceClient graphClient, string userPrincipalName, Message message)
        {
            try
            {
                var attachments = await graphClient.Users[userPrincipalName]
                    .Messages[message.Id]
                    .Attachments
                    .GetAsync();

                if (attachments?.Value == null || !attachments.Value.Any())
                    return;

                var attachmentDir = _configuration["AttachmentStoragePath"] ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Attachments");
                Directory.CreateDirectory(attachmentDir);

                using var conn = new SqlConnection(_connectionString);
                await conn.OpenAsync();

                foreach (var attachment in attachments.Value)
                {
                    if (attachment is FileAttachment fileAttachment && fileAttachment.ContentBytes != null)
                    {
                        var fileName = SanitizeFileName(fileAttachment.Name ?? "unnamed");
                        var filePath = Path.Combine(attachmentDir, $"{message.Id}_{fileName}");
                        
                        await File.WriteAllBytesAsync(filePath, fileAttachment.ContentBytes);

                        // Insert into Attachments table
                        var sql = @"
                            INSERT INTO dbo.Attachments (Id, EmailDumpId, FileName, FilePath, ContentType, Size, CreatedAt)
                            VALUES (@Id, @EmailDumpId, @FileName, @FilePath, @ContentType, @Size, GETUTCDATE())";

                        using var cmd = new SqlCommand(sql, conn);
                        cmd.Parameters.AddWithValue("@Id", fileAttachment.Id ?? Guid.NewGuid().ToString());
                        cmd.Parameters.AddWithValue("@EmailDumpId", message.Id);
                        cmd.Parameters.AddWithValue("@FileName", fileName);
                        cmd.Parameters.AddWithValue("@FilePath", filePath);
                        cmd.Parameters.AddWithValue("@ContentType", fileAttachment.ContentType ?? "application/octet-stream");
                        cmd.Parameters.AddWithValue("@Size", fileAttachment.Size ?? 0);

                        await cmd.ExecuteNonQueryAsync();

                        _logger.LogInformation("Downloaded attachment: {FileName} ({Size} bytes)", fileName, fileAttachment.Size);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error downloading attachments for message {MessageId}", message.Id);
            }
        }

        private string SanitizeFileName(string fileName)
        {
            var invalidChars = Path.GetInvalidFileNameChars();
            return string.Join("_", fileName.Split(invalidChars, StringSplitOptions.RemoveEmptyEntries));
        }
    }

    public class AuditEmail
    {
        public int EmailConfigId { get; set; }
        public string? MessageId { get; set; }
        public string? InternetMessageId { get; set; }
        public string? FromEmail { get; set; }
        public string? Subject { get; set; }
        public DateTime ReceivedDateTimeUtc { get; set; }
    }

    public class EmailConfiguration
    {
        public int Id { get; set; }
        public string EmailId { get; set; } = string.Empty;
        public string TenantId { get; set; } = string.Empty;
        public string ClientId { get; set; } = string.Empty;
        public string ClientSecret { get; set; } = string.Empty;
        public string MailboxUserPrincipalName { get; set; } = string.Empty;
    }
}
