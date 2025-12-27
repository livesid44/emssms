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

            // For each duplicate email, systematically scan all email configurations
            foreach (var auditEmail in duplicateEmails)
            {
                var recovered = false;

                _logger.LogInformation("Processing email: From={From}, Subject={Subject}, ReceivedDate={Date}", 
                    auditEmail.FromEmail, 
                    auditEmail.Subject?.Substring(0, Math.Min(50, auditEmail.Subject?.Length ?? 0)),
                    auditEmail.ReceivedDateTimeUtc.ToString("yyyy-MM-dd HH:mm:ss"));

                // Try each email configuration in order (Config 1, then Config 2, etc.)
                for (int i = 0; i < allConfigs.Count; i++)
                {
                    var config = allConfigs[i];
                    
                    try
                    {
                        _logger.LogInformation("  → Trying EmailConfig {ConfigNum}/{Total}: {Mailbox}...", 
                            i + 1, allConfigs.Count, config.MailboxUserPrincipalName);

                        var graphClient = CreateGraphClient(config);
                        var found = await TryRecoverSingleEmailAsync(graphClient, config, auditEmail);
                        
                        if (found)
                        {
                            _logger.LogInformation("  ✓ Found and recovered from EmailConfig {ConfigId}: {Mailbox}", 
                                config.Id, config.MailboxUserPrincipalName);
                            totalRecovered++;
                            recovered = true;
                            break; // Found it, move to next email
                        }
                        else
                        {
                            _logger.LogInformation("  ✗ Not found in EmailConfig {ConfigId}: {Mailbox}", 
                                config.Id, config.MailboxUserPrincipalName);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "  ✗ Error checking EmailConfig {ConfigId}, trying next", config.Id);
                    }
                }

                if (!recovered)
                {
                    _logger.LogWarning("  ⚠ Email NOT FOUND in any mailbox - may have been deleted: InternetMessageId={InternetMessageId}, From={From}", 
                        auditEmail.InternetMessageId ?? "(null)", 
                        auditEmail.FromEmail ?? "(null)");
                    totalFailed++;
                }

                _logger.LogInformation(""); // Blank line between emails for readability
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

            // Check if EmailConfigId column exists in EmailAudit table
            var hasEmailConfigIdColumn = await ColumnExistsAsync(conn, "EmailAudit", "EmailConfigId");

            var sql = hasEmailConfigIdColumn
                ? @"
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
                    ORDER BY ReceivedDateTimeUtc ASC"
                : @"
                    SELECT 
                        NULL AS EmailConfigId,
                        MessageId,
                        InternetMessageId,
                        FromEmail,
                        Subject,
                        ReceivedDateTimeUtc
                    FROM dbo.EmailAudit
                    WHERE ProcessingStatus = 'Duplicate'
                      AND ReceivedDateTimeUtc >= @CutoffDate
                    ORDER BY ReceivedDateTimeUtc ASC";

            _logger.LogInformation("EmailConfigId column {Status} in EmailAudit table - will {Strategy}",
                hasEmailConfigIdColumn ? "EXISTS" : "DOES NOT EXIST",
                hasEmailConfigIdColumn ? "try to use it as hint" : "scan all mailboxes for each email");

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

        private async Task<bool> ColumnExistsAsync(SqlConnection conn, string tableName, string columnName)
        {
            var sql = @"
                SELECT COUNT(*)
                FROM sys.columns 
                WHERE object_id = OBJECT_ID(@TableName) 
                  AND name = @ColumnName";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@TableName", $"dbo.{tableName}");
            cmd.Parameters.AddWithValue("@ColumnName", columnName);

            var result = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(result) > 0;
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

        private async Task<bool> TryRecoverSingleEmailAsync(GraphServiceClient graphClient, EmailConfiguration config, AuditEmail auditEmail)
        {
            // Search for the email using InternetMessageId and other criteria
            // We can't use MessageId directly as it's mailbox-specific
            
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
                // Build filter criteria
                var filterParts = new List<string>();
                
                // Use InternetMessageId if available (most reliable identifier)
                if (!string.IsNullOrEmpty(auditEmail.InternetMessageId))
                {
                    // Escape single quotes in InternetMessageId
                    var escapedMessageId = auditEmail.InternetMessageId.Replace("'", "''");
                    filterParts.Add($"internetMessageId eq '{escapedMessageId}'");
                }
                else
                {
                    // Fallback: use FromEmail and ReceivedDateTime window if InternetMessageId is missing
                    if (!string.IsNullOrEmpty(auditEmail.FromEmail))
                    {
                        var escapedFrom = auditEmail.FromEmail.Replace("'", "''");
                        filterParts.Add($"from/emailAddress/address eq '{escapedFrom}'");
                    }
                    
                    // Search within ±5 minutes of the recorded time
                    if (auditEmail.ReceivedDateTimeUtc != DateTime.MinValue)
                    {
                        var startTime = auditEmail.ReceivedDateTimeUtc.AddMinutes(-5).ToString("yyyy-MM-ddTHH:mm:ssZ");
                        var endTime = auditEmail.ReceivedDateTimeUtc.AddMinutes(5).ToString("yyyy-MM-ddTHH:mm:ssZ");
                        filterParts.Add($"receivedDateTime ge {startTime}");
                        filterParts.Add($"receivedDateTime le {endTime}");
                    }
                }
                
                if (filterParts.Count == 0)
                {
                    _logger.LogDebug("Insufficient data to search for email - need either InternetMessageId or FromEmail+ReceivedDateTime");
                    return false;
                }

                var filter = string.Join(" and ", filterParts);
                
                _logger.LogInformation("    Searching with filter: {Filter}", filter);

                var messages = await graphClient.Users[config.MailboxUserPrincipalName]
                    .Messages
                    .GetAsync(requestConfiguration =>
                    {
                        requestConfiguration.QueryParameters.Filter = filter;
                        requestConfiguration.QueryParameters.Select = selectFields;
                        requestConfiguration.QueryParameters.Top = 10; // Get up to 10 matches
                    });

                if (messages?.Value == null || !messages.Value.Any())
                {
                    _logger.LogDebug("    Email not found with this filter");
                    return false;
                }

                _logger.LogInformation("    Found {Count} potential match(es)", messages.Value.Count);

                // If multiple results, try to find best match
                Message bestMatch = messages.Value.First();
                
                if (messages.Value.Count > 1 && !string.IsNullOrEmpty(auditEmail.Subject))
                {
                    // Prefer exact subject match
                    var exactMatch = messages.Value.FirstOrDefault(m => 
                        string.Equals(m.Subject, auditEmail.Subject, StringComparison.OrdinalIgnoreCase));
                    
                    if (exactMatch != null)
                    {
                        bestMatch = exactMatch;
                    }
                }

                _logger.LogInformation("    Selected email: Subject=\"{Subject}\", InternetMessageId={InternetMessageId}", 
                    bestMatch.Subject,
                    bestMatch.InternetMessageId ?? "(null)");

                // Insert into EmailDump
                await InsertEmailIntoDumpAsync(bestMatch, config.Id);

                // Download and save attachments if any
                if (bestMatch.HasAttachments == true)
                {
                    await DownloadAttachmentsAsync(graphClient, config.MailboxUserPrincipalName, bestMatch);
                }

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Error searching for email in mailbox {Mailbox}", config.MailboxUserPrincipalName);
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
