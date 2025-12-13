using System;
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

public class Database : IDisposable
{
    private readonly string _connectionString;
    private readonly SqlConnection _conn;
    private readonly ILogger<Database>? _logger;

    // Accept a full SQL Server connection string (e.g. "Server=...;Database=...;User Id=...;Password=...;")
    public Database(string connectionString, ILogger<Database>? logger = null)
    {
        if (string.IsNullOrEmpty(connectionString)) throw new ArgumentNullException(nameof(connectionString));
        _connectionString = connectionString;
        _conn = new SqlConnection(_connectionString);
        _conn.Open();
        _logger = logger;
    }

    public void EnsureSchema()
    {
        // Create Emails and Metadata tables if not exist (SQL Server compatible)
        var createSql = @"
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Emails]') AND type in (N'U'))
BEGIN
    CREATE TABLE dbo.Emails (
        Id NVARCHAR(50) PRIMARY KEY,
        MessageId NVARCHAR(200) UNIQUE,
        InternetMessageId NVARCHAR(500),
        Subject NVARCHAR(1000),
        BodyHtml NVARCHAR(MAX),
        BodyText NVARCHAR(MAX),
        SentTo NVARCHAR(MAX),
        SentFrom NVARCHAR(500),
        Cc NVARCHAR(MAX),
        Bcc NVARCHAR(MAX),
        SentDateTimeUtc DATETIME2,
        ReceivedDateTimeUtc DATETIME2,
        RawJson NVARCHAR(MAX)
    );
END

IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Metadata]') AND type in (N'U'))
BEGIN
    CREATE TABLE dbo.Metadata (
        [Key] NVARCHAR(200) PRIMARY KEY,
        [Value] NVARCHAR(MAX)
    );
END

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Emails_ReceivedDateTimeUtc' AND object_id = OBJECT_ID('dbo.Emails'))
BEGIN
    CREATE INDEX IX_Emails_ReceivedDateTimeUtc ON dbo.Emails (ReceivedDateTimeUtc);
END

-- Task Management Tables
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[ServerInventory]') AND type in (N'U'))
BEGIN
    CREATE TABLE dbo.ServerInventory (
        Id NVARCHAR(50) PRIMARY KEY,
        ServerName NVARCHAR(200) NOT NULL,
        IpAddress NVARCHAR(50),
        OperatingSystem NVARCHAR(200),
        Environment NVARCHAR(50),
        Location NVARCHAR(200),
        Status NVARCHAR(50),
        Username NVARCHAR(200),
        EncryptedPassword NVARCHAR(500),
        AccessDetails NVARCHAR(MAX),
        Description NVARCHAR(MAX),
        CreatedDateUtc DATETIME2 NOT NULL,
        LastModifiedDateUtc DATETIME2,
        CreatedBy NVARCHAR(200),
        LastModifiedBy NVARCHAR(200)
    );
END

IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[ApplicationInventory]') AND type in (N'U'))
BEGIN
    CREATE TABLE dbo.ApplicationInventory (
        Id NVARCHAR(50) PRIMARY KEY,
        ApplicationName NVARCHAR(200) NOT NULL,
        ApplicationCode NVARCHAR(100),
        Version NVARCHAR(50),
        Description NVARCHAR(MAX),
        Technology NVARCHAR(100),
        Status NVARCHAR(50),
        RepositoryUrl NVARCHAR(500),
        DocumentationUrl NVARCHAR(500),
        CreatedDateUtc DATETIME2 NOT NULL,
        LastModifiedDateUtc DATETIME2,
        CreatedBy NVARCHAR(200),
        LastModifiedBy NVARCHAR(200)
    );
END

IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Developers]') AND type in (N'U'))
BEGIN
    CREATE TABLE dbo.Developers (
        Id NVARCHAR(50) PRIMARY KEY,
        EmployeeId NVARCHAR(50),
        FullName NVARCHAR(200) NOT NULL,
        Email NVARCHAR(200),
        Phone NVARCHAR(50),
        Role NVARCHAR(100),
        Skills NVARCHAR(MAX),
        Team NVARCHAR(100),
        Status NVARCHAR(50),
        CreatedDateUtc DATETIME2 NOT NULL,
        LastModifiedDateUtc DATETIME2,
        CreatedBy NVARCHAR(200),
        LastModifiedBy NVARCHAR(200)
    );
