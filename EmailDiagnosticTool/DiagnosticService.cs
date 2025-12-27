using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Graph;
using Microsoft.Graph.Models;
using Microsoft.Identity.Client;
using Microsoft.Data.SqlClient;
using Serilog;

namespace EmailDiagnosticTool
{
    public class DiagnosticService
    {
        private readonly IConfiguration _config;
        private readonly string _connectionString;

        public DiagnosticService(IConfiguration config)
        {
            _config = config;
            _connectionString = config.GetSection("ConnectionStrings")["DefaultConnection"] 
                ?? throw new Exception("Connection string not found");
        }

        public async Task RunAsync()
        {
            // Create EmailDumpNew table if it doesn't exist
            await CreateEmailDumpNewTableAsync();

            // Get all active email configurations
            var emailConfigs = await GetActiveEmailConfigurationsAsync();
            
            Log.Information($"Found {emailConfigs.Count} active email configuration(s)");

            // Calculate date range: Last 7 days
            var toDate = DateTime.UtcNow;
            var fromDate = toDate.AddDays(-7);
            
            Log.Information($"Fetching emails from {fromDate:yyyy-MM-dd HH:mm:ss} UTC to {toDate:yyyy-MM-dd HH:mm:ss} UTC");

            int totalEmailsFetched = 0;

            foreach (var emailConfig in emailConfigs)
            {
                Log.Information($"Processing EmailConfig ID: {emailConfig.Id} - {emailConfig.EmailId}");
                
                try
                {
                    var count = await FetchEmailsForConfigAsync(emailConfig, fromDate, toDate);
                    totalEmailsFetched += count;
                    Log.Information($"  Fetched {count} emails for {emailConfig.EmailId}");
                }
                catch (Exception ex)
                {
                    Log.Error(ex, $"  Error processing EmailConfig {emailConfig.Id}");
                }
            }

            Log.Information($"Total emails fetched: {totalEmailsFetched}");
            Log.Information("Compare results with: SELECT COUNT(*) FROM EmailDumpNew; vs SELECT COUNT(*) FROM EmailDump;");
        }

        private async Task CreateEmailDumpNewTableAsync()
        {
            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            var createTableSql = @"
                IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'EmailDumpNew')
                BEGIN
                    CREATE TABLE dbo.EmailDumpNew (
                        Id NVARCHAR(500) NOT NULL PRIMARY KEY,
                        MessageId NVARCHAR(500) NULL,
                        InternetMessageId NVARCHAR(500) NULL,
                        ConversationId NVARCHAR(500) NULL,
                        Subject NVARCHAR(MAX) NULL,
                        FromEmailId NVARCHAR(500) NULL,
                        FromName NVARCHAR(500) NULL,
                        ToEmailId NVARCHAR(MAX) NULL,
                        Body NVARCHAR(MAX) NULL,
                        ReceivedDateTimeUtc DATETIME NULL,
                        HasAttachments BIT NULL DEFAULT 0,
                        AttachmentsJson NVARCHAR(MAX) NULL,
                        InteractionId NVARCHAR(500) NULL,
                        IsPendingSend BIT NULL DEFAULT 0,
                        SentDateTimeUtc DATETIME NULL,
                        EmailConfigId INT NULL,
                        CreatedAt DATETIME NOT NULL DEFAULT (GETUTCDATE()),
                        FetchedByDiagnosticTool BIT NOT NULL DEFAULT 1
                    );
                    
                    CREATE INDEX IX_EmailDumpNew_ReceivedDateTime ON dbo.EmailDumpNew(ReceivedDateTimeUtc);
                    CREATE INDEX IX_EmailDumpNew_EmailConfigId ON dbo.EmailDumpNew(EmailConfigId);
                    CREATE INDEX IX_EmailDumpNew_InternetMessageId ON dbo.EmailDumpNew(InternetMessageId);
                    
                    PRINT 'EmailDumpNew table created successfully';
                END
                ELSE
                BEGIN
                    PRINT 'EmailDumpNew table already exists';
                END
            ";

            using var cmd = new SqlCommand(createTableSql, conn);
            await cmd.ExecuteNonQueryAsync();
            
            Log.Information("EmailDumpNew table ready");
        }

        private async Task<List<EmailConfig>> GetActiveEmailConfigurationsAsync()
        {
            var configs = new List<EmailConfig>();
            
            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            var sql = @"
                SELECT Id, EmailId, MailboxUserPrincipalName, TenantId, ClientId, ClientSecret
                FROM dbo.EmailConfiguration
                WHERE IsActive = 1
                ORDER BY Id
            ";

            using var cmd = new SqlCommand(sql, conn);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                configs.Add(new EmailConfig
                {
                    Id = reader.GetInt32(0),
                    EmailId = reader.GetString(1),
                    MailboxUserPrincipalName = reader.GetString(2),
                    TenantId = reader.GetString(3),
                    ClientId = reader.GetString(4),
                    ClientSecret = reader.GetString(5)
                });
            }

