using System;
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using MailGraphSqlite.Models;

public class Database : IDisposable
{
    private readonly string _connectionString;
    private readonly SqlConnection _conn;
    private readonly ILogger<Database>? _logger;
    private const int DEFAULT_COMMAND_TIMEOUT = 120; // 2 minutes default timeout for database operations

    // Accept a full SQL Server connection string (e.g. "Server=...;Database=...;User Id=...;Password=...;")
    public Database(string connectionString, ILogger<Database>? logger = null)
    {
        if (string.IsNullOrEmpty(connectionString)) throw new ArgumentNullException(nameof(connectionString));
        _connectionString = connectionString;
        _conn = new SqlConnection(_connectionString);
        _conn.Open();
        _logger = logger;
    }

    // Helper to create command with default timeout
    private SqlCommand CreateCommand(int? timeoutSeconds = null)
    {
        var cmd = _conn.CreateCommand();
        cmd.CommandTimeout = timeoutSeconds ?? DEFAULT_COMMAND_TIMEOUT;
        return cmd;
    }

    public void EnsureSchema()
    {
        // Create all required tables for the email management system
        var createSql = @"
-- EmailConfiguration table
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[EmailConfiguration]') AND type in (N'U'))
BEGIN
    CREATE TABLE dbo.EmailConfiguration (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        EmailId NVARCHAR(255) NOT NULL,
        TenantId NVARCHAR(255) NOT NULL,
        ClientId NVARCHAR(255) NOT NULL,
        ClientSecret NVARCHAR(500) NOT NULL,
        MailboxUserPrincipalName NVARCHAR(255) NOT NULL,
        IsActive BIT NOT NULL DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CreatedBy NVARCHAR(100) NOT NULL DEFAULT 'System',
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(100) NULL
    );
END

-- EmailDump table (enhanced version of Emails)
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[EmailDump]') AND type in (N'U'))
BEGIN
    CREATE TABLE dbo.EmailDump (
        Id NVARCHAR(50) PRIMARY KEY,
        MessageId NVARCHAR(200) UNIQUE,
        InternetMessageId NVARCHAR(500),
        ConversationId NVARCHAR(500),
        FromEmailId NVARCHAR(500),
        ToEmailId NVARCHAR(MAX),
        CcEmailId NVARCHAR(MAX),
        BccEmailId NVARCHAR(MAX),
        Subject NVARCHAR(1000),
        BodyPlainText NVARCHAR(MAX),
        BodyHtml NVARCHAR(MAX),
        IsActive BIT NOT NULL DEFAULT 1,
        Direction NVARCHAR(50) NOT NULL DEFAULT 'Incoming',
        CreatedAt DATETIME2 NOT NULL,
        CreatedBy NVARCHAR(100) NOT NULL DEFAULT 'API',
        SentDateTimeUtc DATETIME2,
        ReceivedDateTimeUtc DATETIME2,
        InteractionId NVARCHAR(50),
        RawJson NVARCHAR(MAX),
        EmailConfigId INT NULL
    );
END

-- Add ConversationId column if it doesn't exist
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[EmailDump]') AND name = 'ConversationId')
BEGIN
    ALTER TABLE dbo.EmailDump ADD ConversationId NVARCHAR(500) NULL;
END

-- Add EmailConfigId column if it doesn't exist
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[EmailDump]') AND name = 'EmailConfigId')
BEGIN
    ALTER TABLE dbo.EmailDump ADD EmailConfigId INT NULL;
END

-- Add IsPendingSend column if it doesn't exist
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[EmailDump]') AND name = 'IsPendingSend')
BEGIN
    ALTER TABLE dbo.EmailDump ADD IsPendingSend BIT NOT NULL DEFAULT 0;
END

-- Add SentDateTimeUtc column if it doesn't exist (for outgoing emails)
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[EmailDump]') AND name = 'SentDateTimeUtc')
BEGIN
    ALTER TABLE dbo.EmailDump ADD SentDateTimeUtc DATETIME2 NULL;
END

-- Attachments table
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Attachments]') AND type in (N'U'))
BEGIN
    CREATE TABLE dbo.Attachments (
        Id NVARCHAR(50) PRIMARY KEY,
        EmailDumpId NVARCHAR(50) NOT NULL,
        FileName NVARCHAR(500) NOT NULL,
        FilePath NVARCHAR(1000) NOT NULL,
        FileSize BIGINT NOT NULL,
        ContentType NVARCHAR(200),
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CreatedBy NVARCHAR(100) NOT NULL DEFAULT 'API',
        FOREIGN KEY (EmailDumpId) REFERENCES dbo.EmailDump(Id)
    );
END

-- Users table
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Users]') AND type in (N'U'))
BEGIN
    CREATE TABLE dbo.Users (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        Username NVARCHAR(100) UNIQUE NOT NULL,
        PasswordHash NVARCHAR(500) NOT NULL,
        Email NVARCHAR(255) NOT NULL,
        FullName NVARCHAR(200) NOT NULL,
        Role NVARCHAR(50) NOT NULL DEFAULT 'Agent',
        IsActive BIT NOT NULL DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CreatedBy NVARCHAR(100) NOT NULL DEFAULT 'System',
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(100) NULL,
        LastLoginAt DATETIME2 NULL
    );
