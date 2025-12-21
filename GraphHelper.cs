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
    private string? _currentLogFilePath;

    public GraphHelper(GraphServiceClient graph, Database db, AppSettings settings, ILogger<GraphHelper> logger)
    {
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    private void LogEmailToFile(string messageId, string internetMessageId, DateTime? receivedOn, string fromEmailId, string subject, string status)
    {
        if (!_settings.EnableEmailPollingLog)
            return;

        try
        {
            // Create log directory if it doesn't exist
            var logDirectory = _settings.EmailPollingLogPath ?? "logs/EmailPolling";
            Directory.CreateDirectory(logDirectory);

            // Create a new log file for each run (timestamp-based using UTC)
            if (string.IsNullOrEmpty(_currentLogFilePath))
            {
                var timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
                _currentLogFilePath = Path.Combine(logDirectory, $"EmailPolling_{timestamp}.txt");
                
                // Write header
                File.WriteAllText(_currentLogFilePath, 
                    "Email Polling Log - " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss") + " UTC" + Environment.NewLine +
                    "=================================================================================" + Environment.NewLine +
                    "MessageID\tInternetMessageID\tReceivedOn\tFromMailID\tSubject\tStatus" + Environment.NewLine);
            }

            // Escape tab characters in subject to preserve tab-delimited format
            var escapedSubject = subject?.Replace("\t", " ").Replace("\r", " ").Replace("\n", " ") ?? "";
            var escapedFromEmail = fromEmailId?.Replace("\t", " ") ?? "";
            
            // Append email log entry
            var logLine = $"{messageId}\t{internetMessageId}\t{receivedOn:yyyy-MM-dd HH:mm:ss}\t{escapedFromEmail}\t{escapedSubject}\t{status}";
            File.AppendAllText(_currentLogFilePath, logLine + Environment.NewLine);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to write email polling log");
        }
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
        
        // ALWAYS use today's midnight IST as the starting point for the filter
        // This ensures we never miss any emails - duplicates are handled by checking InternetMessageId + Timestamp combination
        var istNow = ConvertToIST(DateTime.UtcNow);
        var todayMidnightIst = istNow.Date; // Midnight IST today
        var todayMidnightUtc = todayMidnightIst.AddHours(-5).AddMinutes(-30); // Convert IST to UTC
        
        // Ensure it's treated as UTC and use correct format for Graph API
        var filterFromUtc = DateTime.SpecifyKind(todayMidnightUtc, DateTimeKind.Utc);
        
        // Get last run time for logging only, but ALWAYS filter from midnight
        var lastRunStr = _db.GetMetadata(metadataKey);
        
        _logger.LogInformation("Filter: FROM today midnight IST ({MidnightIST}) = {FilterFromUTC} UTC", 
            todayMidnightIst.ToString("yyyy-MM-dd HH:mm:ss"), filterFromUtc.ToString("yyyy-MM-ddTHH:mm:ssZ"));
        
        if (!string.IsNullOrEmpty(lastRunStr))
        {
            _logger.LogInformation("Previous checkpoint was: {LastRun}", lastRunStr);
        }
        else
        {
            _logger.LogInformation("No previous checkpoint found");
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
            // Filter from today's midnight IST (converted to UTC) - duplicates handled by InternetMessageId + Timestamp combination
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
                        continue;
                    }

                    // Check if this is a delivery failure or auto-response - bypass these
                    if (IsDeliveryFailureOrAutoResponse(msg))
                    {
                        _logger.LogInformation("Bypassing delivery failure/auto-response: {Subject}", msg.Subject);
                        totalSkippedDuplicate++; // Count as skipped
                        continue;
                    }

                    // NO LOCAL DATE FILTER - Let all emails from midnight today through
                    // Duplicates are handled by InternetMessageId check in the database

                    try
                    {
                        // CHECK FOR VIDEO CALL LEAD FIRST - Process and skip insertion
                        if (IsVideoCallLead(msg.Subject ?? ""))
                        {
                            try
                            {
                                _logger.LogInformation("Detected video call lead email: {Subject}", msg.Subject);
                                
                                var bodyContent = msg.Body?.Content ?? "";
                                var (mobileNo, customerName, emailId, product) = ExtractVideoLeadData(bodyContent);

                                if (string.IsNullOrEmpty(mobileNo) && string.IsNullOrEmpty(customerName) && string.IsNullOrEmpty(emailId) && string.IsNullOrEmpty(product))
                                {
                                    _logger.LogWarning("Could not extract data from video lead email, Subject: {Subject}", msg.Subject);
                                }
                                else
                                {
                                    // Push directly to stored procedure without inserting into EmailDump
                                    _db.PushVideoLead(mobileNo, customerName, emailId, product);
                                    
                                    _logger.LogInformation("Successfully processed video call lead without insertion: Mobile={Mobile}, Name={Name}, Email={Email}, Product={Product}", 
                                        mobileNo, customerName, emailId, product);
                                    
                                    // Log to file if enabled
                                    LogEmailToFile(
                                        msg.Id ?? "",
                                        msg.InternetMessageId ?? "",
                                        msg.ReceivedDateTime?.UtcDateTime,
                                        ExtractEmailAddress(RecipientToString(msg.From)),
                                        msg.Subject ?? "",
                                        "VideoLead-Processed");
                                }
                                
                                totalSkippedDuplicate++; // Count as processed/skipped
                                continue; // Skip email insertion completely
                            }
                            catch (Exception videoEx)
                            {
                                _logger.LogError(videoEx, "Failed to process video call lead, Subject: {Subject}", msg.Subject);
                                // Continue to normal processing if video lead processing fails
                            }
                        }
                        
                        // Extract email addresses first for duplicate detection
                        var fromEmail = ExtractEmailAddress(RecipientToString(msg.From));
                        var toEmail = ExtractEmailAddresses(RecipientsToString(msg.ToRecipients));
                        
                        // Enhanced duplicate detection: Check combination of InternetMessageId + FromEmailId + ToEmailId + Timestamp
                        // This ensures we don't skip emails with same ID but different recipients or timestamps
                        // (e.g., forwarded emails or emails sent to different recipients)
                        bool isDuplicate = _db.EmailExistsByInternetMessageIdAndTimestamp(
                            msg.Id ?? "", 
                            msg.InternetMessageId ?? "",
                            msg.SentDateTime?.UtcDateTime,
                            msg.ReceivedDateTime?.UtcDateTime,
                            fromEmail,
                            toEmail);
                        
                        if (isDuplicate)
                        {
                            _logger.LogDebug("Skipping duplicate email (by InternetMessageId + From + To + Timestamp): {Subject}", msg.Subject);
                            
                            // Log to file if enabled
                            LogEmailToFile(
                                msg.Id ?? "",
                                msg.InternetMessageId ?? "",
                                msg.ReceivedDateTime?.UtcDateTime,
                                fromEmail,
                                msg.Subject ?? "",
                                "Duplicate");
                            
                            totalSkippedDuplicate++;
                            continue; // Skip everything including attachments for duplicates
                        }
                        
                        string rawJson = SerializeMessage(msg);
                        var conversationId = msg.ConversationId ?? "";

                        var emailDump = new EmailDump
                        {
                            Id = Guid.NewGuid().ToString(),
                            MessageId = msg.Id ?? "",
                            InternetMessageId = msg.InternetMessageId ?? "",
                            ConversationId = conversationId,
                            FromEmailId = fromEmail,
                            ToEmailId = toEmail,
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
                            
                            // Log to file if enabled
                            LogEmailToFile(
                                emailDump.MessageId,
                                emailDump.InternetMessageId,
                                emailDump.ReceivedDateTimeUtc,
                                emailDump.FromEmailId,
                                emailDump.Subject,
                                "Duplicate");
                            
                            totalSkippedDuplicate++;
                            continue; // Skip interaction creation and attachments
                        }
                        
                        totalInserted++;
                        _logger.LogInformation("Saved message: {Subject} received at {ReceivedDate}", 
                            emailDump.Subject.Length > 50 ? emailDump.Subject.Substring(0, 50) + "..." : emailDump.Subject, 
                            emailDump.ReceivedDateTimeUtc);

                        // Log to file if enabled
                        LogEmailToFile(
                            emailDump.MessageId,
                            emailDump.InternetMessageId,
                            emailDump.ReceivedDateTimeUtc,
                            emailDump.FromEmailId,
                            emailDump.Subject,
                            "Inserted");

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
                            totalSkippedDuplicate++;
                        }
                        else
                        {
                            _logger.LogError(exMsg, "Failed saving message id {MessageId}", msg?.Id);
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
    /// Checks if the message is a delivery failure notification or auto-response
    /// These should be bypassed and not stored in EmailDump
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

        // Check for common auto-response patterns
        var autoResponsePatterns = new[]
        {
            "out of office",
            "out-of-office",
            "automatic reply",
            "auto reply",
            "auto-reply",
            "autoreply",
            "i am currently out",
            "i'm currently out",
            "away from the office",
            "on vacation",
            "on leave",
            "will respond when",
            "thank you for your email",
            "this is an automated response",
            "this is an auto-generated",
            "do not reply to this email",
            "noreply",
            "no-reply"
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

        // Check subject for auto-response patterns
        foreach (var pattern in autoResponsePatterns)
        {
            if (subject.Contains(pattern))
            {
                _logger.LogDebug("Detected auto-response by subject: {Subject}", msg.Subject);
                return true;
            }
        }

        // Check from address for no-reply patterns
        if (fromEmail.Contains("noreply") || fromEmail.Contains("no-reply") || 
            fromEmail.Contains("donotreply") || fromEmail.Contains("do-not-reply"))
        {
            _logger.LogDebug("Detected no-reply sender: {From}", fromEmail);
            return true;
        }

        return false;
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

    /// <summary>
    /// Check if the email subject indicates a video call lead
    /// </summary>
    private bool IsVideoCallLead(string subject)
    {
        return !string.IsNullOrEmpty(subject) && 
               subject.Trim().Equals("Lead Captured from Video Call", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Extract customer data from video call lead email body using HTML parsing
    /// Data format in HTML: "Field Name: Value$&amp;" separated by $&amp; delimiter
    /// Expected fields: Mobile Number, Product Name, Customer Name, Customer Email ID
    /// </summary>
    private (string mobileNo, string customerName, string emailId, string product) ExtractVideoLeadData(string bodyContent)
    {
        string mobileNo = "";
        string customerName = "";
        string emailId = "";
        string product = "";

        try
        {
            if (string.IsNullOrEmpty(bodyContent))
            {
                _logger.LogWarning("Video lead email has empty body");
                return (mobileNo, customerName, emailId, product);
            }

            // Parse HTML to get text content
            var doc = new HtmlDocument();
            doc.LoadHtml(bodyContent);
            string textContent = System.Net.WebUtility.HtmlDecode(doc.DocumentNode.InnerText);
            
            _logger.LogInformation("Extracting from text: {Text}", textContent.Substring(0, Math.Min(500, textContent.Length)));

            // The data format uses $& as delimiter (may appear as $&amp; in HTML)
            // Split by delimiter to get individual fields
            var delimiter = "$&";
            var fields = textContent.Split(new[] { delimiter }, StringSplitOptions.RemoveEmptyEntries);
            
            foreach (var field in fields)
            {
                var trimmedField = field.Trim();
                
                // Extract Mobile Number
                if (trimmedField.Contains("Mobile Number:", StringComparison.OrdinalIgnoreCase))
                {
                    var parts = trimmedField.Split(new[] { ':' }, 2);
                    if (parts.Length == 2)
                    {
                        mobileNo = parts[1].Trim();
                    }
                }
                // Extract Product Name
                else if (trimmedField.Contains("Product Name:", StringComparison.OrdinalIgnoreCase))
                {
                    var parts = trimmedField.Split(new[] { ':' }, 2);
                    if (parts.Length == 2)
                    {
                        product = parts[1].Trim();
                    }
                }
                // Extract Customer Name
                else if (trimmedField.Contains("Customer Name:", StringComparison.OrdinalIgnoreCase))
                {
                    var parts = trimmedField.Split(new[] { ':' }, 2);
                    if (parts.Length == 2)
                    {
                        customerName = parts[1].Trim();
                    }
                }
                // Extract Customer Email ID
                else if (trimmedField.Contains("Customer Email ID:", StringComparison.OrdinalIgnoreCase))
                {
                    var parts = trimmedField.Split(new[] { ':' }, 2);
                    if (parts.Length == 2)
                    {
                        emailId = parts[1].Trim();
                    }
                }
            }

            _logger.LogInformation("Extracted video lead data - Mobile: {Mobile}, Name: {Name}, Email: {Email}, Product: {Product}", 
                mobileNo, customerName, emailId, product);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error extracting video lead data from body");
        }

        return (mobileNo, customerName, emailId, product);
    }

    /// <summary>
    /// Process video call lead email - extract data and push to stored procedure
    /// </summary>
    private void ProcessVideoCallLead(EmailDump emailDump)
    {
        try
        {
            _logger.LogInformation("Processing video call lead email: {EmailId}", emailDump.Id);

            var (mobileNo, customerName, emailId, product) = ExtractVideoLeadData(emailDump.BodyHtml);

            if (string.IsNullOrEmpty(mobileNo) && string.IsNullOrEmpty(customerName) && string.IsNullOrEmpty(emailId) && string.IsNullOrEmpty(product))
            {
                _logger.LogWarning("Could not extract any data from video lead email {EmailId}", emailDump.Id);
                return;
            }

            // Push to stored procedure
            _db.PushVideoLead(mobileNo, customerName, emailId, product);

            _logger.LogInformation("Successfully processed video call lead: Mobile={Mobile}, Name={Name}, Email={Email}, Product={Product}", 
                mobileNo, customerName, emailId, product);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing video call lead email {EmailId}", emailDump.Id);
        }
    }

    /// <summary>
    /// One-time method to process all historical video call lead emails from December 1, 2025 onwards
    /// This should be called manually or triggered once to backfill historical data
    /// </summary>
    public void ProcessHistoricalVideoCallLeads()
    {
        try
        {
            _logger.LogInformation("Starting to process historical video call lead emails from Dec 1, 2025...");

            var startDate = new DateTime(2025, 12, 1, 0, 0, 0, DateTimeKind.Utc);
            
            var emailsToProcess = _db.GetHistoricalVideoCallLeads(startDate);

            _logger.LogInformation("Found {Count} historical video call lead emails to process", emailsToProcess.Count);

            int processedCount = 0;
            int errorCount = 0;

            foreach (var (id, subject, bodyHtml) in emailsToProcess)
            {
                try
                {
                    var emailDump = new EmailDump 
                    { 
                        Id = id, 
                        Subject = subject, 
                        BodyHtml = bodyHtml 
                    };
                    
                    ProcessVideoCallLead(emailDump);
                    processedCount++;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing historical video lead email {EmailId}", id);
                    errorCount++;
                }
            }

            _logger.LogInformation("Completed processing historical video call leads. Processed: {Processed}, Errors: {Errors}", 
                processedCount, errorCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in ProcessHistoricalVideoCallLeads");
            throw;
        }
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