END

IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Tasks]') AND type in (N'U'))
BEGIN
    CREATE TABLE dbo.Tasks (
        Id NVARCHAR(50) PRIMARY KEY,
        TaskNumber NVARCHAR(50) UNIQUE NOT NULL,
        Title NVARCHAR(500) NOT NULL,
        Description NVARCHAR(MAX),
        Status NVARCHAR(50),
        Priority NVARCHAR(50),
        TaskType NVARCHAR(50),
        AssignedToId NVARCHAR(50),
        AssignedToName NVARCHAR(200),
        ReportedById NVARCHAR(50),
        ReportedByName NVARCHAR(200),
        ApplicationId NVARCHAR(50),
        ServerId NVARCHAR(50),
        EmailId NVARCHAR(50),
        CreatedDateUtc DATETIME2 NOT NULL,
        DueDateUtc DATETIME2,
        StartDateUtc DATETIME2,
        CompletedDateUtc DATETIME2,
        LastModifiedDateUtc DATETIME2,
        EstimatedHours NVARCHAR(20),
        ActualHours NVARCHAR(20),
        Comments NVARCHAR(MAX),
        CreatedBy NVARCHAR(200),
        LastModifiedBy NVARCHAR(200)
    );
END

IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[DocumentAttachments]') AND type in (N'U'))
BEGIN
    CREATE TABLE dbo.DocumentAttachments (
        Id NVARCHAR(50) PRIMARY KEY,
        FileName NVARCHAR(500) NOT NULL,
        FileType NVARCHAR(50),
        FilePath NVARCHAR(1000),
        FileSizeBytes BIGINT,
        ContentType NVARCHAR(200),
        EntityType NVARCHAR(50),
        EntityId NVARCHAR(50),
        Description NVARCHAR(MAX),
        UploadedDateUtc DATETIME2 NOT NULL,
        UploadedBy NVARCHAR(200)
    );
END

IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[ServerApplicationMapping]') AND type in (N'U'))
BEGIN
    CREATE TABLE dbo.ServerApplicationMapping (
        Id NVARCHAR(50) PRIMARY KEY,
        ServerId NVARCHAR(50) NOT NULL,
        ApplicationId NVARCHAR(50) NOT NULL,
        DeploymentType NVARCHAR(50),
        Notes NVARCHAR(MAX),
        CreatedDateUtc DATETIME2 NOT NULL,
        CreatedBy NVARCHAR(200)
    );
END

IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[ApplicationDeveloperMapping]') AND type in (N'U'))
BEGIN
    CREATE TABLE dbo.ApplicationDeveloperMapping (
        Id NVARCHAR(50) PRIMARY KEY,
        ApplicationId NVARCHAR(50) NOT NULL,
        DeveloperId NVARCHAR(50) NOT NULL,
        Role NVARCHAR(100),
        AssignedDateUtc DATETIME2 NOT NULL,
        AssignedBy NVARCHAR(200)
    );
END

-- Create indexes for better query performance
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Tasks_Status' AND object_id = OBJECT_ID('dbo.Tasks'))
BEGIN
    CREATE INDEX IX_Tasks_Status ON dbo.Tasks (Status);
END

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Tasks_AssignedToId' AND object_id = OBJECT_ID('dbo.Tasks'))
BEGIN
    CREATE INDEX IX_Tasks_AssignedToId ON dbo.Tasks (AssignedToId);
END

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Tasks_EmailId' AND object_id = OBJECT_ID('dbo.Tasks'))
BEGIN
    CREATE INDEX IX_Tasks_EmailId ON dbo.Tasks (EmailId);