END

-- Interactions table
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Interactions]') AND type in (N'U'))
BEGIN
    CREATE TABLE dbo.Interactions (
        Id NVARCHAR(50) PRIMARY KEY,
        TicketId NVARCHAR(50) UNIQUE NOT NULL,
        Name NVARCHAR(200) NOT NULL,
        EmailId NVARCHAR(255) NOT NULL,
        Status NVARCHAR(50) NOT NULL DEFAULT 'Open',
        Subject NVARCHAR(1000),
        AssignedToUserId INT NULL,
        EmailConfigId INT NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CreatedBy NVARCHAR(100) NOT NULL DEFAULT 'System',
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(100) NULL,
        ResolvedAt DATETIME2 NULL,
        FOREIGN KEY (AssignedToUserId) REFERENCES dbo.Users(Id)
    );
END

-- Add EmailConfigId column if it doesn't exist
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Interactions]') AND name = 'EmailConfigId')
BEGIN
    ALTER TABLE dbo.Interactions ADD EmailConfigId INT NULL;
END

-- Dispositions table
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Dispositions]') AND type in (N'U'))
BEGIN
    CREATE TABLE dbo.Dispositions (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        Name NVARCHAR(200) NOT NULL,
        Description NVARCHAR(500),
        IsActive BIT NOT NULL DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CreatedBy NVARCHAR(100) NOT NULL DEFAULT 'System'
    );
END

-- SubDispositions table
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[SubDispositions]') AND type in (N'U'))
BEGIN
    CREATE TABLE dbo.SubDispositions (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        DispositionId INT NOT NULL,
        Name NVARCHAR(200) NOT NULL,
        Description NVARCHAR(500),
        IsActive BIT NOT NULL DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CreatedBy NVARCHAR(100) NOT NULL DEFAULT 'System',
        FOREIGN KEY (DispositionId) REFERENCES dbo.Dispositions(Id)
    );
END

-- Actions table
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Actions]') AND type in (N'U'))
BEGIN
    CREATE TABLE dbo.Actions (
        Id NVARCHAR(50) PRIMARY KEY,
        InteractionId NVARCHAR(50) NOT NULL,
        ActionType NVARCHAR(50) NOT NULL,
        DispositionId INT NULL,
        SubDispositionId INT NULL,
        Remarks NVARCHAR(MAX),
        ActionDateTime DATETIME2 NOT NULL,
        PerformedByUserId INT NOT NULL,
        PerformedByName NVARCHAR(200) NOT NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CreatedBy NVARCHAR(100) NOT NULL DEFAULT 'API',
        FOREIGN KEY (InteractionId) REFERENCES dbo.Interactions(Id),
        FOREIGN KEY (DispositionId) REFERENCES dbo.Dispositions(Id),
        FOREIGN KEY (SubDispositionId) REFERENCES dbo.SubDispositions(Id),
        FOREIGN KEY (PerformedByUserId) REFERENCES dbo.Users(Id)
    );
END

-- Metadata table (for checkpointing and configuration)
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Metadata]') AND type in (N'U'))
BEGIN
    CREATE TABLE dbo.Metadata (
        [Key] NVARCHAR(200) PRIMARY KEY,
        [Value] NVARCHAR(MAX)
    );
END

-- Create indexes for performance
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_EmailDump_ReceivedDateTimeUtc' AND object_id = OBJECT_ID('dbo.EmailDump'))
BEGIN
    CREATE INDEX IX_EmailDump_ReceivedDateTimeUtc ON dbo.EmailDump (ReceivedDateTimeUtc);
END

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_EmailDump_InteractionId' AND object_id = OBJECT_ID('dbo.EmailDump'))
BEGIN
    CREATE INDEX IX_EmailDump_InteractionId ON dbo.EmailDump (InteractionId);
END

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Interactions_Status' AND object_id = OBJECT_ID('dbo.Interactions'))
BEGIN
    CREATE INDEX IX_Interactions_Status ON dbo.Interactions (Status);
END

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Interactions_AssignedToUserId' AND object_id = OBJECT_ID('dbo.Interactions'))
BEGIN
    CREATE INDEX IX_Interactions_AssignedToUserId ON dbo.Interactions (AssignedToUserId);
END

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Actions_InteractionId' AND object_id = OBJECT_ID('dbo.Actions'))
BEGIN
    CREATE INDEX IX_Actions_InteractionId ON dbo.Actions (InteractionId);
END

