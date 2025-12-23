using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Graph;
using Microsoft.Graph.Models;
using HtmlAgilityPack;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using MailGraphSqlite.Models;

public class GraphHelper
{
    private readonly GraphServiceClient _graph;
    private readonly Database _db;
    private readonly AppSettings _settings;
    private readonly ILogger<GraphHelper> _logger;
    private const int MaxRetries = 5;

    public GraphHelper(GraphServiceClient graph, Database db, AppSettings settings, ILogger<GraphHelper> logger)
    {
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    // Create GraphServiceClient using an HttpClient with an auth handler that injects the Bearer token.
    public static GraphServiceClient CreateGraphClient(GraphAuthProvider authProvider)
    {
        if (authProvider == null) throw new ArgumentNullException(nameof(authProvider));

        var authHandler = new AuthHttpHandler(authProvider);
        var httpClient = new HttpClient(authHandler)
        {
            BaseAddress = new Uri("https://graph.microsoft.com/v1.0")
        };

        return new GraphServiceClient(httpClient);
    }

    public async Task FetchAndStoreEmailsAsync()
    {
        await FetchAndStoreEmailsAsync(0); // Default config ID = 0 for backward compatibility
    }

    public async Task FetchAndStoreEmailsAsync(int configId)
    {
        // Use config-specific key for metadata tracking
        var metadataKey = configId > 0 ? $"last_run_config_{configId}" : "last_run_utc";
        
        // Get last run time from database checkpoint
        var lastRunStr = _db.GetMetadata(metadataKey);
        DateTime filterFromUtc;
        
        if (!string.IsNullOrEmpty(lastRunStr))
        {
            // Use checkpoint from database
            if (DateTime.TryParse(lastRunStr, null, System.Globalization.DateTimeStyles.RoundtripKind, out var parsedCheckpoint))
            {
                filterFromUtc = DateTime.SpecifyKind(parsedCheckpoint.ToUniversalTime(), DateTimeKind.Utc);
                _logger.LogInformation("Using checkpoint from database: {Checkpoint}", lastRunStr);
            }
            else
            {
                // Fallback to today midnight IST if parsing fails
                var istNow = ConvertToIST(DateTime.UtcNow);
                var todayMidnightIst = istNow.Date;
                var todayMidnightUtc = todayMidnightIst.AddHours(-5).AddMinutes(-30);
                filterFromUtc = DateTime.SpecifyKind(todayMidnightUtc, DateTimeKind.Utc);
                _logger.LogWarning("Failed to parse checkpoint '{Checkpoint}', using today midnight IST", lastRunStr);
            }
        }
        else
        {
            // No checkpoint found - use today's midnight IST as default
            var istNow = ConvertToIST(DateTime.UtcNow);
            var todayMidnightIst = istNow.Date;
            var todayMidnightUtc = todayMidnightIst.AddHours(-5).AddMinutes(-30);
            filterFromUtc = DateTime.SpecifyKind(todayMidnightUtc, DateTimeKind.Utc);
            _logger.LogInformation("No checkpoint found, using today midnight IST as starting point");
        }

        var nowUtc = DateTime.UtcNow;
        
        _logger.LogInformation("Querying INBOX messages for {Mailbox} from {From} UTC to {To} UTC", 
            _settings.MailboxUserPrincipalName, filterFromUtc.ToString("yyyy-MM-ddTHH:mm:ssZ"), nowUtc.ToString("yyyy-MM-ddTHH:mm:ssZ"));

        var selectFields = new[]
        {
            "id",
            "internetMessageId",
            "conversationId",  // Added for email threading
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
            // IMPORTANT: Query INBOX folder only, not all messages
            // Filter from today's midnight IST (converted to UTC) - duplicates handled by MessageId check in DB
            // Graph API requires format: yyyy-MM-ddTHH:mm:ssZ
            var filterValue = $"receivedDateTime ge {filterFromUtc.ToString("yyyy-MM-ddTHH:mm:ssZ")}";
            _logger.LogInformation("Graph API filter: {Filter}", filterValue);
            
            var page = await _graph.Users[_settings.MailboxUserPrincipalName]
                .MailFolders["inbox"]
                .Messages
                .GetAsync(config =>
            {
                config.QueryParameters.Filter = filterValue;
                config.QueryParameters.Select = selectFields;
                config.QueryParameters.Top = _settings.PageSize;
                config.QueryParameters.Orderby = new[] { "receivedDateTime asc" };
            });

            int totalFetched = 0;
            int totalInserted = 0;
            int totalSkippedDuplicate = 0;
            
            // Loop through pages: use OdataNextLink (page.OdataNextLink) and create a new MessagesRequestBuilder with that URL
            while (page != null && page.Value != null)
            {
                _logger.LogInformation("Processing page with {Count} messages", page.Value.Count);
                totalFetched += page.Value.Count;
                
                foreach (var msg in page.Value.OfType<Message>())
                {
                    if (msg.ReceivedDateTime == null)
                    {
                        _logger.LogWarning("Skipping message with null ReceivedDateTime, id={Id}", msg?.Id);
                        await _db.InsertEmailAuditAsync(msg, configId, "Error", null, "Null ReceivedDateTime");
                        continue;
                    }

                    // Check if this is a delivery failure or auto-response - bypass these
                    if (IsDeliveryFailureOrAutoResponse(msg))
                    {
                        var bypassReason = GetBypassReason(msg);
                        _logger.LogInformation("Bypassing delivery failure: {Subject} - Reason: {Reason}", msg.Subject, bypassReason);
                        await _db.InsertEmailAuditAsync(msg, configId, "DeliveryFailure", bypassReason, null);
                        totalSkippedDuplicate++; // Count as skipped
                        continue;
                    }

                    // NO LOCAL DATE FILTER - Let all emails from midnight today through
                    // Duplicates are handled by InternetMessageId check in the database

                    try
                    {
                        // Check for duplicate using InternetMessageId BEFORE creating the EmailDump record
                        if (!string.IsNullOrEmpty(msg.InternetMessageId))
                        {
                            if (_db.EmailExistsByInternetMessageId(msg.InternetMessageId))
                            {
                                _logger.LogDebug("Skipping duplicate email: {Subject}", msg.Subject);
                                await _db.InsertEmailAuditAsync(msg, configId, "Duplicate", null, null);
                                totalSkippedDuplicate++;
                                continue; // Skip everything including attachments for duplicates
                            }
                        }
                        
                        string rawJson = SerializeMessage(msg);
                        var conversationId = msg.ConversationId ?? "";

                        var emailDump = new EmailDump
                        {
                            Id = Guid.NewGuid().ToString(),
                            MessageId = msg.Id ?? "",
                            InternetMessageId = msg.InternetMessageId ?? "",
                            ConversationId = conversationId,
                            FromEmailId = ExtractEmailAddress(RecipientToString(msg.From)),
                            ToEmailId = ExtractEmailAddresses(RecipientsToString(msg.ToRecipients)),
                            CcEmailId = ExtractEmailAddresses(RecipientsToString(msg.CcRecipients)),
                            BccEmailId = ExtractEmailAddresses(RecipientsToString(msg.BccRecipients)),
                            Subject = msg.Subject ?? "",
                            BodyPlainText = ExtractPlainText(msg.Body?.Content ?? ""),
                            BodyHtml = msg.Body?.Content ?? "",
                            IsActive = true,
                            Direction = "Incoming",
                            CreatedAt = ConvertToIST(DateTime.UtcNow),
                            CreatedBy = "API",
                            SentDateTimeUtc = msg.SentDateTime?.UtcDateTime,
                            ReceivedDateTimeUtc = msg.ReceivedDateTime?.UtcDateTime,
                            RawJson = rawJson,
                            EmailConfigId = configId > 0 ? configId : null // Set EmailConfigId from the config that fetched this email
                        };

                        // Insert the email into database first
                        bool wasInserted = _db.InsertEmailDump(emailDump);
                        
                        // If email was not inserted (duplicate by MessageId), skip all further processing
                        if (!wasInserted)
                        {
                            _logger.LogDebug("Skipping duplicate email (by MessageId): {Subject}", emailDump.Subject);
                            await _db.InsertEmailAuditAsync(msg, configId, "Duplicate", null, null);
                            totalSkippedDuplicate++;
                            continue; // Skip interaction creation and attachments
                        }
                        
                        // Email was successfully inserted - audit it
                        await _db.InsertEmailAuditAsync(msg, configId, "Inserted", null, null);
                        
                        totalInserted++;
                        _logger.LogInformation("Saved message: {Subject} received at {ReceivedDate}", 
                            emailDump.Subject.Length > 50 ? emailDump.Subject.Substring(0, 50) + "..." : emailDump.Subject, 
                            emailDump.ReceivedDateTimeUtc);

                        // NOTE: Interaction creation is handled by InteractionCreationService
                        // This prevents race conditions when both services run in parallel
                        // The InteractionCreationService will pick up emails without interactions
                        // and create them with proper threading based on ConversationId

                        // ONLY download attachments AFTER email is successfully inserted
                        // This prevents FK constraint violation when EmailDumpId doesn't exist
                        if (msg.HasAttachments == true)
                        {
                            try
                            {
                                await DownloadAndSaveAttachments(msg.Id, emailDump.Id);
                            }
                            catch (Exception attachEx)
                            {
                                // Log attachment error but don't fail the entire email processing
                                _logger.LogWarning(attachEx, "Failed to download attachments for email {EmailDumpId}, continuing...", emailDump.Id);
                            }
                        }
                    }
                    catch (Exception exMsg)
                    {
                        // Check if it's a duplicate key error
                        if (exMsg.Message.Contains("duplicate") || exMsg.Message.Contains("UNIQUE"))
                        {
                            _logger.LogDebug("Duplicate email skipped: {Subject}", msg.Subject);
                            await _db.InsertEmailAuditAsync(msg, configId, "Duplicate", null, exMsg.Message);
                            totalSkippedDuplicate++;
                        }
                        else
                        {
                            _logger.LogError(exMsg, "Failed saving message id {MessageId}", msg?.Id);
                            await _db.InsertEmailAuditAsync(msg, configId, "Error", null, exMsg.Message);
                        }
                        // continue processing others
                    }
                }

                // If there is a next link, prepare the next request using the SDK's MessagesRequestBuilder with the nextLink and the same RequestAdapter
                if (string.IsNullOrEmpty(page.OdataNextLink))
                {
                    break;
                }

                // Create a new request builder for the nextLink and fetch the next page
                var nextBuilder = new Microsoft.Graph.Users.Item.MailFolders.Item.Messages.MessagesRequestBuilder(page.OdataNextLink, _graph.RequestAdapter);
                page = await nextBuilder.GetAsync();
            }

            // Log summary
            _logger.LogInformation("Email fetch complete: {Fetched} fetched, {Inserted} inserted, {Skipped} duplicates skipped", 
                totalFetched, totalInserted, totalSkippedDuplicate);
            
            // All good - update checkpoint to nowUtc using config-specific key
            _db.SetMetadata(metadataKey, nowUtc.ToString("o"));
            _logger.LogInformation("Checkpoint updated: {Key} = {Now}", metadataKey, nowUtc.ToString("o"));
        }
        catch (ServiceException sEx)
        {
            _logger.LogError(sEx, "Graph API error");
            throw;
        }
    }

    private static string RecipientsToString(IEnumerable<Recipient>? recipients)
    {
        if (recipients == null) return "";
        return string.Join(";", recipients.Select(r => RecipientToString(r)));
    }

    private static string RecipientToString(Recipient? recipient)
    {
        if (recipient == null) return "";
        return $"{recipient.EmailAddress?.Name ?? ""} <{recipient.EmailAddress?.Address ?? ""}>";
    }

    private static string ExtractPlainText(string html)
    {
        if (string.IsNullOrEmpty(html)) return "";

        try
        {
            var doc = new HtmlDocument();
            doc.LoadHtml(html);
            var text = doc.DocumentNode.InnerText;
            var normalized = System.Text.RegularExpressions.Regex.Replace(text, @"\s{2,}", " ").Trim();
            return normalized;
        }
        catch
        {
            var noTags = System.Text.RegularExpressions.Regex.Replace(html, "<.*?>", string.Empty);
            return noTags;
        }
    }

    private string SerializeMessage(Message msg)
    {
        try
        {
            var options = new JsonSerializerOptions
            {
                WriteIndented = false,
                DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
            };
            return JsonSerializer.Serialize(msg, options);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to serialize message {Id} to JSON; storing minimal metadata", msg?.Id);
            return $"{{\"id\":\"{msg?.Id}\",\"subject\":\"{msg?.Subject?.Replace("\"", "\\\"")}\"}}";
        }
    }

    private async Task DownloadAndSaveAttachments(string? messageId, string emailDumpId)
    {
        if (string.IsNullOrEmpty(messageId)) return;

        try
        {
            var attachments = await _graph.Users[_settings.MailboxUserPrincipalName]
                .Messages[messageId]
                .Attachments
                .GetAsync();

            if (attachments?.Value == null) return;

            // Ensure attachment storage directory exists
            var attachmentBasePath = _settings.AttachmentStoragePath ?? "Attachments";
            var emailAttachmentPath = Path.Combine(attachmentBasePath, emailDumpId);
            Directory.CreateDirectory(emailAttachmentPath);

            foreach (var attachment in attachments.Value)
            {
                if (attachment is FileAttachment fileAttachment)
                {
                    await SaveFileAttachment(fileAttachment, emailDumpId, emailAttachmentPath);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error downloading attachments for message {MessageId}", messageId);
        }
    }

    private async Task SaveFileAttachment(FileAttachment fileAttachment, string emailDumpId, string storagePath)
    {
        try
        {
            var fileName = fileAttachment.Name ?? "unknown_attachment";
            var filePath = Path.Combine(storagePath, fileName);

            // Save file content
            if (fileAttachment.ContentBytes != null)
            {
                await File.WriteAllBytesAsync(filePath, fileAttachment.ContentBytes);

                // Save attachment metadata to database
                var attachmentRecord = new MailGraphSqlite.Models.Attachment
                {
                    Id = Guid.NewGuid().ToString(),
                    EmailDumpId = emailDumpId,
                    FileName = fileName,
                    FilePath = filePath,
                    FileSize = fileAttachment.Size ?? 0,
                    ContentType = fileAttachment.ContentType ?? "application/octet-stream",
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = "API"
                };

                _db.InsertAttachment(attachmentRecord);
                _logger.LogInformation("Saved attachment {FileName} for email {EmailDumpId}", fileName, emailDumpId);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving attachment {FileName}", fileAttachment.Name);
        }
    }

    private string ExtractEmailAddress(string recipientString)
    {
        if (string.IsNullOrEmpty(recipientString)) return "";
        
        // Extract email from "Name <email@example.com>" format
        var match = System.Text.RegularExpressions.Regex.Match(recipientString, @"<([^>]+)>");
        if (match.Success)
        {
            return match.Groups[1].Value.Trim();
        }
        
        // If no angle brackets, assume the whole string is the email
        return recipientString.Trim();
    }

    private string ExtractEmailAddresses(string recipientsString)
    {
        if (string.IsNullOrEmpty(recipientsString)) return "";
        
        // Split by semicolon and extract each email address
        var recipients = recipientsString.Split(';', StringSplitOptions.RemoveEmptyEntries);
        var emails = new List<string>();
        
        foreach (var recipient in recipients)
        {
            var email = ExtractEmailAddress(recipient);
            if (!string.IsNullOrEmpty(email))
            {
                emails.Add(email);
            }
        }
        
        return string.Join(";", emails);
    }

    /// <summary>
    /// Checks if the message is a delivery failure notification
    /// Only delivery failures are bypassed. All other emails (including those from noreply addresses) are processed.
    /// </summary>
    private bool IsDeliveryFailureOrAutoResponse(Message msg)
    {
        if (msg == null) return false;

        var subject = msg.Subject?.ToLowerInvariant() ?? "";
        var fromEmail = msg.From?.EmailAddress?.Address?.ToLowerInvariant() ?? "";
        var fromName = msg.From?.EmailAddress?.Name?.ToLowerInvariant() ?? "";

        // Check for common delivery failure patterns
        var deliveryFailurePatterns = new[]
        {
            "delivery status notification",
            "undeliverable",
            "undelivered mail",
            "mail delivery failed",
            "delivery failure",
            "delivery has failed",
            "message not delivered",
            "failed delivery",
            "returned mail",
            "mail system error",
            "postmaster",
            "mailer-daemon",
            "mail delivery subsystem"
        };

        // Check subject for delivery failure patterns
        foreach (var pattern in deliveryFailurePatterns)
        {
            if (subject.Contains(pattern))
            {
                _logger.LogDebug("Detected delivery failure by subject: {Subject}", msg.Subject);
                return true;
            }
        }

        // Check from address for delivery failure patterns
        foreach (var pattern in deliveryFailurePatterns)
        {
            if (fromEmail.Contains(pattern) || fromName.Contains(pattern))
            {
                _logger.LogDebug("Detected delivery failure by sender: {From}", fromEmail);
                return true;
            }
        }

        // NOTE: Removed auto-response filtering for noreply emails entirely
        // Business emails from noreply addresses (like "Lead Captured from Video Call" from donotreply@techmahindra.com)
        // should ALWAYS be processed. Only delivery failures are bypassed.
        
        return false;
    }

    private string GetBypassReason(Message msg)
    {
        if (msg == null) return "Unknown";

        var subject = msg.Subject?.ToLowerInvariant() ?? "";
        var fromEmail = msg.From?.EmailAddress?.Address?.ToLowerInvariant() ?? "";
        var fromName = msg.From?.EmailAddress?.Name?.ToLowerInvariant() ?? "";

        var deliveryFailurePatterns = new[]
        {
            "delivery status notification",
            "undeliverable",
            "undelivered mail",
            "mail delivery failed",
            "delivery failure",
            "delivery has failed",
            "message not delivered",
            "failed delivery",
            "returned mail",
            "mail system error",
            "postmaster",
            "mailer-daemon",
            "mail delivery subsystem"
        };

        // Check subject
        foreach (var pattern in deliveryFailurePatterns)
        {
            if (subject.Contains(pattern))
            {
                return $"Delivery failure pattern in subject: '{pattern}'";
            }
        }

        // Check from address
        foreach (var pattern in deliveryFailurePatterns)
        {
            if (fromEmail.Contains(pattern))
            {
                return $"Delivery failure pattern in from email: '{pattern}'";
            }
            if (fromName.Contains(pattern))
            {
                return $"Delivery failure pattern in from name: '{pattern}'";
            }
        }

        return "Delivery failure";
    }

    private DateTime ConvertToIST(DateTime utcDateTime)
    {
        try
        {
            // Try Windows timezone ID first
            var istTimeZone = TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");
            return TimeZoneInfo.ConvertTimeFromUtc(utcDateTime, istTimeZone);
        }
        catch (TimeZoneNotFoundException)
        {
            try
            {
                // Try IANA timezone ID for Linux/macOS
                var istTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
                return TimeZoneInfo.ConvertTimeFromUtc(utcDateTime, istTimeZone);
            }
            catch
            {
                // Fallback to manual offset (UTC+5:30)
                return utcDateTime.AddHours(5).AddMinutes(30);
            }
        }
    }

    private async Task<T> ExecuteWithRetryAsync<T>(Func<Task<T>> action)
    {
        int attempt = 0;
        while (true)
        {
            try
            {
                return await action().ConfigureAwait(false);
            }
            catch (ServiceException sEx) when (IsRetriable(sEx) && attempt < MaxRetries)
            {
                attempt++;
                var delaySeconds = GetRetryDelaySeconds(sEx, attempt);
                _logger.LogWarning("Transient Graph error (attempt {Attempt}). Waiting {Delay}s and retrying. Error: {Message}", attempt, delaySeconds, sEx.Message);
                await Task.Delay(TimeSpan.FromSeconds(delaySeconds)).ConfigureAwait(false);
            }
        }
    }

    // Robust retriable check that works across Graph SDK versions by using reflection to extract status code / headers
    private static bool IsRetriable(ServiceException ex)
    {
        try
        {
            var status = TryGetStatusCode(ex);
            if (status.HasValue)
            {
                var code = status.Value;
                if (code == 429 || code == 503 || code == 504) return true;
            }

            var headers = GetResponseHeaders(ex);
            if (headers != null)
            {
                if (headers.TryGetValue("Retry-After", out var retryVals) && retryVals.Any()) return true;
            }
        }
        catch
        {
            // if introspection fails, be conservative and return false
        }

        return false;
    }

    private static int GetRetryDelaySeconds(ServiceException ex, int attempt)
    {
        try
        {
            var headers = GetResponseHeaders(ex);
            if (headers != null && headers.TryGetValue("Retry-After", out var vals) && int.TryParse(vals.FirstOrDefault(), out var headerSeconds))
            {
                return headerSeconds;
            }
        }
        catch
        {
            // ignore and fallback
        }

        // Exponential backoff base
        return (int)Math.Pow(2, attempt) + 1;
    }

    // Try to obtain a numeric HTTP status code from ServiceException across SDK versions
    private static int? TryGetStatusCode(ServiceException ex)
    {
        if (ex == null) return null;
        var t = ex.GetType();

        // possible property names across SDK versions
        var candidates = new[] { "StatusCode", "RawStatusCode", "ResponseStatusCode", "HttpStatusCode" };

        foreach (var name in candidates)
        {
            var prop = t.GetProperty(name);
            if (prop == null) continue;
            var val = prop.GetValue(ex);
            if (val == null) continue;

            // common types: System.Net.HttpStatusCode or int
            if (val is HttpStatusCode sc) return (int)sc;
            if (val is int i) return i;
            if (val is long l) return (int)l;
        }

        return null;
    }

    // Try to extract response headers from ServiceException (may be IDictionary<string,IEnumerable<string>> or HttpResponseMessage in different SDKs)
    private static IDictionary<string, IEnumerable<string>>? GetResponseHeaders(ServiceException ex)
    {
        if (ex == null) return null;
        var t = ex.GetType();

        // Common property names
        var headerProps = new[] { "ResponseHeaders", "Response", "Headers" };

        foreach (var name in headerProps)
        {
            var prop = t.GetProperty(name);
            if (prop == null) continue;
            var val = prop.GetValue(ex);
            if (val == null) continue;

            // If the property is already IDictionary<string,IEnumerable<string>>
            if (val is IDictionary<string, IEnumerable<string>> dict) return dict;

            // If it's an HttpResponseMessage, extract headers
            if (val is HttpResponseMessage httpResp)
            {
                var dict2 = new Dictionary<string, IEnumerable<string>>(StringComparer.OrdinalIgnoreCase);
                foreach (var h in httpResp.Headers) dict2[h.Key] = h.Value;
                if (httpResp.Content != null)
                {
                    foreach (var h in httpResp.Content.Headers) dict2[h.Key] = h.Value;
                }
                return dict2;
            }

            // Some SDK versions expose Headers as IEnumerable<KeyValuePair<string,string[]>> or similar
            // Try to coerce enumerable of pairs
            if (val is IEnumerable<KeyValuePair<string, IEnumerable<string>>> kvEnum)
            {
                return kvEnum.ToDictionary(k => k.Key, k => k.Value, StringComparer.OrdinalIgnoreCase);
            }

            if (val is IEnumerable<KeyValuePair<string, string[]>> kvEnum2)
            {
                return kvEnum2.ToDictionary(k => k.Key, k => (IEnumerable<string>)k.Value, StringComparer.OrdinalIgnoreCase);
            }
        }

        return null;
    }

    // DelegatingHandler that injects the Bearer token into outgoing HttpRequestMessage
    private class AuthHttpHandler : DelegatingHandler
    {
        private readonly GraphAuthProvider _authProvider;

        public AuthHttpHandler(GraphAuthProvider authProvider, HttpMessageHandler? innerHandler = null)
            : base(innerHandler ?? new HttpClientHandler())
        {
            _authProvider = authProvider ?? throw new ArgumentNullException(nameof(authProvider));
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            // Acquire token via GraphAuthProvider helper
            var token = await _authProvider.GetAccessTokenAsync(cancellationToken).ConfigureAwait(false);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
    }
}