END
";
        using var cmd = _conn.CreateCommand();
        cmd.CommandText = createSql;
        cmd.CommandType = CommandType.Text;
        cmd.ExecuteNonQuery();

        _logger?.LogInformation("Database schema ensured (Server={Server};Database={Database})", _conn.DataSource, _conn.Database);
    }

    public void InsertEmail(EmailRecord r)
    {
        // Idempotent insert: only insert if a row with same MessageId does not exist.
        var sql = @"
INSERT INTO dbo.Emails (Id, MessageId, InternetMessageId, Subject, BodyHtml, BodyText, SentTo, SentFrom, Cc, Bcc, SentDateTimeUtc, ReceivedDateTimeUtc, RawJson)
SELECT @Id, @MessageId, @InternetMessageId, @Subject, @BodyHtml, @BodyText, @SentTo, @SentFrom, @Cc, @Bcc, @SentDateTimeUtc, @ReceivedDateTimeUtc, @RawJson
WHERE NOT EXISTS (SELECT 1 FROM dbo.Emails WHERE MessageId = @MessageId);
";
        using var tran = _conn.BeginTransaction();
        using var cmd = _conn.CreateCommand();
        cmd.Transaction = tran;
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@Id", (object)r.Id ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@MessageId", (object)r.MessageId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@InternetMessageId", (object)r.InternetMessageId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Subject", (object)r.Subject ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@BodyHtml", (object)r.BodyHtml ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@BodyText", (object)r.BodyText ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@SentTo", (object)r.SentTo ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@SentFrom", (object)r.SentFrom ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Cc", (object)r.Cc ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Bcc", (object)r.Bcc ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@SentDateTimeUtc", (object?) (r.SentDateTimeUtc.HasValue ? (object)r.SentDateTimeUtc.Value : DBNull.Value) ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ReceivedDateTimeUtc", (object?) (r.ReceivedDateTimeUtc.HasValue ? (object)r.ReceivedDateTimeUtc.Value : DBNull.Value) ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@RawJson", (object)r.RawJson ?? DBNull.Value);

        cmd.ExecuteNonQuery();
        tran.Commit();

        _logger?.LogDebug("InsertEmail executed for MessageId={MessageId}", r.MessageId);
    }

    public string? GetMetadata(string key)
    {
        using var cmd = _conn.CreateCommand();
        cmd.CommandText = "SELECT [Value] FROM dbo.Metadata WHERE [Key] = @Key";
        cmd.Parameters.AddWithValue("@Key", key);
        using var rdr = cmd.ExecuteReader();
        if (rdr.Read())
        {
            return rdr.IsDBNull(0) ? null : rdr.GetString(0);
        }
        return null;
    }

    public void SetMetadata(string key, string value)
    {
        // Upsert: update if exists else insert
        using var tran = _conn.BeginTransaction();
        using (var cmd = _conn.CreateCommand())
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

    // Server Inventory CRUD
    public void InsertServerInventory(ServerInventory server)
    {
        var sql = @"
INSERT INTO dbo.ServerInventory (Id, ServerName, IpAddress, OperatingSystem, Environment, Location, Status, 
    Username, EncryptedPassword, AccessDetails, Description, CreatedDateUtc, LastModifiedDateUtc, CreatedBy, LastModifiedBy)
VALUES (@Id, @ServerName, @IpAddress, @OperatingSystem, @Environment, @Location, @Status, 
    @Username, @EncryptedPassword, @AccessDetails, @Description, @CreatedDateUtc, @LastModifiedDateUtc, @CreatedBy, @LastModifiedBy)";
        
        using var tran = _conn.BeginTransaction();
        using var cmd = _conn.CreateCommand();
        cmd.Transaction = tran;
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@Id", server.Id);
        cmd.Parameters.AddWithValue("@ServerName", server.ServerName);
        cmd.Parameters.AddWithValue("@IpAddress", (object)server.IpAddress ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@OperatingSystem", (object)server.OperatingSystem ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Environment", (object)server.Environment ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Location", (object)server.Location ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Status", (object)server.Status ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Username", (object)server.Username ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@EncryptedPassword", (object)server.EncryptedPassword ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@AccessDetails", (object)server.AccessDetails ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Description", (object)server.Description ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CreatedDateUtc", server.CreatedDateUtc);
        cmd.Parameters.AddWithValue("@LastModifiedDateUtc", (object?)server.LastModifiedDateUtc ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CreatedBy", (object)server.CreatedBy ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@LastModifiedBy", (object)server.LastModifiedBy ?? DBNull.Value);
        cmd.ExecuteNonQuery();
        tran.Commit();
        _logger?.LogDebug("InsertServerInventory executed for Id={Id}", server.Id);
    }

    // Application Inventory CRUD
    public void InsertApplicationInventory(ApplicationInventory app)
    {
        var sql = @"
INSERT INTO dbo.ApplicationInventory (Id, ApplicationName, ApplicationCode, Version, Description, Technology, 
    Status, RepositoryUrl, DocumentationUrl, CreatedDateUtc, LastModifiedDateUtc, CreatedBy, LastModifiedBy)
VALUES (@Id, @ApplicationName, @ApplicationCode, @Version, @Description, @Technology, 
    @Status, @RepositoryUrl, @DocumentationUrl, @CreatedDateUtc, @LastModifiedDateUtc, @CreatedBy, @LastModifiedBy)";
        
        using var tran = _conn.BeginTransaction();
        using var cmd = _conn.CreateCommand();
        cmd.Transaction = tran;
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@Id", app.Id);
        cmd.Parameters.AddWithValue("@ApplicationName", app.ApplicationName);
        cmd.Parameters.AddWithValue("@ApplicationCode", (object)app.ApplicationCode ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Version", (object)app.Version ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Description", (object)app.Description ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Technology", (object)app.Technology ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Status", (object)app.Status ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@RepositoryUrl", (object)app.RepositoryUrl ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@DocumentationUrl", (object)app.DocumentationUrl ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CreatedDateUtc", app.CreatedDateUtc);
        cmd.Parameters.AddWithValue("@LastModifiedDateUtc", (object?)app.LastModifiedDateUtc ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CreatedBy", (object)app.CreatedBy ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@LastModifiedBy", (object)app.LastModifiedBy ?? DBNull.Value);
        cmd.ExecuteNonQuery();
        tran.Commit();
        _logger?.LogDebug("InsertApplicationInventory executed for Id={Id}", app.Id);
    }

    // Developer CRUD
    public void InsertDeveloper(Developer dev)
    {
        var sql = @"
INSERT INTO dbo.Developers (Id, EmployeeId, FullName, Email, Phone, Role, Skills, Team, Status, 
    CreatedDateUtc, LastModifiedDateUtc, CreatedBy, LastModifiedBy)
VALUES (@Id, @EmployeeId, @FullName, @Email, @Phone, @Role, @Skills, @Team, @Status, 
    @CreatedDateUtc, @LastModifiedDateUtc, @CreatedBy, @LastModifiedBy)";
        
        using var tran = _conn.BeginTransaction();
        using var cmd = _conn.CreateCommand();
        cmd.Transaction = tran;
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@Id", dev.Id);
        cmd.Parameters.AddWithValue("@EmployeeId", (object)dev.EmployeeId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@FullName", dev.FullName);
        cmd.Parameters.AddWithValue("@Email", (object)dev.Email ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Phone", (object)dev.Phone ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Role", (object)dev.Role ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Skills", (object)dev.Skills ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Team", (object)dev.Team ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Status", (object)dev.Status ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CreatedDateUtc", dev.CreatedDateUtc);
        cmd.Parameters.AddWithValue("@LastModifiedDateUtc", (object?)dev.LastModifiedDateUtc ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CreatedBy", (object)dev.CreatedBy ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@LastModifiedBy", (object)dev.LastModifiedBy ?? DBNull.Value);
        cmd.ExecuteNonQuery();
        tran.Commit();
        _logger?.LogDebug("InsertDeveloper executed for Id={Id}", dev.Id);
    }

    // Task CRUD
    public void InsertTask(TaskRecord task)
    {
        var sql = @"
INSERT INTO dbo.Tasks (Id, TaskNumber, Title, Description, Status, Priority, TaskType, 
    AssignedToId, AssignedToName, ReportedById, ReportedByName, ApplicationId, ServerId, EmailId,
    CreatedDateUtc, DueDateUtc, StartDateUtc, CompletedDateUtc, LastModifiedDateUtc, 
    EstimatedHours, ActualHours, Comments, CreatedBy, LastModifiedBy)
VALUES (@Id, @TaskNumber, @Title, @Description, @Status, @Priority, @TaskType, 
    @AssignedToId, @AssignedToName, @ReportedById, @ReportedByName, @ApplicationId, @ServerId, @EmailId,
    @CreatedDateUtc, @DueDateUtc, @StartDateUtc, @CompletedDateUtc, @LastModifiedDateUtc, 
    @EstimatedHours, @ActualHours, @Comments, @CreatedBy, @LastModifiedBy)";
        
        using var tran = _conn.BeginTransaction();
        using var cmd = _conn.CreateCommand();
        cmd.Transaction = tran;
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@Id", task.Id);
        cmd.Parameters.AddWithValue("@TaskNumber", task.TaskNumber);
        cmd.Parameters.AddWithValue("@Title", task.Title);
        cmd.Parameters.AddWithValue("@Description", (object)task.Description ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Status", (object)task.Status ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Priority", (object)task.Priority ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@TaskType", (object)task.TaskType ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@AssignedToId", (object)task.AssignedToId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@AssignedToName", (object)task.AssignedToName ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ReportedById", (object)task.ReportedById ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ReportedByName", (object)task.ReportedByName ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ApplicationId", (object)task.ApplicationId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ServerId", (object)task.ServerId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@EmailId", (object)task.EmailId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CreatedDateUtc", task.CreatedDateUtc);
        cmd.Parameters.AddWithValue("@DueDateUtc", (object?)task.DueDateUtc ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@StartDateUtc", (object?)task.StartDateUtc ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CompletedDateUtc", (object?)task.CompletedDateUtc ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@LastModifiedDateUtc", (object?)task.LastModifiedDateUtc ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@EstimatedHours", (object)task.EstimatedHours ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ActualHours", (object)task.ActualHours ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Comments", (object)task.Comments ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CreatedBy", (object)task.CreatedBy ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@LastModifiedBy", (object)task.LastModifiedBy ?? DBNull.Value);
        cmd.ExecuteNonQuery();
        tran.Commit();
        _logger?.LogDebug("InsertTask executed for TaskNumber={TaskNumber}", task.TaskNumber);
    }

    public void UpdateTaskStatus(string taskId, string status, string? completedDateUtc = null)
    {
        var sql = @"
UPDATE dbo.Tasks 
SET Status = @Status, 
    CompletedDateUtc = @CompletedDateUtc,
    LastModifiedDateUtc = @LastModifiedDateUtc
WHERE Id = @Id";
        
        using var tran = _conn.BeginTransaction();
        using var cmd = _conn.CreateCommand();
        cmd.Transaction = tran;
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@Id", taskId);
        cmd.Parameters.AddWithValue("@Status", status);
        cmd.Parameters.AddWithValue("@CompletedDateUtc", string.IsNullOrEmpty(completedDateUtc) ? DBNull.Value : (object)completedDateUtc);
        cmd.Parameters.AddWithValue("@LastModifiedDateUtc", DateTime.UtcNow);
        cmd.ExecuteNonQuery();
        tran.Commit();
        _logger?.LogDebug("UpdateTaskStatus executed for Id={Id}", taskId);
    }

    public string GetNextTaskNumber()
    {
        using var cmd = _conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM dbo.Tasks";
        var count = (int)cmd.ExecuteScalar();
        return $"TASK-{(count + 1):D5}";
    }

    // Document Attachment CRUD
    public void InsertDocumentAttachment(DocumentAttachment doc)
    {
        var sql = @"
INSERT INTO dbo.DocumentAttachments (Id, FileName, FileType, FilePath, FileSizeBytes, ContentType, 
    EntityType, EntityId, Description, UploadedDateUtc, UploadedBy)
VALUES (@Id, @FileName, @FileType, @FilePath, @FileSizeBytes, @ContentType, 
    @EntityType, @EntityId, @Description, @UploadedDateUtc, @UploadedBy)";
        
        using var tran = _conn.BeginTransaction();
        using var cmd = _conn.CreateCommand();
        cmd.Transaction = tran;
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@Id", doc.Id);
        cmd.Parameters.AddWithValue("@FileName", doc.FileName);
        cmd.Parameters.AddWithValue("@FileType", (object)doc.FileType ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@FilePath", (object)doc.FilePath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@FileSizeBytes", doc.FileSizeBytes);
        cmd.Parameters.AddWithValue("@ContentType", (object)doc.ContentType ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@EntityType", (object)doc.EntityType ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@EntityId", (object)doc.EntityId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Description", (object)doc.Description ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@UploadedDateUtc", doc.UploadedDateUtc);
        cmd.Parameters.AddWithValue("@UploadedBy", (object)doc.UploadedBy ?? DBNull.Value);
        cmd.ExecuteNonQuery();
        tran.Commit();
        _logger?.LogDebug("InsertDocumentAttachment executed for Id={Id}", doc.Id);
    }

    // Mapping CRUD
    public void InsertServerApplicationMapping(ServerApplicationMapping mapping)
    {
        var sql = @"
INSERT INTO dbo.ServerApplicationMapping (Id, ServerId, ApplicationId, DeploymentType, Notes, CreatedDateUtc, CreatedBy)
VALUES (@Id, @ServerId, @ApplicationId, @DeploymentType, @Notes, @CreatedDateUtc, @CreatedBy)";
        
        using var tran = _conn.BeginTransaction();
        using var cmd = _conn.CreateCommand();
        cmd.Transaction = tran;
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@Id", mapping.Id);
        cmd.Parameters.AddWithValue("@ServerId", mapping.ServerId);
        cmd.Parameters.AddWithValue("@ApplicationId", mapping.ApplicationId);
        cmd.Parameters.AddWithValue("@DeploymentType", (object)mapping.DeploymentType ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Notes", (object)mapping.Notes ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CreatedDateUtc", mapping.CreatedDateUtc);
        cmd.Parameters.AddWithValue("@CreatedBy", (object)mapping.CreatedBy ?? DBNull.Value);
        cmd.ExecuteNonQuery();
        tran.Commit();
        _logger?.LogDebug("InsertServerApplicationMapping executed for Id={Id}", mapping.Id);
    }

    public void InsertApplicationDeveloperMapping(ApplicationDeveloperMapping mapping)
    {
        var sql = @"
INSERT INTO dbo.ApplicationDeveloperMapping (Id, ApplicationId, DeveloperId, Role, AssignedDateUtc, AssignedBy)
VALUES (@Id, @ApplicationId, @DeveloperId, @Role, @AssignedDateUtc, @AssignedBy)";
        
        using var tran = _conn.BeginTransaction();
        using var cmd = _conn.CreateCommand();
        cmd.Transaction = tran;
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@Id", mapping.Id);
        cmd.Parameters.AddWithValue("@ApplicationId", mapping.ApplicationId);
        cmd.Parameters.AddWithValue("@DeveloperId", mapping.DeveloperId);
        cmd.Parameters.AddWithValue("@Role", (object)mapping.Role ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@AssignedDateUtc", mapping.AssignedDateUtc);
        cmd.Parameters.AddWithValue("@AssignedBy", (object)mapping.AssignedBy ?? DBNull.Value);
        cmd.ExecuteNonQuery();
        tran.Commit();
        _logger?.LogDebug("InsertApplicationDeveloperMapping executed for Id={Id}", mapping.Id);
    }

    public void Dispose()
    {
        _conn?.Dispose();
    }
}