-- Insert default dispositions and subdispositions if not exists
IF NOT EXISTS (SELECT * FROM dbo.Dispositions)
BEGIN
    INSERT INTO dbo.Dispositions (Name, Description, IsActive, CreatedAt, CreatedBy)
    VALUES 
        ('Resolved', 'Issue resolved successfully', 1, GETUTCDATE(), 'System'),
        ('Closed', 'Ticket closed', 1, GETUTCDATE(), 'System'),
        ('Escalated', 'Escalated to higher authority', 1, GETUTCDATE(), 'System'),
        ('Pending', 'Awaiting response', 1, GETUTCDATE(), 'System');
END

IF NOT EXISTS (SELECT * FROM dbo.SubDispositions)
BEGIN
    DECLARE @ResolvedId INT = (SELECT Id FROM dbo.Dispositions WHERE Name = 'Resolved');
    DECLARE @ClosedId INT = (SELECT Id FROM dbo.Dispositions WHERE Name = 'Closed');
    DECLARE @EscalatedId INT = (SELECT Id FROM dbo.Dispositions WHERE Name = 'Escalated');
    DECLARE @PendingId INT = (SELECT Id FROM dbo.Dispositions WHERE Name = 'Pending');
    
    INSERT INTO dbo.SubDispositions (DispositionId, Name, Description, IsActive, CreatedAt, CreatedBy)
    VALUES 
        (@ResolvedId, 'Customer Satisfied', 'Customer is satisfied with resolution', 1, GETUTCDATE(), 'System'),
        (@ResolvedId, 'Issue Fixed', 'Technical issue fixed', 1, GETUTCDATE(), 'System'),
        (@ClosedId, 'No Response', 'No response from customer', 1, GETUTCDATE(), 'System'),
        (@ClosedId, 'Duplicate', 'Duplicate ticket', 1, GETUTCDATE(), 'System'),
        (@EscalatedId, 'Technical Team', 'Escalated to technical team', 1, GETUTCDATE(), 'System'),
        (@EscalatedId, 'Management', 'Escalated to management', 1, GETUTCDATE(), 'System'),
        (@PendingId, 'Awaiting Customer Response', 'Waiting for customer reply', 1, GETUTCDATE(), 'System'),
        (@PendingId, 'Awaiting Internal Review', 'Internal review pending', 1, GETUTCDATE(), 'System');
END

-- Create default admin user if not exists (password: Admin@123)
IF NOT EXISTS (SELECT * FROM dbo.Users WHERE Username = 'admin')
BEGIN
    -- Hash for 'Admin@123' - In production, use proper password hashing
    INSERT INTO dbo.Users (Username, PasswordHash, Email, FullName, Role, IsActive, CreatedAt, CreatedBy)
    VALUES ('admin', 'AQAAAAEAACcQAAAAEJZ8L7qJ9K3xHhB+mHGLrN9dY3K/zP8L9Q5X2J4M6N7R8S9T0U1V2W3X4Y5Z6A7B8C9D0==', 
            'admin@example.com', 'System Administrator', 'Manager', 1, GETUTCDATE(), 'System');
