using System.Collections.Concurrent;
using Microsoft.Data.SqlClient;

namespace EmailManagementAPI.Services
{
    public class EmailPollingBackgroundService : BackgroundService
    {
        private readonly ILogger<EmailPollingBackgroundService> _logger;
        private readonly IConfiguration _configuration;
        private readonly IServiceProvider _serviceProvider;
        private Timer? _timer;
        private int _pollingIntervalSeconds = 300; // Default 5 minutes
        private bool _isEnabled = false;
        private DateTime? _lastRunTime;
        private string _lastRunStatus = "Not started";
        private readonly string _logFilePath;
        private bool _isRunning = false;  // Prevent concurrent runs
        private readonly object _runLock = new object();  // Lock for thread safety

        // Static instance for accessing from controller
        private static EmailPollingBackgroundService? _instance;
        public static EmailPollingBackgroundService? Instance => _instance;

        public EmailPollingBackgroundService(
            ILogger<EmailPollingBackgroundService> logger,
            IConfiguration configuration,
            IServiceProvider serviceProvider)
        {
            _logger = logger;
            _configuration = configuration;
            _serviceProvider = serviceProvider;
            _instance = this;
            
            // Load initial settings
            _pollingIntervalSeconds = configuration.GetValue<int>("EmailPolling:IntervalSeconds", 300);
            _isEnabled = configuration.GetValue<bool>("EmailPolling:Enabled", false);
            
            // Set up log file path
            var logFolder = configuration.GetValue<string>("Logging:FileLogPath") ?? "Logs";
            if (!Directory.Exists(logFolder))
            {
                Directory.CreateDirectory(logFolder);
            }
            _logFilePath = Path.Combine(logFolder, $"EmailPolling_{DateTime.Now:yyyyMMdd}.log");
        }

        // Helper method to get IST time
        private DateTime GetIstTime()
        {
            return DateTime.UtcNow.AddHours(5).AddMinutes(30);
        }

        // Log to file
        private void LogToFile(string message)
        {
            try
            {
                var logFolder = Path.GetDirectoryName(_logFilePath);
                if (!Directory.Exists(logFolder))
                {
                    Directory.CreateDirectory(logFolder!);
                }
                
                // Update log file path for current date
                var currentLogFile = Path.Combine(logFolder!, $"EmailPolling_{GetIstTime():yyyyMMdd}.log");
                var logLine = $"[{GetIstTime():yyyy-MM-dd HH:mm:ss}] {message}";
                File.AppendAllText(currentLogFile, logLine + Environment.NewLine);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to write to log file");
            }
        }

        public bool IsEnabled => _isEnabled;
        public int PollingIntervalSeconds => _pollingIntervalSeconds;
        public DateTime? LastRunTime => _lastRunTime;
        public string LastRunStatus => _lastRunStatus;

        public void SetEnabled(bool enabled)
        {
            _isEnabled = enabled;
            if (enabled)
            {
                StartTimer();
                _logger.LogInformation("Email polling enabled");
            }
            else
            {
                StopTimer();
                _logger.LogInformation("Email polling disabled");
            }
        }

        public void SetInterval(int seconds)
        {
            if (seconds < 60) seconds = 60; // Minimum 1 minute
            if (seconds > 3600) seconds = 3600; // Maximum 1 hour
            
            _pollingIntervalSeconds = seconds;
            if (_isEnabled)
            {
                // Restart timer with new interval
                StartTimer();
            }
            _logger.LogInformation("Email polling interval set to {Seconds} seconds", seconds);
        }

        public async Task TriggerManualPoll()
        {
            _logger.LogInformation("Manual email poll triggered");
            await DoPollingWork();
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Email Polling Background Service starting");

            // Wait a bit before first execution
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);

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

                using var connection = new SqlConnection(connectionString);
                await connection.OpenAsync();

                // Check if Metadata table exists and has scheduler settings
                var checkCmd = new SqlCommand(@"
                    SELECT Value FROM Metadata WHERE [Key] = 'scheduler_enabled'
                    UNION ALL
                    SELECT Value FROM Metadata WHERE [Key] = 'scheduler_interval'
                ", connection);

                using var reader = await checkCmd.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    if (bool.TryParse(reader.GetString(0), out var enabled))
                    {
                        _isEnabled = enabled;
                    }
                }
                if (await reader.ReadAsync())
                {
                    if (int.TryParse(reader.GetString(0), out var interval))
                    {
                        _pollingIntervalSeconds = interval;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not load scheduler settings from database, using defaults");
            }
        }

