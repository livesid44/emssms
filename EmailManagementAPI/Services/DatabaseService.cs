using Microsoft.Data.SqlClient;
using System.Data;
using MailGraphSqlite.Models;
using EmailManagementAPI.DTOs;

namespace EmailManagementAPI.Services
{
    public class DatabaseService
    {
        private readonly string _connectionString;
        private readonly ILogger<DatabaseService> _logger;

        public DatabaseService(IConfiguration configuration, ILogger<DatabaseService> logger)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") 
                ?? throw new InvalidOperationException("Connection string not found");
            _logger = logger;
        }

        private SqlConnection GetConnection()
        {
            var conn = new SqlConnection(_connectionString);
            conn.Open();
            return conn;
        }

        // User Methods
        public async Task<User?> GetUserByUsernameAsync(string username)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT Id, Username, PasswordHash, Email, FullName, Role, IsActive, CreatedAt, LastLoginAt FROM dbo.Users WHERE Username = @Username";
            cmd.Parameters.AddWithValue("@Username", username);

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new User
                {
                    Id = reader.GetInt32(0),
                    Username = reader.GetString(1),
                    PasswordHash = reader.GetString(2),
                    Email = reader.GetString(3),
                    FullName = reader.GetString(4),
                    Role = reader.GetString(5),
                    IsActive = reader.GetBoolean(6),
                    CreatedAt = reader.GetDateTime(7),
                    LastLoginAt = reader.IsDBNull(8) ? null : reader.GetDateTime(8)
                };
            }

            return null;
        }

        public async Task UpdateUserLastLoginAsync(int userId)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE dbo.Users SET LastLoginAt = @Now WHERE Id = @UserId";
            cmd.Parameters.AddWithValue("@UserId", userId);
            cmd.Parameters.AddWithValue("@Now", DateTime.UtcNow);
            await cmd.ExecuteNonQueryAsync();
        }

        // Interaction Methods
        public async Task<List<InteractionDto>> GetInteractionsAsync(string? status = null, int? assignedToUserId = null, int page = 1, int pageSize = 50)
        {
            var interactions = new List<InteractionDto>();
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();

            var whereClauses = new List<string>();
            if (!string.IsNullOrEmpty(status))
            {
                whereClauses.Add("i.Status = @Status");
                cmd.Parameters.AddWithValue("@Status", status);
            }
            if (assignedToUserId.HasValue)
            {
                whereClauses.Add("i.AssignedToUserId = @AssignedToUserId");
                cmd.Parameters.AddWithValue("@AssignedToUserId", assignedToUserId.Value);
            }

            var whereClause = whereClauses.Count > 0 ? "WHERE " + string.Join(" AND ", whereClauses) : "";

            cmd.CommandText = $@"
                SELECT i.Id, i.TicketId, i.Name, i.EmailId, i.Status, i.Subject, 
                       i.AssignedToUserId, u.FullName as AssignedToUserName,
                       i.CreatedAt, i.UpdatedAt, i.ResolvedAt,
                       (SELECT COUNT(*) FROM dbo.EmailDump WHERE InteractionId = i.Id) as EmailCount
                FROM dbo.Interactions i
                LEFT JOIN dbo.Users u ON i.AssignedToUserId = u.Id
                {whereClause}
                ORDER BY i.CreatedAt DESC
                OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY";

            cmd.Parameters.AddWithValue("@Offset", (page - 1) * pageSize);
            cmd.Parameters.AddWithValue("@PageSize", pageSize);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                interactions.Add(new InteractionDto
                {
                    Id = reader.GetString(0),
                    TicketId = reader.GetString(1),
                    Name = reader.GetString(2),
                    EmailId = reader.GetString(3),
                    Status = reader.GetString(4),
                    Subject = reader.IsDBNull(5) ? "" : reader.GetString(5),
                    AssignedToUserId = reader.IsDBNull(6) ? null : reader.GetInt32(6),
                    AssignedToUserName = reader.IsDBNull(7) ? null : reader.GetString(7),
                    CreatedAt = reader.GetDateTime(8),
                    UpdatedAt = reader.IsDBNull(9) ? null : reader.GetDateTime(9),
                    ResolvedAt = reader.IsDBNull(10) ? null : reader.GetDateTime(10),
                    EmailCount = reader.GetInt32(11)
                });
            }

            return interactions;
        }

        public async Task<InteractionDto?> GetInteractionByIdAsync(string interactionId)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT i.Id, i.TicketId, i.Name, i.EmailId, i.Status, i.Subject, 
                       i.AssignedToUserId, u.FullName as AssignedToUserName,
                       i.CreatedAt, i.UpdatedAt, i.ResolvedAt,
                       (SELECT COUNT(*) FROM dbo.EmailDump WHERE InteractionId = i.Id) as EmailCount
                FROM dbo.Interactions i
                LEFT JOIN dbo.Users u ON i.AssignedToUserId = u.Id
                WHERE i.Id = @InteractionId";

            cmd.Parameters.AddWithValue("@InteractionId", interactionId);

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new InteractionDto
                {
                    Id = reader.GetString(0),
                    TicketId = reader.GetString(1),
                    Name = reader.GetString(2),
                    EmailId = reader.GetString(3),
                    Status = reader.GetString(4),
                    Subject = reader.IsDBNull(5) ? "" : reader.GetString(5),
                    AssignedToUserId = reader.IsDBNull(6) ? null : reader.GetInt32(6),
                    AssignedToUserName = reader.IsDBNull(7) ? null : reader.GetString(7),
                    CreatedAt = reader.GetDateTime(8),
                    UpdatedAt = reader.IsDBNull(9) ? null : reader.GetDateTime(9),
                    ResolvedAt = reader.IsDBNull(10) ? null : reader.GetDateTime(10),
                    EmailCount = reader.GetInt32(11)
                };
            }

            return null;
        }

        public async Task AssignInteractionAsync(string interactionId, int userId, string updatedBy)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                UPDATE dbo.Interactions 
                SET AssignedToUserId = @UserId, 
                    Status = 'Assigned',
                    UpdatedAt = @Now, 
                    UpdatedBy = @UpdatedBy
                WHERE Id = @InteractionId";

            cmd.Parameters.AddWithValue("@InteractionId", interactionId);
            cmd.Parameters.AddWithValue("@UserId", userId);
            cmd.Parameters.AddWithValue("@Now", DateTime.UtcNow);
            cmd.Parameters.AddWithValue("@UpdatedBy", updatedBy);

            await cmd.ExecuteNonQueryAsync();
        }

        // Email Methods
        public async Task<List<EmailDto>> GetEmailsByInteractionIdAsync(string interactionId)
        {
            var emails = new List<EmailDto>();
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT Id, FromEmailId, ToEmailId, Subject, BodyHtml, BodyPlainText, Direction, CreatedAt
                FROM dbo.EmailDump
                WHERE InteractionId = @InteractionId
                ORDER BY CreatedAt ASC";

            cmd.Parameters.AddWithValue("@InteractionId", interactionId);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var email = new EmailDto
                {
                    Id = reader.GetString(0),
                    FromEmailId = reader.IsDBNull(1) ? "" : reader.GetString(1),
                    ToEmailId = reader.IsDBNull(2) ? "" : reader.GetString(2),
                    Subject = reader.IsDBNull(3) ? "" : reader.GetString(3),
                    BodyHtml = reader.IsDBNull(4) ? "" : reader.GetString(4),
                    BodyPlainText = reader.IsDBNull(5) ? "" : reader.GetString(5),
                    Direction = reader.GetString(6),
                    CreatedAt = reader.GetDateTime(7)
                };

                emails.Add(email);
            }

            // Get attachments for each email
            foreach (var email in emails)
            {
                email.Attachments = await GetAttachmentsByEmailIdAsync(email.Id);
            }

            return emails;
        }

        public async Task<List<AttachmentDto>> GetAttachmentsByEmailIdAsync(string emailDumpId)
        {
            var attachments = new List<AttachmentDto>();
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT Id, FileName, FileSize, ContentType FROM dbo.Attachments WHERE EmailDumpId = @EmailDumpId";
            cmd.Parameters.AddWithValue("@EmailDumpId", emailDumpId);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                attachments.Add(new AttachmentDto
                {
                    Id = reader.GetString(0),
                    FileName = reader.GetString(1),
                    FileSize = reader.GetInt64(2),
                    ContentType = reader.IsDBNull(3) ? "" : reader.GetString(3)
                });
            }

            return attachments;
        }

        public async Task SaveOutgoingEmailAsync(EmailDump email)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                INSERT INTO dbo.EmailDump (Id, MessageId, FromEmailId, ToEmailId, Subject, BodyHtml, BodyPlainText, 
                    Direction, CreatedAt, CreatedBy, InteractionId, IsActive)
                VALUES (@Id, @MessageId, @FromEmailId, @ToEmailId, @Subject, @BodyHtml, @BodyPlainText, 
                    @Direction, @CreatedAt, @CreatedBy, @InteractionId, @IsActive)";

            cmd.Parameters.AddWithValue("@Id", email.Id);
            cmd.Parameters.AddWithValue("@MessageId", Guid.NewGuid().ToString());
            cmd.Parameters.AddWithValue("@FromEmailId", email.FromEmailId);
            cmd.Parameters.AddWithValue("@ToEmailId", email.ToEmailId);
            cmd.Parameters.AddWithValue("@Subject", email.Subject);
            cmd.Parameters.AddWithValue("@BodyHtml", email.BodyHtml);
            cmd.Parameters.AddWithValue("@BodyPlainText", email.BodyPlainText);
            cmd.Parameters.AddWithValue("@Direction", "Outgoing");
            cmd.Parameters.AddWithValue("@CreatedAt", DateTime.UtcNow);
            cmd.Parameters.AddWithValue("@CreatedBy", email.CreatedBy);
            cmd.Parameters.AddWithValue("@InteractionId", email.InteractionId ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@IsActive", true);

            await cmd.ExecuteNonQueryAsync();
        }

        // Action Methods
        public async Task RecordActionAsync(ActionRecord action)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                INSERT INTO dbo.Actions (Id, InteractionId, ActionType, DispositionId, SubDispositionId, 
                    Remarks, ActionDateTime, PerformedByUserId, PerformedByName, CreatedAt, CreatedBy)
                VALUES (@Id, @InteractionId, @ActionType, @DispositionId, @SubDispositionId, 
                    @Remarks, @ActionDateTime, @PerformedByUserId, @PerformedByName, @CreatedAt, @CreatedBy)";

            cmd.Parameters.AddWithValue("@Id", action.Id);
            cmd.Parameters.AddWithValue("@InteractionId", action.InteractionId);
            cmd.Parameters.AddWithValue("@ActionType", action.ActionType);
            cmd.Parameters.AddWithValue("@DispositionId", action.DispositionId ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@SubDispositionId", action.SubDispositionId ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@Remarks", action.Remarks);
            cmd.Parameters.AddWithValue("@ActionDateTime", action.ActionDateTime);
            cmd.Parameters.AddWithValue("@PerformedByUserId", action.PerformedByUserId);
            cmd.Parameters.AddWithValue("@PerformedByName", action.PerformedByName);
            cmd.Parameters.AddWithValue("@CreatedAt", DateTime.UtcNow);
            cmd.Parameters.AddWithValue("@CreatedBy", action.CreatedBy);

            await cmd.ExecuteNonQueryAsync();

            // If action is Resolve, update interaction status
            if (action.ActionType == "Resolve")
            {
                await UpdateInteractionStatusAsync(action.InteractionId, "Resolved", action.PerformedByName);
            }
        }

        private async Task UpdateInteractionStatusAsync(string interactionId, string status, string updatedBy)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                UPDATE dbo.Interactions 
                SET Status = @Status, 
                    UpdatedAt = @Now, 
                    UpdatedBy = @UpdatedBy,
                    ResolvedAt = CASE WHEN @Status = 'Resolved' THEN @Now ELSE ResolvedAt END
                WHERE Id = @InteractionId";

            cmd.Parameters.AddWithValue("@InteractionId", interactionId);
            cmd.Parameters.AddWithValue("@Status", status);
            cmd.Parameters.AddWithValue("@Now", DateTime.UtcNow);
            cmd.Parameters.AddWithValue("@UpdatedBy", updatedBy);

            await cmd.ExecuteNonQueryAsync();
        }

        // Disposition Methods
        public async Task<List<DispositionDto>> GetDispositionsAsync()
        {
            var dispositions = new List<DispositionDto>();
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT Id, Name, Description FROM dbo.Dispositions WHERE IsActive = 1 ORDER BY Name";

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var disposition = new DispositionDto
                {
                    Id = reader.GetInt32(0),
                    Name = reader.GetString(1),
                    Description = reader.IsDBNull(2) ? "" : reader.GetString(2)
                };

                dispositions.Add(disposition);
            }

            // Get sub-dispositions for each disposition
            foreach (var disposition in dispositions)
            {
                disposition.SubDispositions = await GetSubDispositionsAsync(disposition.Id);
            }

            return dispositions;
        }

        public async Task<List<SubDispositionDto>> GetSubDispositionsAsync(int dispositionId)
        {
            var subDispositions = new List<SubDispositionDto>();
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT Id, Name, Description FROM dbo.SubDispositions WHERE DispositionId = @DispositionId AND IsActive = 1 ORDER BY Name";
            cmd.Parameters.AddWithValue("@DispositionId", dispositionId);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                subDispositions.Add(new SubDispositionDto
                {
                    Id = reader.GetInt32(0),
                    Name = reader.GetString(1),
                    Description = reader.IsDBNull(2) ? "" : reader.GetString(2)
                });
            }

            return subDispositions;
        }
    }
}