END
";
        using var cmd = CreateCommand(300); // 5 minutes timeout for schema creation
        cmd.CommandText = createSql;
        cmd.CommandType = CommandType.Text;
        cmd.ExecuteNonQuery();

        _logger?.LogInformation("Database schema ensured (Server={Server};Database={Database})", _conn.DataSource, _conn.Database);
    }

    /// <summary>
    /// Insert an email into EmailDump table. Returns true if the row was inserted, false if it already existed (duplicate).
    /// </summary>
    public bool InsertEmailDump(EmailDump email)
    {
        // Idempotent insert: only insert if a row with same MessageId does not exist.
        var sql = @"
INSERT INTO dbo.EmailDump (Id, MessageId, InternetMessageId, ConversationId, FromEmailId, ToEmailId, CcEmailId, BccEmailId, 
    Subject, BodyPlainText, BodyHtml, IsActive, Direction, CreatedAt, CreatedBy, SentDateTimeUtc, ReceivedDateTimeUtc, InteractionId, RawJson, EmailConfigId)
SELECT @Id, @MessageId, @InternetMessageId, @ConversationId, @FromEmailId, @ToEmailId, @CcEmailId, @BccEmailId,
    @Subject, @BodyPlainText, @BodyHtml, @IsActive, @Direction, @CreatedAt, @CreatedBy, @SentDateTimeUtc, @ReceivedDateTimeUtc, @InteractionId, @RawJson, @EmailConfigId
WHERE NOT EXISTS (SELECT 1 FROM dbo.EmailDump WHERE MessageId = @MessageId);
SELECT @@ROWCOUNT;
";
        using var tran = _conn.BeginTransaction();
        using var cmd = CreateCommand();
        cmd.Transaction = tran;
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@Id", (object)email.Id ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@MessageId", (object)email.MessageId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@InternetMessageId", (object)email.InternetMessageId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ConversationId", (object)email.ConversationId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@FromEmailId", (object)email.FromEmailId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ToEmailId", (object)email.ToEmailId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CcEmailId", (object)email.CcEmailId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@BccEmailId", (object)email.BccEmailId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Subject", (object)email.Subject ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@BodyPlainText", (object)email.BodyPlainText ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@BodyHtml", (object)email.BodyHtml ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@IsActive", email.IsActive);
        cmd.Parameters.AddWithValue("@Direction", (object)email.Direction ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CreatedAt", email.CreatedAt);
        cmd.Parameters.AddWithValue("@CreatedBy", (object)email.CreatedBy ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@SentDateTimeUtc", (object?)(email.SentDateTimeUtc.HasValue ? (object)email.SentDateTimeUtc.Value : DBNull.Value) ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ReceivedDateTimeUtc", (object?)(email.ReceivedDateTimeUtc.HasValue ? (object)email.ReceivedDateTimeUtc.Value : DBNull.Value) ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@InteractionId", (object?)email.InteractionId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@RawJson", (object)email.RawJson ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@EmailConfigId", (object?)email.EmailConfigId ?? DBNull.Value);

        var rowsAffected = Convert.ToInt32(cmd.ExecuteScalar());
        tran.Commit();

        if (rowsAffected > 0)
        {
            _logger?.LogDebug("InsertEmailDump: Inserted email MessageId={MessageId}", email.MessageId);
            return true;
        }
        else
        {
            _logger?.LogDebug("InsertEmailDump: Skipped duplicate email MessageId={MessageId}", email.MessageId);
            return false;
        }
    }

    public void InsertAttachment(Attachment attachment)
    {
        var sql = @"
INSERT INTO dbo.Attachments (Id, EmailDumpId, FileName, FilePath, FileSize, ContentType, CreatedAt, CreatedBy)
VALUES (@Id, @EmailDumpId, @FileName, @FilePath, @FileSize, @ContentType, @CreatedAt, @CreatedBy);
";
        using var tran = _conn.BeginTransaction();
        using var cmd = CreateCommand();
        cmd.Transaction = tran;
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@Id", attachment.Id);
        cmd.Parameters.AddWithValue("@EmailDumpId", attachment.EmailDumpId);
        cmd.Parameters.AddWithValue("@FileName", attachment.FileName);
        cmd.Parameters.AddWithValue("@FilePath", attachment.FilePath);
        cmd.Parameters.AddWithValue("@FileSize", attachment.FileSize);
        cmd.Parameters.AddWithValue("@ContentType", (object)attachment.ContentType ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CreatedAt", attachment.CreatedAt);
        cmd.Parameters.AddWithValue("@CreatedBy", attachment.CreatedBy);

        cmd.ExecuteNonQuery();
        tran.Commit();

        _logger?.LogDebug("InsertAttachment executed for EmailDumpId={EmailDumpId}, FileName={FileName}", attachment.EmailDumpId, attachment.FileName);
    }

    // Keep the old method for backward compatibility
    public void InsertEmail(EmailRecord r, int? emailConfigId = null)
    {
        // Convert to EmailDump format
        var emailDump = new EmailDump
        {
            Id = r.Id,
            MessageId = r.MessageId,
            InternetMessageId = r.InternetMessageId,
            FromEmailId = ExtractEmailAddress(r.SentFrom),
            ToEmailId = ExtractEmailAddresses(r.SentTo),
            CcEmailId = ExtractEmailAddresses(r.Cc),
            BccEmailId = ExtractEmailAddresses(r.Bcc),
            Subject = r.Subject,
            BodyPlainText = r.BodyText,
            BodyHtml = r.BodyHtml,
            IsActive = true,
            Direction = "Incoming",
            CreatedAt = ConvertToIST(DateTime.UtcNow),
            CreatedBy = "API",
            SentDateTimeUtc = r.SentDateTimeUtc,
            ReceivedDateTimeUtc = r.ReceivedDateTimeUtc,
            RawJson = r.RawJson,
            EmailConfigId = emailConfigId // Set EmailConfigId to ensure proper tracking
        };
        InsertEmailDump(emailDump);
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
        var emails = new System.Collections.Generic.List<string>();
        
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

    public System.Collections.Generic.List<EmailConfiguration> GetActiveEmailConfigurations()
    {
        var configs = new System.Collections.Generic.List<EmailConfiguration>();
        using var cmd = CreateCommand();
        cmd.CommandText = "SELECT Id, EmailId, TenantId, ClientId, ClientSecret, MailboxUserPrincipalName, IsActive, CreatedAt, CreatedBy, UpdatedAt, UpdatedBy FROM dbo.EmailConfiguration WHERE IsActive = 1";
        
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            configs.Add(new EmailConfiguration
            {
                Id = reader.GetInt32(0),
                EmailId = reader.GetString(1),
                TenantId = reader.GetString(2),
                ClientId = reader.GetString(3),
                ClientSecret = reader.GetString(4),
                MailboxUserPrincipalName = reader.GetString(5),
                IsActive = reader.GetBoolean(6),
                CreatedAt = reader.GetDateTime(7),
                CreatedBy = reader.GetString(8),
                UpdatedAt = reader.IsDBNull(9) ? null : reader.GetDateTime(9),
                UpdatedBy = reader.IsDBNull(10) ? null : reader.GetString(10)
            });
        }
        
        return configs;
    }

    public void CreateInteraction(Interaction interaction)
    {
        var sql = @"
INSERT INTO dbo.Interactions (Id, TicketId, Name, EmailId, Status, Subject, AssignedToUserId, EmailConfigId, CreatedAt, CreatedBy, UpdatedAt, UpdatedBy, ResolvedAt)
VALUES (@Id, @TicketId, @Name, @EmailId, @Status, @Subject, @AssignedToUserId, @EmailConfigId, @CreatedAt, @CreatedBy, @UpdatedAt, @UpdatedBy, @ResolvedAt);
";
        using var tran = _conn.BeginTransaction();
        using var cmd = CreateCommand();
        cmd.Transaction = tran;
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@Id", interaction.Id);
        cmd.Parameters.AddWithValue("@TicketId", interaction.TicketId);
        cmd.Parameters.AddWithValue("@Name", interaction.Name);
        cmd.Parameters.AddWithValue("@EmailId", interaction.EmailId);
        cmd.Parameters.AddWithValue("@Status", interaction.Status);
        cmd.Parameters.AddWithValue("@Subject", (object)interaction.Subject ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@AssignedToUserId", (object?)interaction.AssignedToUserId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@EmailConfigId", (object?)interaction.EmailConfigId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CreatedAt", interaction.CreatedAt);
        cmd.Parameters.AddWithValue("@CreatedBy", interaction.CreatedBy);
        cmd.Parameters.AddWithValue("@UpdatedAt", (object?)interaction.UpdatedAt ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@UpdatedBy", (object?)interaction.UpdatedBy ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ResolvedAt", (object?)interaction.ResolvedAt ?? DBNull.Value);

        cmd.ExecuteNonQuery();
        tran.Commit();

        _logger?.LogDebug("CreateInteraction executed for TicketId={TicketId}, EmailConfigId={EmailConfigId}", interaction.TicketId, interaction.EmailConfigId);
    }

    public void UpdateEmailWithInteraction(string emailDumpId, string interactionId)
    {
        var sql = "UPDATE dbo.EmailDump SET InteractionId = @InteractionId WHERE Id = @EmailDumpId";
        using var tran = _conn.BeginTransaction();
        using var cmd = CreateCommand();
        cmd.Transaction = tran;
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@InteractionId", interactionId);
        cmd.Parameters.AddWithValue("@EmailDumpId", emailDumpId);
        cmd.ExecuteNonQuery();
        tran.Commit();

        _logger?.LogDebug("UpdateEmailWithInteraction executed for EmailDumpId={EmailDumpId}", emailDumpId);
    }

    public System.Collections.Generic.List<EmailDump> GetUnassignedEmails()
    {
        var emails = new System.Collections.Generic.List<EmailDump>();
        using var cmd = CreateCommand();
        cmd.CommandText = "SELECT TOP 100 Id, MessageId, FromEmailId, Subject, CreatedAt, ConversationId, EmailConfigId FROM dbo.EmailDump WHERE InteractionId IS NULL AND Direction = 'Incoming' ORDER BY CreatedAt DESC";
        
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            emails.Add(new EmailDump
            {
                Id = reader.GetString(0),
                MessageId = reader.GetString(1),
                FromEmailId = reader.IsDBNull(2) ? "" : reader.GetString(2),
                Subject = reader.IsDBNull(3) ? "" : reader.GetString(3),
                CreatedAt = reader.GetDateTime(4),
                ConversationId = reader.IsDBNull(5) ? "" : reader.GetString(5),
                EmailConfigId = reader.IsDBNull(6) ? (int?)null : reader.GetInt32(6)
            });
        }
        
        return emails;
    }

    public string? GetMetadata(string key)
    {
        using var cmd = CreateCommand();
        cmd.CommandText = "SELECT [Value] FROM dbo.Metadata WHERE [Key] = @Key";
        cmd.Parameters.AddWithValue("@Key", key);
        using var rdr = cmd.ExecuteReader();
        if (rdr.Read())
        {
            return rdr.IsDBNull(0) ? null : rdr.GetString(0);
        }
        return null;
    }

    public bool EmailExistsByInternetMessageId(string internetMessageId)
    {
        if (string.IsNullOrEmpty(internetMessageId)) return false;
        
        using var cmd = CreateCommand();
        cmd.CommandText = "SELECT COUNT(1) FROM dbo.EmailDump WHERE InternetMessageId = @InternetMessageId";
        cmd.Parameters.AddWithValue("@InternetMessageId", internetMessageId);
        var count = (int)cmd.ExecuteScalar();
        return count > 0;
    }

    /// <summary>
    /// Check if email exists by both MessageId AND InternetMessageId for robust duplicate detection
    /// Returns true if either identifier matches an existing email, or if no identifiers are present
    /// </summary>
    public bool EmailExistsByEitherMessageId(string messageId, string internetMessageId)
    {
        // CRITICAL: If both identifiers are empty, reject the email to prevent data integrity issues
        // Returning true here signals "skip this email" to the caller, preventing insertion
        if (string.IsNullOrEmpty(messageId) && string.IsNullOrEmpty(internetMessageId))
        {
            _logger?.LogWarning("Rejecting email with no MessageId or InternetMessageId - cannot verify uniqueness. This indicates a problem with the source data.");
            return true; // Signal to skip this email by treating it as a duplicate
        }
        
        using var cmd = CreateCommand();
        
        // Query strategy depends on which identifiers are available:
        // - Both IDs: Check if either exists (most robust duplicate detection)
        // - Only one ID: Check if that single ID exists
        if (!string.IsNullOrEmpty(messageId) && !string.IsNullOrEmpty(internetMessageId))
        {
            cmd.CommandText = "SELECT COUNT(1) FROM dbo.EmailDump WHERE MessageId = @MessageId OR InternetMessageId = @InternetMessageId";
            cmd.Parameters.AddWithValue("@MessageId", messageId);
            cmd.Parameters.AddWithValue("@InternetMessageId", internetMessageId);
        }
        else if (!string.IsNullOrEmpty(messageId))
        {
            cmd.CommandText = "SELECT COUNT(1) FROM dbo.EmailDump WHERE MessageId = @MessageId";
            cmd.Parameters.AddWithValue("@MessageId", messageId);
        }
        else // only internetMessageId is available
        {
            cmd.CommandText = "SELECT COUNT(1) FROM dbo.EmailDump WHERE InternetMessageId = @InternetMessageId";
            cmd.Parameters.AddWithValue("@InternetMessageId", internetMessageId);
        }
        
        var count = (int)cmd.ExecuteScalar();
        return count > 0;
    }

    /// <summary>
    /// Enhanced duplicate detection that checks InternetMessageId, FromEmailId, ToEmailId AND timestamp combination
    /// This allows emails with the same InternetMessageId but different timestamps or recipients to be inserted
    /// Returns true if an email with matching criteria already exists
    /// </summary>
    public bool EmailExistsByInternetMessageIdAndTimestamp(string messageId, string internetMessageId, 
        DateTime? sentDateTime, DateTime? receivedDateTime, string fromEmailId = "", string toEmailId = "")
    {
        // If both identifiers are empty, reject the email
        if (string.IsNullOrEmpty(messageId) && string.IsNullOrEmpty(internetMessageId))
        {
            _logger?.LogWarning("Rejecting email with no MessageId or InternetMessageId - cannot verify uniqueness.");
            return true; // Signal to skip this email
        }
        
        using var cmd = CreateCommand();
        
        // Enhanced duplicate detection: check InternetMessageId + FromEmailId + ToEmailId + Timestamp
        // This prevents missing emails that have same ID but different recipients or timestamps
        if (!string.IsNullOrEmpty(internetMessageId) && receivedDateTime.HasValue)
        {
            // Use ReceivedDateTimeUtc (preferred) with From/To email validation
            cmd.CommandText = @"
                SELECT COUNT(1) FROM dbo.EmailDump 
                WHERE InternetMessageId = @InternetMessageId 
                AND ReceivedDateTimeUtc = @ReceivedDateTime
                AND FromEmailId = @FromEmailId
                AND ToEmailId = @ToEmailId";
            cmd.Parameters.AddWithValue("@InternetMessageId", internetMessageId);
            cmd.Parameters.AddWithValue("@ReceivedDateTime", receivedDateTime.Value);
            cmd.Parameters.AddWithValue("@FromEmailId", fromEmailId ?? "");
            cmd.Parameters.AddWithValue("@ToEmailId", toEmailId ?? "");
        }
        else if (!string.IsNullOrEmpty(internetMessageId) && sentDateTime.HasValue)
        {
            // Fallback to SentDateTimeUtc with From/To email validation
            cmd.CommandText = @"
                SELECT COUNT(1) FROM dbo.EmailDump 
                WHERE InternetMessageId = @InternetMessageId 
                AND SentDateTimeUtc = @SentDateTime
                AND FromEmailId = @FromEmailId
                AND ToEmailId = @ToEmailId";
            cmd.Parameters.AddWithValue("@InternetMessageId", internetMessageId);
            cmd.Parameters.AddWithValue("@SentDateTime", sentDateTime.Value);
            cmd.Parameters.AddWithValue("@FromEmailId", fromEmailId ?? "");
            cmd.Parameters.AddWithValue("@ToEmailId", toEmailId ?? "");
        }
        else if (!string.IsNullOrEmpty(messageId) && receivedDateTime.HasValue)
        {
            // Fallback to MessageId with ReceivedDateTime
            cmd.CommandText = @"
                SELECT COUNT(1) FROM dbo.EmailDump 
                WHERE MessageId = @MessageId 
                AND ReceivedDateTimeUtc = @ReceivedDateTime
                AND FromEmailId = @FromEmailId
                AND ToEmailId = @ToEmailId";
            cmd.Parameters.AddWithValue("@MessageId", messageId);
            cmd.Parameters.AddWithValue("@ReceivedDateTime", receivedDateTime.Value);
            cmd.Parameters.AddWithValue("@FromEmailId", fromEmailId ?? "");
            cmd.Parameters.AddWithValue("@ToEmailId", toEmailId ?? "");
        }
        else if (!string.IsNullOrEmpty(messageId) && sentDateTime.HasValue)
        {
            // Fallback to MessageId with SentDateTime
            cmd.CommandText = @"
                SELECT COUNT(1) FROM dbo.EmailDump 
                WHERE MessageId = @MessageId 
                AND SentDateTimeUtc = @SentDateTime
                AND FromEmailId = @FromEmailId
                AND ToEmailId = @ToEmailId";
            cmd.Parameters.AddWithValue("@MessageId", messageId);
            cmd.Parameters.AddWithValue("@SentDateTime", sentDateTime.Value);
            cmd.Parameters.AddWithValue("@FromEmailId", fromEmailId ?? "");
            cmd.Parameters.AddWithValue("@ToEmailId", toEmailId ?? "");
        }
        else
        {
            // If no timestamp available, fall back to basic ID check
            return EmailExistsByEitherMessageId(messageId, internetMessageId);
        }
        
        var count = (int)cmd.ExecuteScalar();
        return count > 0;
    }

    /// <summary>
    /// Get the InteractionId for an email (race condition prevention)
    /// Returns null if email has no interaction linked
    /// </summary>
    public string? GetEmailInteractionId(string emailId)
    {
        if (string.IsNullOrEmpty(emailId)) return null;
        
        using var cmd = CreateCommand();
        cmd.CommandText = "SELECT InteractionId FROM dbo.EmailDump WHERE Id = @EmailId";
        cmd.Parameters.AddWithValue("@EmailId", emailId);
        
        var result = cmd.ExecuteScalar();
        if (result == null || result == DBNull.Value) return null;
        return result.ToString();
    }

    public void SetMetadata(string key, string value)
    {
        // Upsert: update if exists else insert
        using var tran = _conn.BeginTransaction();
        using (var cmd = CreateCommand())
        {
            cmd.Transaction = tran;
            cmd.CommandText = @"
IF EXISTS (SELECT 1 FROM dbo.Metadata WHERE [Key] = @Key)
    UPDATE dbo.Metadata SET [Value] = @Value WHERE [Key] = @Key;
ELSE
    INSERT INTO dbo.Metadata ([Key], [Value]) VALUES (@Key, @Value);
";
            cmd.Parameters.AddWithValue("@Key", key);
            cmd.Parameters.AddWithValue("@Value", value ?? (object)DBNull.Value);
            cmd.ExecuteNonQuery();
        }
        tran.Commit();
        _logger?.LogDebug("Metadata set {Key}={Value}", key, value);
    }

    /// <summary>
    /// Find an existing Interaction by ConversationId (for email threading)
    /// Returns the InteractionId if found, null otherwise
    /// </summary>
    public string? FindInteractionByConversationId(string conversationId)
    {
        if (string.IsNullOrEmpty(conversationId)) return null;
        
        using var cmd = CreateCommand();
        cmd.CommandText = @"
SELECT TOP 1 i.Id 
FROM dbo.Interactions i
INNER JOIN dbo.EmailDump e ON e.InteractionId = i.Id
WHERE e.ConversationId = @ConversationId
ORDER BY i.CreatedAt ASC";
        cmd.Parameters.AddWithValue("@ConversationId", conversationId);
        
        using var rdr = cmd.ExecuteReader();
        if (rdr.Read())
        {
            return rdr.IsDBNull(0) ? null : rdr.GetString(0);
        }
        return null;
    }

    /// <summary>
    /// Create an interaction and immediately link the email to it
    /// This ensures email is never orphaned without an interaction
    /// </summary>
    public string CreateInteractionAndLinkEmail(string emailDumpId, string fromEmail, string subject, int? emailConfigId)
    {
        // Generate ticket ID in format TKT-YYYYMMDD-XXXXX
        var ticketId = $"TKT-{ConvertToIST(DateTime.UtcNow):yyyyMMdd}-{Guid.NewGuid().ToString().Substring(0, 5).ToUpper()}";
        var interactionId = Guid.NewGuid().ToString();
        
        using var tran = _conn.BeginTransaction();
        try
        {
            // Create the interaction
            using (var cmd = CreateCommand())
            {
                cmd.Transaction = tran;
                cmd.CommandText = @"
INSERT INTO dbo.Interactions (Id, TicketId, Name, EmailId, Status, Subject, EmailConfigId, CreatedAt, CreatedBy)
VALUES (@Id, @TicketId, @Name, @EmailId, 'Open', @Subject, @EmailConfigId, @CreatedAt, 'System')";
                cmd.Parameters.AddWithValue("@Id", interactionId);
                cmd.Parameters.AddWithValue("@TicketId", ticketId);
                cmd.Parameters.AddWithValue("@Name", fromEmail ?? "Unknown");
                cmd.Parameters.AddWithValue("@EmailId", fromEmail ?? "");
                cmd.Parameters.AddWithValue("@Subject", (object?)subject ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@EmailConfigId", (object?)emailConfigId ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@CreatedAt", ConvertToIST(DateTime.UtcNow));
                cmd.ExecuteNonQuery();
            }
            
            // Link the email to the interaction
            using (var cmd = CreateCommand())
            {
                cmd.Transaction = tran;
                cmd.CommandText = "UPDATE dbo.EmailDump SET InteractionId = @InteractionId WHERE Id = @EmailDumpId";
                cmd.Parameters.AddWithValue("@InteractionId", interactionId);
                cmd.Parameters.AddWithValue("@EmailDumpId", emailDumpId);
                cmd.ExecuteNonQuery();
            }
            
            tran.Commit();
            _logger?.LogInformation("Created interaction {TicketId} and linked email {EmailDumpId}", ticketId, emailDumpId);
            return interactionId;
        }
        catch
        {
            tran.Rollback();
            throw;
        }
    }

    /// <summary>
    /// Link an email to an existing interaction (for threading)
    /// </summary>
    public void LinkEmailToInteraction(string emailDumpId, string interactionId)
    {
        using var cmd = CreateCommand();
        cmd.CommandText = "UPDATE dbo.EmailDump SET InteractionId = @InteractionId WHERE Id = @EmailDumpId";
        cmd.Parameters.AddWithValue("@InteractionId", interactionId);
        cmd.Parameters.AddWithValue("@EmailDumpId", emailDumpId);
        cmd.ExecuteNonQuery();
        
        _logger?.LogDebug("Linked email {EmailDumpId} to existing interaction {InteractionId}", emailDumpId, interactionId);
    }

    /// <summary>
    /// Push video lead data to stored procedure usp_pushvideolead
    /// SP Parameters: @mobileno, @customername, @emailid, @product
    /// </summary>
    public void PushVideoLead(string mobileNo, string customerName, string emailId, string product)
    {
        try
        {
            using var cmd = CreateCommand();
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.CommandText = "usp_pushvideolead";
            
            cmd.Parameters.AddWithValue("@mobileno", mobileNo ?? "");
            cmd.Parameters.AddWithValue("@customername", customerName ?? "");
            cmd.Parameters.AddWithValue("@emailid", emailId ?? "");
            cmd.Parameters.AddWithValue("@product", product ?? "");
            
            cmd.ExecuteNonQuery();
            
            _logger?.LogInformation("Successfully pushed video lead: Mobile={Mobile}, Name={Name}, Email={Email}, Product={Product}", 
                mobileNo, customerName, emailId, product);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error pushing video lead to stored procedure: Mobile={Mobile}, Name={Name}, Email={Email}, Product={Product}", 
                mobileNo, customerName, emailId, product);
            throw;
        }
    }

    /// <summary>
    /// Mark an email as processed for video lead
    /// </summary>
    public void MarkEmailAsVideoLeadProcessed(string emailDumpId)
    {
        try
        {
            using var cmd = CreateCommand();
            cmd.CommandText = "UPDATE dbo.EmailDump SET IsActive = 0 WHERE Id = @EmailDumpId";
            cmd.Parameters.AddWithValue("@EmailDumpId", emailDumpId);
            cmd.ExecuteNonQuery();
            
            _logger?.LogDebug("Marked email {EmailDumpId} as video lead processed", emailDumpId);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error marking email as video lead processed: {EmailDumpId}", emailDumpId);
        }
    }

    /// <summary>
    /// Get all historical video call lead emails from a specific date
    /// </summary>
    public List<(string Id, string Subject, string BodyHtml)> GetHistoricalVideoCallLeads(DateTime fromDate)
    {
        var results = new List<(string Id, string Subject, string BodyHtml)>();
        
        try
        {
            using var cmd = CreateCommand();
            cmd.CommandText = @"
                SELECT Id, Subject, BodyHtml 
                FROM dbo.EmailDump 
                WHERE Subject = 'Lead Captured from Video Call' 
                AND ReceivedDateTimeUtc >= @StartDate 
                AND IsActive = 1
                ORDER BY ReceivedDateTimeUtc ASC";
            
            cmd.Parameters.AddWithValue("@StartDate", fromDate);

            using var reader = cmd.ExecuteReader();
            
            while (reader.Read())
            {
                var id = reader.GetString(0);
                var subject = reader.IsDBNull(1) ? "" : reader.GetString(1);
                var bodyHtml = reader.IsDBNull(2) ? "" : reader.GetString(2);
                
                results.Add((id, subject, bodyHtml));
            }
            
            _logger?.LogInformation("Found {Count} historical video call lead emails from {Date}", results.Count, fromDate);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error retrieving historical video call leads");
        }

        return results;
    }

    public void Dispose()
    {
        _conn?.Dispose();
    }
}