        public async Task SaveSettingsToDatabase()
        {
            try
            {
                var connectionString = _configuration.GetConnectionString("DefaultConnection");
                if (string.IsNullOrEmpty(connectionString)) return;

                using var connection = new SqlConnection(connectionString);
                await connection.OpenAsync();

                // Upsert scheduler_enabled
                var cmd1 = new SqlCommand(@"
                    IF EXISTS (SELECT 1 FROM Metadata WHERE [Key] = 'scheduler_enabled')
                        UPDATE Metadata SET Value = @Value WHERE [Key] = 'scheduler_enabled'
                    ELSE
                        INSERT INTO Metadata ([Key], Value) VALUES ('scheduler_enabled', @Value)
                ", connection);
                cmd1.Parameters.AddWithValue("@Value", _isEnabled.ToString());
                await cmd1.ExecuteNonQueryAsync();

                // Upsert scheduler_interval
                var cmd2 = new SqlCommand(@"
                    IF EXISTS (SELECT 1 FROM Metadata WHERE [Key] = 'scheduler_interval')
                        UPDATE Metadata SET Value = @Value WHERE [Key] = 'scheduler_interval'
                    ELSE
                        INSERT INTO Metadata ([Key], Value) VALUES ('scheduler_interval', @Value)
                ", connection);
                cmd2.Parameters.AddWithValue("@Value", _pollingIntervalSeconds.ToString());
                await cmd2.ExecuteNonQueryAsync();

                _logger.LogInformation("Scheduler settings saved to database");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving scheduler settings to database");
            }
        }

        private void StartTimer()
        {
            _timer?.Dispose();
            _timer = new Timer(
                async _ => await DoPollingWork(),
                null,
                TimeSpan.FromSeconds(5), // Start shortly after enabling
                TimeSpan.FromSeconds(_pollingIntervalSeconds)
            );
        }

        private void StopTimer()
        {
            _timer?.Change(Timeout.Infinite, 0);
        }

        private async Task DoPollingWork()
        {
            if (!_isEnabled)
            {
                return;
            }

            // Prevent concurrent runs - if already running, skip this cycle
            lock (_runLock)
            {
                if (_isRunning)
                {
                    _logger.LogWarning("Email polling already in progress, skipping this cycle");
                    LogToFile("SKIPPED: Previous polling cycle still running");
                    return;
                }
                _isRunning = true;
            }

            try
            {
                var startTime = GetIstTime();
                _logger.LogInformation("Email polling cycle started at {Time} IST", startTime);
                LogToFile($"========================================");
                LogToFile($"Email polling cycle started");
                _lastRunStatus = "Running...";

                var connectionString = _configuration.GetConnectionString("DefaultConnection");
                if (string.IsNullOrEmpty(connectionString))
                {
                    _lastRunStatus = "Error: Missing connection string";
                    _logger.LogError("Missing ConnectionStrings:DefaultConnection in configuration");
                    LogToFile("FATAL ERROR: Missing ConnectionStrings:DefaultConnection in configuration");
                    return;
                }

                // Get active email configurations - SEQUENTIAL, one at a time
                List<EmailConfigData> emailConfigs;
                try
                {
                    emailConfigs = await GetActiveEmailConfigurations(connectionString);
                    _logger.LogInformation("Found {Count} active email configurations", emailConfigs.Count);
                    LogToFile($"Found {emailConfigs.Count} active email configurations");
                }
                catch (Exception ex)
                {
                    _lastRunStatus = $"Error: Cannot connect to database - {ex.Message}";
                    _logger.LogError(ex, "Cannot connect to database to get email configurations");
                    LogToFile($"FATAL ERROR: Cannot connect to database - {ex.Message}");
                    return;
                }

                if (emailConfigs.Count == 0)
                {
                    _lastRunStatus = "No active email configurations found";
                    LogToFile("No active email configurations found");
                    return;
                }

                int successCount = 0;
                int errorCount = 0;
                int totalEmailsProcessed = 0;

                // Process each mailbox SEQUENTIALLY - one at a time, no parallelism
                foreach (var config in emailConfigs)
                {
                    LogToFile($"----------------------------------------");
                    LogToFile($"Processing mailbox: {config.MailboxUserPrincipalName}");
                    
                    try
                    {
                        var emailsProcessed = await ProcessEmailConfiguration(config, connectionString);
                        totalEmailsProcessed += emailsProcessed;
                        successCount++;
                        LogToFile($"Mailbox completed successfully: {emailsProcessed} new emails stored");
                    }
                    catch (Exception ex)
                    {
                        errorCount++;
                        _logger.LogError(ex, "Error processing email configuration {EmailId}", config.EmailId);
                        LogToFile($"MAILBOX ERROR: {ex.Message}");
                        // Continue to next mailbox - don't stop the whole process
                    }
                }

                var endTime = GetIstTime();
                _lastRunTime = endTime;
                
                if (errorCount > 0)
                {
                    _lastRunStatus = $"Completed with errors: {successCount} succeeded, {errorCount} failed, {totalEmailsProcessed} emails";
                }
                else
                {
                    _lastRunStatus = $"Completed: {successCount} succeeded, {totalEmailsProcessed} emails processed";
                }
                
                _logger.LogInformation("Email polling cycle completed at {Time} IST", endTime);
                LogToFile($"----------------------------------------");
                LogToFile($"Email polling cycle completed: {successCount} configs succeeded, {errorCount} failed, {totalEmailsProcessed} total emails processed");
                LogToFile($"========================================");
            }
            catch (Exception ex)
            {
                _lastRunStatus = $"Fatal Error: {ex.Message}";
                _logger.LogError(ex, "Fatal error in email polling service");
                LogToFile($"FATAL ERROR in email polling service: {ex.Message}");
                LogToFile($"Stack trace: {ex.StackTrace}");
            }
            finally
            {
                // Always release the lock
                lock (_runLock)
                {
                    _isRunning = false;
                }
            }
        }

        private async Task<List<EmailConfigData>> GetActiveEmailConfigurations(string connectionString)
        {
            var configs = new List<EmailConfigData>();

            using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();

            var cmd = new SqlCommand(@"
                SELECT Id, EmailId, TenantId, ClientId, ClientSecret, MailboxUserPrincipalName
                FROM EmailConfiguration
                WHERE IsActive = 1
            ", connection);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                configs.Add(new EmailConfigData
                {
                    Id = reader.GetInt32(0),
                    EmailId = reader.IsDBNull(1) ? null : reader.GetString(1),
                    TenantId = reader.GetString(2),
                    ClientId = reader.GetString(3),
                    ClientSecret = reader.GetString(4),
                    MailboxUserPrincipalName = reader.GetString(5)
                });
            }

            return configs;
        }

        private async Task<int> ProcessEmailConfiguration(EmailConfigData config, string connectionString)
        {
            _logger.LogInformation("Processing emails for {Mailbox}", config.MailboxUserPrincipalName);

            var pollingStartTime = GetIstTime();
            
            // Get last run time for this config (filter start time) - this is stored in UTC
            DateTime lastRunUtc;
            try
            {
                lastRunUtc = await GetLastRunTime(connectionString, config.Id);
            }
            catch (Exception ex)
            {
                LogToFile($"  ERROR: Cannot get last run time from database - {ex.Message}");
                throw;  // Re-throw to mark this mailbox as failed
            }
            
            var nowUtc = DateTime.UtcNow;

            // Initialize counters for polling log
            int totalEmailsFetched = 0;
            int emailsInsertedInDump = 0;
            int interactionsCreated = 0;
            string status = "Completed";
            string? errorMessage = null;

            // Log the filter times correctly
            // lastRunUtc is in UTC, convert to IST for display
            var lastRunIst = lastRunUtc.AddHours(5).AddMinutes(30);
            var nowIst = nowUtc.AddHours(5).AddMinutes(30);
            LogToFile($"  Filter: FROM {lastRunUtc:yyyy-MM-dd HH:mm:ss} UTC ({lastRunIst:yyyy-MM-dd HH:mm:ss} IST)");
            LogToFile($"  Filter: TO   {nowUtc:yyyy-MM-dd HH:mm:ss} UTC ({nowIst:yyyy-MM-dd HH:mm:ss} IST)");

            try
            {
                // Step 1: Fetch emails from Graph API
                // Returns null if token fails, empty list if no emails
                LogToFile($"  Step 1: Fetching emails from Graph API...");
                var emails = await FetchEmailsFromGraph(config, lastRunUtc, nowUtc);
                
                // If emails is null, the API call failed (token error, network error, etc.)
                if (emails == null)
                {
                    status = "Error";
                    errorMessage = "Failed to fetch emails from Graph API (token or network error)";
                    LogToFile($"  FAILED: API call failed, NOT updating metadata");
                    LogToFile($"  ** Metadata NOT updated - will retry same time range next cycle **");
                    return 0;
                }
                
                totalEmailsFetched = emails.Count;
                LogToFile($"  Step 1 completed: {totalEmailsFetched} emails fetched from inbox");

                // Step 2: Store each email SEQUENTIALLY (one at a time)
                if (totalEmailsFetched > 0)
                {
                    LogToFile($"  Step 2: Storing {totalEmailsFetched} emails sequentially...");
                    int emailIndex = 0;
                    foreach (var email in emails)
                    {
                        emailIndex++;
                        try
                        {
                            var result = await StoreEmailWithTracking(connectionString, email, config.Id, config);
                            if (result.EmailStored) 
                            {
                                emailsInsertedInDump++;
                                LogToFile($"    [{emailIndex}/{totalEmailsFetched}] Stored: {email.Subject?.Substring(0, Math.Min(50, email.Subject?.Length ?? 0))}...");
                            }
                            if (result.InteractionCreated) interactionsCreated++;
                        }
                        catch (Exception ex)
                        {
                            LogToFile($"    [{emailIndex}/{totalEmailsFetched}] FAILED to store: {email.Subject} - {ex.Message}");
                            // Continue with next email - don't stop the whole process
                        }
                    }
                    LogToFile($"  Step 2 completed: {emailsInsertedInDump} emails stored, {interactionsCreated} tickets created");
                }
                else
                {
                    LogToFile($"  Step 2 skipped: No new emails to store");
                }

                // Step 3: Update metadata ONLY if we successfully completed Steps 1 and 2
                LogToFile($"  Step 3: Updating metadata...");
                await UpdateLastRunTime(connectionString, config.Id, nowUtc);
                LogToFile($"  Step 3 completed: last_run_config_{config.Id} = {nowUtc:yyyy-MM-ddTHH:mm:ssZ}");
            }
            catch (Exception ex)
            {
                status = "Error";
                errorMessage = ex.Message;
                LogToFile($"  ERROR: {ex.Message}, NOT updating metadata");
                throw;
            }
            finally
            {
                // Always log polling metrics to database
                var pollingEndTime = GetIstTime();
                await LogPollingMetrics(connectionString, config.Id, pollingStartTime, pollingEndTime, 
                    lastRunUtc, nowUtc, totalEmailsFetched, emailsInsertedInDump, interactionsCreated, 
                    status, errorMessage);
            }

            _logger.LogInformation("Processed {Count} emails ({Stored} stored, {Interactions} interactions) for {Mailbox}", 
                totalEmailsFetched, emailsInsertedInDump, interactionsCreated, config.MailboxUserPrincipalName);
            return emailsInsertedInDump;
        }

        private async Task LogPollingMetrics(string connectionString, int emailConfigId, 
            DateTime startTime, DateTime endTime, DateTime filterStart, DateTime filterEnd,
            int totalFetched, int inserted, int interactions, string status, string? errorMessage)
        {
            try
            {
                using var connection = new SqlConnection(connectionString);
                await connection.OpenAsync();

                var cmd = new SqlCommand(@"
                    INSERT INTO PollingLogs (
                        EmailConfigId, StartTime, EndTime, FilterStartTime, FilterEndTime,
                        TotalEmailsFetched, EmailsInsertedInDump, InteractionsCreated,
                        Status, ErrorMessage, CreatedAt
                    ) VALUES (
                        @EmailConfigId, @StartTime, @EndTime, @FilterStartTime, @FilterEndTime,
                        @TotalEmailsFetched, @EmailsInsertedInDump, @InteractionsCreated,
                        @Status, @ErrorMessage, @CreatedAt
                    )
                ", connection);

                cmd.Parameters.AddWithValue("@EmailConfigId", emailConfigId);
                cmd.Parameters.AddWithValue("@StartTime", startTime);
                cmd.Parameters.AddWithValue("@EndTime", endTime);
                cmd.Parameters.AddWithValue("@FilterStartTime", filterStart);
                cmd.Parameters.AddWithValue("@FilterEndTime", filterEnd);
                cmd.Parameters.AddWithValue("@TotalEmailsFetched", totalFetched);
                cmd.Parameters.AddWithValue("@EmailsInsertedInDump", inserted);
                cmd.Parameters.AddWithValue("@InteractionsCreated", interactions);
                cmd.Parameters.AddWithValue("@Status", status);
                cmd.Parameters.AddWithValue("@ErrorMessage", (object?)errorMessage ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@CreatedAt", GetIstTime());

                await cmd.ExecuteNonQueryAsync();
                _logger.LogDebug("Logged polling metrics for config {ConfigId}", emailConfigId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to log polling metrics for config {ConfigId}", emailConfigId);
            }
        }

        private class StoreEmailResult
        {
            public bool EmailStored { get; set; }
            public bool InteractionCreated { get; set; }
            public bool EmailBypassed { get; set; }  // Delivery failure or auto-response
        }

        private async Task<StoreEmailResult> StoreEmailWithTracking(string connectionString, EmailData email, int configId, EmailConfigData config)
        {
            var result = new StoreEmailResult();
            
            // Skip if no MessageId
            if (string.IsNullOrEmpty(email.MessageId))
            {
                _logger.LogWarning("Email has no MessageId, skipping");
                return result;
            }

            // Skip delivery failures and auto-responses
            if (IsDeliveryFailureOrAutoResponse(email))
            {
                _logger.LogInformation("Bypassing delivery failure/auto-response: {Subject}", email.Subject);
                LogToFile($"    BYPASSED: {email.Subject} (delivery failure/auto-response)");
                result.EmailBypassed = true;
                return result;
            }

            // Retry logic for transient SQL Server failures
            int maxRetries = 3;
            int retryDelayMs = 2000;
            
            for (int attempt = 1; attempt <= maxRetries; attempt++)
            {
                try
                {
                    // Use connection string with increased timeout
                    var connBuilder = new SqlConnectionStringBuilder(connectionString)
                    {
                        ConnectTimeout = 60, // 60 second connection timeout
                        CommandTimeout = 30  // 30 second command timeout
                    };
                    
                    using var connection = new SqlConnection(connBuilder.ConnectionString);
                    await connection.OpenAsync();

                    // Use IST time for storage
                    var istTime = GetIstTime();
                    var emailId = Guid.NewGuid().ToString();

                    // Use INSERT with WHERE NOT EXISTS to prevent race conditions
                    var cmd = new SqlCommand(@"
                        IF NOT EXISTS (SELECT 1 FROM EmailDump WHERE MessageId = @MessageId)
                        BEGIN
                            INSERT INTO EmailDump (
                                Id, MessageId, InternetMessageId, FromEmailId, ToEmailId, Subject, 
                                BodyPlainText, BodyHtml, IsActive, Direction, CreatedAt, CreatedBy,
                                SentDateTimeUtc, ReceivedDateTimeUtc
                            ) VALUES (
                                @Id, @MessageId, @InternetMessageId, @FromEmailId, @ToEmailId, @Subject,
                                @BodyPlainText, @BodyHtml, 1, 'Incoming', @CreatedAt, 'Scheduler',
                                @SentDateTimeUtc, @ReceivedDateTimeUtc
                            )
                            SELECT 1
                        END
                        ELSE
                            SELECT 0
                    ", connection);
                    cmd.CommandTimeout = 30;

                    cmd.Parameters.AddWithValue("@Id", emailId);
                    cmd.Parameters.AddWithValue("@MessageId", email.MessageId ?? "");
                    cmd.Parameters.AddWithValue("@InternetMessageId", email.InternetMessageId ?? "");
                    cmd.Parameters.AddWithValue("@FromEmailId", email.FromEmail ?? "");
                    cmd.Parameters.AddWithValue("@ToEmailId", email.ToEmails ?? "");
                    cmd.Parameters.AddWithValue("@Subject", email.Subject ?? "");
                    cmd.Parameters.AddWithValue("@BodyPlainText", email.BodyPreview ?? "");
                    cmd.Parameters.AddWithValue("@BodyHtml", email.BodyContent ?? "");
                    cmd.Parameters.AddWithValue("@CreatedAt", istTime);
                    cmd.Parameters.AddWithValue("@SentDateTimeUtc", (object?)email.SentDateTime ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@ReceivedDateTimeUtc", (object?)email.ReceivedDateTime ?? DBNull.Value);

                    var inserted = (int)(await cmd.ExecuteScalarAsync() ?? 0);
                    
                    if (inserted == 0)
                    {
                        _logger.LogDebug("Email already exists, skipping: {Subject}", email.Subject);
                        return result;
                    }
                    
                    result.EmailStored = true;
                    _logger.LogInformation("Stored email: {Subject}", email.Subject);
                    LogToFile($"    Stored email: {email.Subject} from {email.FromEmail}");

                    // Store attachments if any
                    if (email.HasAttachments && !string.IsNullOrEmpty(email.MessageId))
                    {
                        await StoreAttachments(connectionString, email.MessageId, emailId, config);
                    }

                    // NOTE: Interaction creation is DISABLED here
                    // Interactions should be created via SQL Job (sp_CreateInteractionsFromEmails)
                    // This prevents race conditions and duplicate interactions
                    // result.InteractionCreated = false; // Not creating interactions here anymore
                    
                    return result;
                }
                catch (SqlException ex) when (IsTransientError(ex) && attempt < maxRetries)
                {
                    _logger.LogWarning("Transient SQL error on attempt {Attempt}/{Max}, retrying in {Delay}ms: {Message}", 
                        attempt, maxRetries, retryDelayMs, ex.Message);
                    LogToFile($"    Retry {attempt}/{maxRetries} for {email.Subject}: {ex.Message}");
                    await Task.Delay(retryDelayMs * attempt); // Exponential backoff
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error storing email: {Subject}", email.Subject);
                    LogToFile($"    ERROR storing email: {email.Subject} - {ex.Message}");
                    return result;
                }
            }
            
            return result;
        }
        
        private bool IsTransientError(SqlException ex)
        {
            // List of transient SQL Server error numbers
            int[] transientErrors = { 
                -2,     // Timeout
                53,     // Network path not found
                121,    // Semaphore timeout
                233,    // Connection initialization error
                258,    // Wait timeout
                10053,  // Connection forcibly closed
                10054,  // Connection reset by peer
                10060,  // Connection timed out
                40197,  // Service error
                40501,  // Service busy
                40613   // Database unavailable
            };
            return transientErrors.Contains(ex.Number) || 
                   ex.Message.Contains("timeout", StringComparison.OrdinalIgnoreCase) ||
                   ex.Message.Contains("connection", StringComparison.OrdinalIgnoreCase);
        }
        
        private async Task<bool> CreateInteractionFromEmailWithRetry(string connectionString, string emailDumpId, EmailData email, int configId)
        {
            int maxRetries = 3;
            int retryDelayMs = 1000;
            
            for (int attempt = 1; attempt <= maxRetries; attempt++)
            {
                try
                {
                    var connBuilder = new SqlConnectionStringBuilder(connectionString)
                    {
                        ConnectTimeout = 60,
                        CommandTimeout = 30
                    };
                    
                    using var connection = new SqlConnection(connBuilder.ConnectionString);
                    await connection.OpenAsync();
                    
                    // Use IST time
                    var istTime = GetIstTime();
                    
                    // Generate ticket ID in format: TKT-YYYYMMDD-XXXXX
                    var datePart = istTime.ToString("yyyyMMdd");
                    var randomPart = new Random().Next(10000, 99999);
                    var ticketId = $"TKT-{datePart}-{randomPart}";

                    // Extract name from email address
                    var name = ExtractNameFromEmail(email.FromEmail ?? "");
                    var interactionId = Guid.NewGuid().ToString();

                    var cmd = new SqlCommand(@"
                        INSERT INTO Interactions (
                            Id, TicketId, Name, EmailId, Status, Subject, 
                            AssignedToUserId, CreatedAt, CreatedBy, EmailConfigId
                        ) VALUES (
                            @Id, @TicketId, @Name, @EmailId, 'Open', @Subject,
                            NULL, @CreatedAt, 'Scheduler', @EmailConfigId
                        )
                    ", connection);
                    cmd.CommandTimeout = 30;

                    cmd.Parameters.AddWithValue("@Id", interactionId);
                    cmd.Parameters.AddWithValue("@TicketId", ticketId);
                    cmd.Parameters.AddWithValue("@Name", name);
                    cmd.Parameters.AddWithValue("@EmailId", email.FromEmail ?? "");
                    cmd.Parameters.AddWithValue("@Subject", email.Subject ?? "");
                    cmd.Parameters.AddWithValue("@CreatedAt", istTime);
                    cmd.Parameters.AddWithValue("@EmailConfigId", configId);

                    await cmd.ExecuteNonQueryAsync();

                    // Update EmailDump with InteractionId
                    var updateCmd = new SqlCommand(@"
                        UPDATE EmailDump SET InteractionId = @InteractionId WHERE Id = @EmailDumpId
                    ", connection);
                    updateCmd.CommandTimeout = 30;
                    updateCmd.Parameters.AddWithValue("@InteractionId", interactionId);
                    updateCmd.Parameters.AddWithValue("@EmailDumpId", emailDumpId);
                    await updateCmd.ExecuteNonQueryAsync();

                    _logger.LogInformation("Created interaction {TicketId} for email from {FromEmail}", ticketId, email.FromEmail);
                    return true;
                }
                catch (SqlException ex) when (IsTransientError(ex) && attempt < maxRetries)
                {
                    _logger.LogWarning("Transient SQL error creating interaction, attempt {Attempt}/{Max}: {Message}", 
                        attempt, maxRetries, ex.Message);
                    await Task.Delay(retryDelayMs * attempt);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Error creating interaction for email");
                    return false;
                }
            }
            
            return false;
        }

        // Removed - replaced by CreateInteractionFromEmailWithRetry

        private async Task<DateTime> GetLastRunTime(string connectionString, int configId)
        {
            // ALWAYS filter from today's midnight IST - this ensures no emails are missed
            // Duplicates are handled by InternetMessageId check
            var istNow = GetIstTime();
            var todayMidnightIst = istNow.Date; // Midnight IST today
            var todayMidnightUtc = todayMidnightIst.AddHours(-5).AddMinutes(-30); // Convert IST to UTC
            
            // Log the previous checkpoint for debugging (but don't use it for filtering)
            try
            {
                using var connection = new SqlConnection(connectionString);
                await connection.OpenAsync();

                var cmd = new SqlCommand(@"
                    SELECT Value FROM Metadata WHERE [Key] = @Key
                ", connection);
                cmd.Parameters.AddWithValue("@Key", $"last_run_config_{configId}");

                var result = await cmd.ExecuteScalarAsync();
                if (result != null)
                {
                    _logger.LogDebug("Previous checkpoint for config {ConfigId}: {Checkpoint}", configId, result);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not read previous checkpoint for config {ConfigId}", configId);
            }

            // Always return today's midnight IST (converted to UTC)
            return DateTime.SpecifyKind(todayMidnightUtc, DateTimeKind.Utc);
        }

        private async Task UpdateLastRunTime(string connectionString, int configId, DateTime runTime)
        {
            try
            {
                using var connection = new SqlConnection(connectionString);
                await connection.OpenAsync();

                var cmd = new SqlCommand(@"
                    IF EXISTS (SELECT 1 FROM Metadata WHERE [Key] = @Key)
                        UPDATE Metadata SET Value = @Value WHERE [Key] = @Key
                    ELSE
                        INSERT INTO Metadata ([Key], Value) VALUES (@Key, @Value)
                ", connection);
                cmd.Parameters.AddWithValue("@Key", $"last_run_config_{configId}");
                cmd.Parameters.AddWithValue("@Value", runTime.ToString("o"));
                await cmd.ExecuteNonQueryAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Could not update last run time for config {ConfigId}", configId);
            }
        }

        private async Task<List<EmailData>?> FetchEmailsFromGraph(EmailConfigData config, DateTime fromUtc, DateTime toUtc)
        {
            var emails = new List<EmailData>();

            try
            {
                // Create Graph client
                using var httpClient = new HttpClient();
                
                // Get access token
                _logger.LogInformation("Getting Graph API token for {Mailbox}...", config.MailboxUserPrincipalName);
                LogToFile($"  Getting Graph API token for {config.MailboxUserPrincipalName}...");
                
                var tokenResponse = await GetGraphToken(config);
                if (string.IsNullOrEmpty(tokenResponse))
                {
                    _logger.LogError("Failed to get Graph API token for {Mailbox}", config.MailboxUserPrincipalName);
                    LogToFile($"  ERROR: Failed to get Graph API token for {config.MailboxUserPrincipalName}");
                    return null;  // Return null to indicate error - metadata should NOT be updated
                }
                
                _logger.LogInformation("Successfully obtained Graph API token for {Mailbox}", config.MailboxUserPrincipalName);
                LogToFile($"  Successfully obtained Graph API token");

                httpClient.DefaultRequestHeaders.Authorization = 
                    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", tokenResponse);

                // Format date for Graph API filter (in UTC ISO 8601)
                // Use filter in Graph API directly for better performance
                var filterDate = fromUtc.ToString("yyyy-MM-ddTHH:mm:ssZ");
                
                // Fetch messages from inbox using Graph API date filter
                // Added conversationId for email threading support
                var url = $"https://graph.microsoft.com/v1.0/users/{config.MailboxUserPrincipalName}/mailFolders/inbox/messages" +
                          $"?$select=id,internetMessageId,conversationId,subject,body,bodyPreview,sentDateTime,receivedDateTime,from,toRecipients,ccRecipients,hasAttachments" +
                          $"&$filter=receivedDateTime ge {filterDate}" +
                          $"&$orderby=receivedDateTime desc" +
                          $"&$top=100";  // 100 per page

                string? nextLink = url;
                int pageCount = 0;
                int maxPages = 50;  // Safety limit: 50 pages x 100 = 5000 emails max
                int totalMessagesInPages = 0;

                _logger.LogInformation("Fetching emails from inbox for {Mailbox} since {FromDate} (filter: {Filter})", 
                    config.MailboxUserPrincipalName, fromUtc, filterDate);
                LogToFile($"  Fetching emails since {fromUtc:yyyy-MM-dd HH:mm:ss} UTC (filter: {filterDate})");

                while (!string.IsNullOrEmpty(nextLink) && pageCount < maxPages)
                {
                    pageCount++;
                    _logger.LogDebug("Fetching page {PageNum} for {Mailbox}", pageCount, config.MailboxUserPrincipalName);
                    LogToFile($"  Fetching page {pageCount}...");
                    
                    var response = await httpClient.GetAsync(nextLink);
                    if (!response.IsSuccessStatusCode)
                    {
                        var error = await response.Content.ReadAsStringAsync();
                        _logger.LogError("Graph API error: {StatusCode} - {Error}", response.StatusCode, error);
                        LogToFile($"  ERROR: Graph API returned {response.StatusCode} - {error}");
                        break;
                    }

                    var json = await response.Content.ReadAsStringAsync();
                    var doc = System.Text.Json.JsonDocument.Parse(json);
                    var root = doc.RootElement;

                    int messagesInPage = 0;

                    if (root.TryGetProperty("value", out var messagesArray))
                    {
                        foreach (var msg in messagesArray.EnumerateArray())
                        {
                            messagesInPage++;
                            totalMessagesInPages++;
                            
                            var email = ParseEmailFromJson(msg);
                            if (email != null)
                            {
                                emails.Add(email);
                                // Log first few emails for debugging
                                if (emails.Count <= 5)
                                {
                                    _logger.LogDebug("Found email: {Subject} received at {ReceivedAt}", 
                                        email.Subject, email.ReceivedDateTime);
                                }
                            }
                        }
                    }

                    LogToFile($"    Page {pageCount}: {messagesInPage} messages found");

                    // Get next page link
                    nextLink = root.TryGetProperty("@odata.nextLink", out var nextLinkElement) 
                        ? nextLinkElement.GetString() 
                        : null;
                    
                    // If no messages in this page, stop
                    if (messagesInPage == 0)
                    {
                        break;
                    }
                }
                
                _logger.LogInformation("Fetched {Count} emails from {PageCount} pages (total in pages: {TotalInPages}) for {Mailbox}", 
                    emails.Count, pageCount, totalMessagesInPages, config.MailboxUserPrincipalName);
                LogToFile($"  Result: {emails.Count} emails fetched from {pageCount} pages");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching emails from Graph API for {Mailbox}", config.MailboxUserPrincipalName);
                LogToFile($"  ERROR fetching emails: {ex.Message}");
                return null;  // Return null to indicate error - metadata should NOT be updated
            }

            return emails;
        }

        private async Task<string?> GetGraphToken(EmailConfigData config)
        {
            try
            {
                using var httpClient = new HttpClient();
                var content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["client_id"] = config.ClientId,
                    ["client_secret"] = config.ClientSecret,
                    ["scope"] = "https://graph.microsoft.com/.default",
                    ["grant_type"] = "client_credentials"
                });

                _logger.LogDebug("Requesting token from Azure AD for tenant {TenantId}", config.TenantId);
                
                var response = await httpClient.PostAsync(
                    $"https://login.microsoftonline.com/{config.TenantId}/oauth2/v2.0/token",
                    content);

                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    _logger.LogError("Failed to get token from Azure AD: {StatusCode} - {Error}", 
                        response.StatusCode, errorContent);
                    LogToFile($"  ERROR getting token: {response.StatusCode} - {errorContent}");
                    return null;
                }

                var json = await response.Content.ReadAsStringAsync();
                var doc = System.Text.Json.JsonDocument.Parse(json);
                return doc.RootElement.GetProperty("access_token").GetString();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting Graph token for {TenantId}", config.TenantId);
                return null;
            }
        }

        private EmailData? ParseEmailFromJson(System.Text.Json.JsonElement msg)
        {
            try
            {
                var email = new EmailData
                {
                    MessageId = msg.TryGetProperty("id", out var id) ? id.GetString() : null,
                    InternetMessageId = msg.TryGetProperty("internetMessageId", out var inetId) ? inetId.GetString() : null,
                    ConversationId = msg.TryGetProperty("conversationId", out var convId) ? convId.GetString() : null,  // Added for threading
                    Subject = msg.TryGetProperty("subject", out var subject) ? subject.GetString() : null,
                    BodyPreview = msg.TryGetProperty("bodyPreview", out var preview) ? preview.GetString() : null,
                    HasAttachments = msg.TryGetProperty("hasAttachments", out var hasAtt) && hasAtt.GetBoolean()
                };

                // Parse body
                if (msg.TryGetProperty("body", out var body))
                {
                    email.BodyContent = body.TryGetProperty("content", out var content) ? content.GetString() : null;
                }

                // Parse dates
                if (msg.TryGetProperty("receivedDateTime", out var received) && 
                    DateTime.TryParse(received.GetString(), out var receivedDt))
                {
                    email.ReceivedDateTime = receivedDt.ToUniversalTime();
                }

                if (msg.TryGetProperty("sentDateTime", out var sent) && 
                    DateTime.TryParse(sent.GetString(), out var sentDt))
                {
                    email.SentDateTime = sentDt.ToUniversalTime();
                }

                // Parse from address
                if (msg.TryGetProperty("from", out var from) && 
                    from.TryGetProperty("emailAddress", out var fromEmail))
                {
                    email.FromEmail = fromEmail.TryGetProperty("address", out var addr) ? addr.GetString() : null;
                    email.FromName = fromEmail.TryGetProperty("name", out var name) ? name.GetString() : null;
                }

                // Parse to recipients
                if (msg.TryGetProperty("toRecipients", out var toRecipients))
                {
                    var toEmails = new List<string>();
                    foreach (var recipient in toRecipients.EnumerateArray())
                    {
                        if (recipient.TryGetProperty("emailAddress", out var emailAddr) &&
                            emailAddr.TryGetProperty("address", out var address))
                        {
                            var emailStr = address.GetString();
                            if (!string.IsNullOrEmpty(emailStr))
                            {
                                toEmails.Add(emailStr);
                            }
                        }
                    }
                    email.ToEmails = string.Join(";", toEmails);
                }

                return email;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error parsing email from JSON");
                return null;
            }
        }

        /// <summary>
        /// Checks if the email is a delivery failure notification or auto-response
        /// These should be bypassed and not stored in EmailDump
        /// </summary>
        private bool IsDeliveryFailureOrAutoResponse(EmailData email)
        {
            if (email == null) return false;

            var subject = email.Subject?.ToLowerInvariant() ?? "";
            var fromEmail = email.FromEmail?.ToLowerInvariant() ?? "";
            var fromName = email.FromName?.ToLowerInvariant() ?? "";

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
                "do not reply to this email"
            };

            // Check subject for delivery failure patterns
            foreach (var pattern in deliveryFailurePatterns)
            {
                if (subject.Contains(pattern))
                {
                    _logger.LogDebug("Detected delivery failure by subject: {Subject}", email.Subject);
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

            // NOTE: Removed standalone subject check for auto-responses
            // Only bypass if email is from noreply address AND subject contains auto-response patterns

            // Check from address for no-reply patterns ONLY if subject also suggests auto-response
            // Don't bypass legitimate business emails just because they come from noreply addresses
            if (fromEmail.Contains("noreply") || fromEmail.Contains("no-reply") || 
                fromEmail.Contains("donotreply") || fromEmail.Contains("do-not-reply"))
            {
                // Only bypass if subject also indicates auto-response
                foreach (var pattern in autoResponsePatterns)
                {
                    if (subject.Contains(pattern))
                    {
                        LogToFile($"INFO: Bypassing no-reply auto-response: From={fromEmail}, Subject={email.Subject}, Pattern={pattern}");
                        return true;
                    }
                }
                // Log when we DON'T bypass a no-reply email (legitimate business email)
                LogToFile($"INFO: Allowing business email from no-reply address: From={fromEmail}, Subject={email.Subject}");
            }

            return false;
        }

        private string ExtractNameFromEmail(string email)
        {
            if (string.IsNullOrEmpty(email)) return "Unknown";

            var atIndex = email.IndexOf('@');
            if (atIndex > 0)
            {
                var localPart = email.Substring(0, atIndex);
                if (localPart.Length > 0)
                {
                    return char.ToUpper(localPart[0]) + (localPart.Length > 1 ? localPart.Substring(1) : "");
                }
            }

            return email;
        }

        private async Task StoreAttachments(string connectionString, string graphMessageId, string emailDumpId, EmailConfigData config)
        {
            try
            {
                // Get attachment storage path from config
                var attachmentPath = _configuration.GetValue<string>("AttachmentStorage:Path") 
                    ?? Path.Combine(Directory.GetCurrentDirectory(), "Attachments");
                
                // Ensure directory exists
                if (!Directory.Exists(attachmentPath))
                {
                    Directory.CreateDirectory(attachmentPath);
                }

                // Get token
                var token = await GetGraphToken(config);
                if (string.IsNullOrEmpty(token)) return;

                using var httpClient = new HttpClient();
                httpClient.DefaultRequestHeaders.Authorization = 
                    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

                // Fetch attachments list
                var url = $"https://graph.microsoft.com/v1.0/users/{config.MailboxUserPrincipalName}/messages/{graphMessageId}/attachments";
                var response = await httpClient.GetAsync(url);
                
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Failed to fetch attachments for message {MessageId}", graphMessageId);
                    return;
                }

                var json = await response.Content.ReadAsStringAsync();
                var doc = System.Text.Json.JsonDocument.Parse(json);

                if (!doc.RootElement.TryGetProperty("value", out var attachmentsArray))
                {
                    return;
                }

                using var connection = new SqlConnection(connectionString);
                await connection.OpenAsync();

                foreach (var att in attachmentsArray.EnumerateArray())
                {
                    try
                    {
                        var attachmentId = att.TryGetProperty("id", out var id) ? id.GetString() : Guid.NewGuid().ToString();
                        var name = att.TryGetProperty("name", out var n) ? n.GetString() : "unknown";
                        var contentType = att.TryGetProperty("contentType", out var ct) ? ct.GetString() : "application/octet-stream";
                        var size = att.TryGetProperty("size", out var s) ? s.GetInt32() : 0;

                        // Check if it's a file attachment with content
                        if (att.TryGetProperty("contentBytes", out var contentBytes))
                        {
                            var fileContent = Convert.FromBase64String(contentBytes.GetString() ?? "");
                            
                            // Create unique filename
                            var safeFileName = Path.GetFileNameWithoutExtension(name ?? "file");
                            var extension = Path.GetExtension(name ?? ".bin");
                            var uniqueFileName = $"{emailDumpId}_{safeFileName}_{Guid.NewGuid():N}{extension}";
                            var filePath = Path.Combine(attachmentPath, uniqueFileName);

                            // Save file
                            await File.WriteAllBytesAsync(filePath, fileContent);

                            // Insert into Attachments table (matches Database.cs schema)
                            var cmd = new SqlCommand(@"
                                INSERT INTO Attachments (
                                    Id, EmailDumpId, FileName, FilePath, FileSize, ContentType, 
                                    CreatedAt, CreatedBy
                                ) VALUES (
                                    @Id, @EmailDumpId, @FileName, @FilePath, @FileSize, @ContentType,
                                    @CreatedAt, 'Scheduler'
                                )
                            ", connection);

                            cmd.Parameters.AddWithValue("@Id", Guid.NewGuid().ToString());
                            cmd.Parameters.AddWithValue("@EmailDumpId", emailDumpId);
                            cmd.Parameters.AddWithValue("@FileName", name ?? "unknown");
                            cmd.Parameters.AddWithValue("@FilePath", filePath);
                            cmd.Parameters.AddWithValue("@ContentType", contentType ?? "application/octet-stream");
                            cmd.Parameters.AddWithValue("@FileSize", size);
                            cmd.Parameters.AddWithValue("@CreatedAt", DateTime.UtcNow);

                            await cmd.ExecuteNonQueryAsync();
                            _logger.LogInformation("Stored attachment: {FileName}", name);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Error storing attachment");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error fetching attachments for email {EmailDumpId}", emailDumpId);
            }
        }

        public override async Task StopAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Email Polling Background Service is stopping");
            StopTimer();
            _timer?.Dispose();
            await base.StopAsync(stoppingToken);
        }

        // Helper classes
        private class EmailConfigData
        {
            public int Id { get; set; }
            public string? EmailId { get; set; }
            public string TenantId { get; set; } = "";
            public string ClientId { get; set; } = "";
            public string ClientSecret { get; set; } = "";
            public string MailboxUserPrincipalName { get; set; } = "";
        }

        private class EmailData
        {
            public string? MessageId { get; set; }
            public string? InternetMessageId { get; set; }
            public string? ConversationId { get; set; }  // Added for email threading
            public string? Subject { get; set; }
            public string? BodyPreview { get; set; }
            public string? BodyContent { get; set; }
            public string? FromEmail { get; set; }
            public string? FromName { get; set; }
            public string? ToEmails { get; set; }
            public DateTime? SentDateTime { get; set; }
            public DateTime? ReceivedDateTime { get; set; }
            public bool HasAttachments { get; set; }
        }
    }
}