            return configs;
        }

        private async Task<int> FetchEmailsForConfigAsync(EmailConfig config, DateTime fromDate, DateTime toDate)
        {
            // Create Graph client
            var graphClient = CreateGraphClient(config);
            
            int count = 0;
            string? nextPageUrl = null;

            do
            {
                // Build filter for inbox messages
                var filterValue = $"receivedDateTime ge {fromDate:yyyy-MM-ddTHH:mm:ssZ}";
                
                var page = await graphClient.Users[config.MailboxUserPrincipalName]
                    .MailFolders["inbox"]
                    .Messages
                    .GetAsync(requestConfig =>
                    {
                        requestConfig.QueryParameters.Filter = filterValue;
                        requestConfig.QueryParameters.Top = 100;
                        requestConfig.QueryParameters.Orderby = new[] { "receivedDateTime asc" };
                        requestConfig.QueryParameters.Select = new[] { 
                            "id", "internetMessageId", "conversationId", "subject", 
                            "body", "receivedDateTime", "from", "toRecipients", "hasAttachments" 
                        };
                    });

                if (page?.Value != null && page.Value.Count > 0)
                {
                    foreach (var message in page.Value)
                    {
                        // Skip if received after toDate
                        if (message.ReceivedDateTime.HasValue && 
                            message.ReceivedDateTime.Value.UtcDateTime > toDate)
                        {
                            continue;
                        }

                        await InsertEmailToNewTableAsync(message, config.Id);
                        count++;

                        if (count % 50 == 0)
                        {
                            Log.Information($"    Processed {count} emails...");
                        }
                    }
                }

                nextPageUrl = page?.OdataNextLink;

            } while (nextPageUrl != null);

            return count;
        }

        private GraphServiceClient CreateGraphClient(EmailConfig config)
        {
            var clientApp = ConfidentialClientApplicationBuilder
                .Create(config.ClientId)
                .WithTenantId(config.TenantId)
                .WithClientSecret(config.ClientSecret)
                .Build();

            var authHandler = new AuthHandler(clientApp);
            var httpClient = new HttpClient(authHandler)
            {
                BaseAddress = new Uri("https://graph.microsoft.com/v1.0")
            };

            return new GraphServiceClient(httpClient);
        }

        private async Task InsertEmailToNewTableAsync(Message message, int emailConfigId)
        {
            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            var sql = @"
                INSERT INTO dbo.EmailDumpNew (
                    Id, MessageId, InternetMessageId, ConversationId, Subject,
                    FromEmailId, FromName, ToEmailId, Body, ReceivedDateTimeUtc,
                    HasAttachments, EmailConfigId, FetchedByDiagnosticTool
                )
                VALUES (
                    @Id, @MessageId, @InternetMessageId, @ConversationId, @Subject,
                    @FromEmailId, @FromName, @ToEmailId, @Body, @ReceivedDateTimeUtc,
                    @HasAttachments, @EmailConfigId, 1
                )
            ";

            using var cmd = new SqlCommand(sql, conn);
            
            cmd.Parameters.AddWithValue("@Id", message.Id ?? Guid.NewGuid().ToString());
            cmd.Parameters.AddWithValue("@MessageId", (object?)message.Id ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@InternetMessageId", (object?)message.InternetMessageId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@ConversationId", (object?)message.ConversationId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Subject", (object?)message.Subject ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@FromEmailId", (object?)message.From?.EmailAddress?.Address ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@FromName", (object?)message.From?.EmailAddress?.Name ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@ToEmailId", 
                message.ToRecipients != null && message.ToRecipients.Any()
                    ? string.Join(";", message.ToRecipients.Select(r => r.EmailAddress?.Address ?? ""))
                    : DBNull.Value);
            cmd.Parameters.AddWithValue("@Body", (object?)message.Body?.Content ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@ReceivedDateTimeUtc", 
                message.ReceivedDateTime?.UtcDateTime ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@HasAttachments", message.HasAttachments ?? false);
            cmd.Parameters.AddWithValue("@EmailConfigId", emailConfigId);

            try
            {
                await cmd.ExecuteNonQueryAsync();
            }
            catch (SqlException ex) when (ex.Number == 2627) // Duplicate key
            {
                // Silently skip duplicates (if tool is run multiple times)
            }
        }
    }

    public class EmailConfig
    {
        public int Id { get; set; }
        public string EmailId { get; set; } = "";
        public string MailboxUserPrincipalName { get; set; } = "";
        public string TenantId { get; set; } = "";
        public string ClientId { get; set; } = "";
        public string ClientSecret { get; set; } = "";
    }

    public class AuthHandler : DelegatingHandler
    {
        private readonly IConfidentialClientApplication _clientApp;

        public AuthHandler(IConfidentialClientApplication clientApp)
        {
            _clientApp = clientApp;
            InnerHandler = new HttpClientHandler();
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, System.Threading.CancellationToken cancellationToken)
        {
            var result = await _clientApp
                .AcquireTokenForClient(new[] { "https://graph.microsoft.com/.default" })
                .ExecuteAsync(cancellationToken);

            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", result.AccessToken);
            return await base.SendAsync(request, cancellationToken);
        }
    }
}
