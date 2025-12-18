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
            cmd.CommandText = @"SELECT Id, Username, PasswordHash, Email, FullName, Role, IsActive, CreatedAt, LastLoginAt,
                               ISNULL(AuthType, 'Password') as AuthType, LdapDomain
                               FROM dbo.Users WHERE Username = @Username";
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
                    LastLoginAt = reader.IsDBNull(8) ? null : reader.GetDateTime(8),
                    AuthType = reader.IsDBNull(9) ? "Password" : reader.GetString(9),
                    LdapDomain = reader.IsDBNull(10) ? null : reader.GetString(10)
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
        public async Task<List<InteractionDto>> GetInteractionsAsync(string? status = null, int? assignedToUserId = null, int? emailConfigId = null, DateTime? fromDate = null, DateTime? toDate = null, int page = 1, int pageSize = 50)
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
            if (emailConfigId.HasValue && emailConfigId.Value > 0)
            {
                whereClauses.Add("i.EmailConfigId = @EmailConfigId");
                cmd.Parameters.AddWithValue("@EmailConfigId", emailConfigId.Value);
            }
            if (fromDate.HasValue)
            {
                whereClauses.Add("i.CreatedAt >= @FromDate");
                cmd.Parameters.AddWithValue("@FromDate", fromDate.Value.Date);
            }
            if (toDate.HasValue)
            {
                whereClauses.Add("i.CreatedAt < @ToDate");
                cmd.Parameters.AddWithValue("@ToDate", toDate.Value.Date.AddDays(1));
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
            cmd.CommandText = "SELECT Id, FileName, FileSize, ContentType, FilePath FROM dbo.Attachments WHERE EmailDumpId = @EmailDumpId";
            cmd.Parameters.AddWithValue("@EmailDumpId", emailDumpId);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                // Handle both INT and NVARCHAR Id types for compatibility
                var idValue = reader.GetValue(0);
                var idStr = idValue?.ToString() ?? "";
                
                attachments.Add(new AttachmentDto
                {
                    Id = idStr,
                    FileName = reader.GetString(1),
                    FileSize = reader.IsDBNull(2) ? 0 : reader.GetInt64(2),
                    ContentType = reader.IsDBNull(3) ? "" : reader.GetString(3),
                    FilePath = reader.IsDBNull(4) ? "" : reader.GetString(4)
                });
            }

            return attachments;
        }

        public async Task<AttachmentDto?> GetAttachmentByIdAsync(string attachmentId)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT Id, FileName, FileSize, ContentType, FilePath FROM dbo.Attachments WHERE Id = @AttachmentId";
            cmd.Parameters.AddWithValue("@AttachmentId", attachmentId);

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                // Handle both INT and NVARCHAR Id types for compatibility
                var idValue = reader.GetValue(0);
                var idStr = idValue?.ToString() ?? "";
                
                return new AttachmentDto
                {
                    Id = idStr,
                    FileName = reader.GetString(1),
                    FileSize = reader.IsDBNull(2) ? 0 : reader.GetInt64(2),
                    ContentType = reader.IsDBNull(3) ? "" : reader.GetString(3),
                    FilePath = reader.IsDBNull(4) ? "" : reader.GetString(4)
                };
            }

            return null;
        }

        public async Task SaveOutgoingEmailAsync(EmailDump email, bool isPendingSend = true)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                INSERT INTO dbo.EmailDump (Id, MessageId, FromEmailId, ToEmailId, Subject, BodyHtml, BodyPlainText, 
                    Direction, CreatedAt, CreatedBy, InteractionId, IsActive, IsPendingSend)
                VALUES (@Id, @MessageId, @FromEmailId, @ToEmailId, @Subject, @BodyHtml, @BodyPlainText, 
                    @Direction, @CreatedAt, @CreatedBy, @InteractionId, @IsActive, @IsPendingSend)";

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
            cmd.Parameters.AddWithValue("@IsPendingSend", isPendingSend ? 1 : 0);

            await cmd.ExecuteNonQueryAsync();
        }

        // Get the "From" email address for an interaction (the mailbox that received the original email)
        public async Task<string?> GetInteractionFromEmailAsync(string interactionId)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            
            // First, try to get the ToEmailId from the first incoming email of this interaction
            // This is the mailbox that received the customer's email
            cmd.CommandText = @"
                SELECT TOP 1 ToEmailId 
                FROM dbo.EmailDump 
                WHERE InteractionId = @InteractionId AND Direction = 'Incoming'
                ORDER BY CreatedAt ASC";
            cmd.Parameters.AddWithValue("@InteractionId", interactionId);
            
            var result = await cmd.ExecuteScalarAsync();
            if (result != null && result != DBNull.Value)
            {
                var toEmail = result.ToString();
                if (!string.IsNullOrEmpty(toEmail))
                {
                    // Extract first email if multiple
                    return toEmail.Split(';', ',')[0].Trim();
                }
            }
            
            return null;
        }

        // Get the first active email configuration's mailbox address
        public async Task<string?> GetFirstActiveEmailConfigAddressAsync()
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT TOP 1 MailboxUserPrincipalName 
                FROM dbo.EmailConfiguration 
                WHERE IsActive = 1
                ORDER BY Id";
            
            var result = await cmd.ExecuteScalarAsync();
            return result?.ToString();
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
            // If action is Close, update interaction status
            else if (action.ActionType == "Close")
            {
                await UpdateInteractionStatusAsync(action.InteractionId, "Closed", action.PerformedByName);
            }
            // If action is Junk, update interaction status to Junk
            else if (action.ActionType == "Junk")
            {
                await UpdateInteractionStatusAsync(action.InteractionId, "Junk", action.PerformedByName);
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

        // Action History Methods
        public async Task<List<ActionHistoryDto>> GetActionHistoryAsync(string interactionId)
        {
            var actions = new List<ActionHistoryDto>();
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT a.Id, a.InteractionId, a.ActionType, a.DispositionId, d.Name as DispositionName,
                       a.SubDispositionId, sd.Name as SubDispositionName, a.Remarks, a.ActionDateTime,
                       a.PerformedByUserId, a.PerformedByName
                FROM dbo.Actions a
                LEFT JOIN dbo.Dispositions d ON a.DispositionId = d.Id
                LEFT JOIN dbo.SubDispositions sd ON a.SubDispositionId = sd.Id
                WHERE a.InteractionId = @InteractionId
                ORDER BY a.ActionDateTime DESC";

            cmd.Parameters.AddWithValue("@InteractionId", interactionId);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                actions.Add(new ActionHistoryDto
                {
                    Id = reader.GetString(0),
                    InteractionId = reader.GetString(1),
                    ActionType = reader.GetString(2),
                    DispositionId = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                    DispositionName = reader.IsDBNull(4) ? null : reader.GetString(4),
                    SubDispositionId = reader.IsDBNull(5) ? null : reader.GetInt32(5),
                    SubDispositionName = reader.IsDBNull(6) ? null : reader.GetString(6),
                    Remarks = reader.IsDBNull(7) ? "" : reader.GetString(7),
                    ActionDateTime = reader.GetDateTime(8),
                    PerformedByUserId = reader.GetInt32(9),
                    PerformedByName = reader.GetString(10)
                });
            }

            return actions;
        }

        // Dashboard Methods
        public async Task<DashboardSummaryDto> GetDashboardSummaryAsync(int? agentId = null, DateTime? startDate = null, DateTime? endDate = null, int? emailConfigId = null)
        {
            var summary = new DashboardSummaryDto();
            
            // Get status counts
            summary.StatusCounts = await GetStatusCountsAsync(agentId, startDate, endDate, emailConfigId);
            
            foreach (var sc in summary.StatusCounts)
            {
                summary.TotalTickets += sc.Count;
                switch (sc.Status.ToLower())
                {
                    case "open": summary.OpenTickets = sc.Count; break;
                    case "assigned": summary.AssignedTickets = sc.Count; break;
                    case "resolved": summary.ResolvedTickets = sc.Count; break;
                    case "closed": summary.ClosedTickets = sc.Count; break;
                }
            }

            // Get trends
            summary.DailyTrend = await GetTrendDataAsync("day", agentId, startDate, endDate, emailConfigId);
            summary.WeeklyTrend = await GetTrendDataAsync("week", agentId, startDate, endDate, emailConfigId);
            summary.MonthlyTrend = await GetTrendDataAsync("month", agentId, startDate, endDate, emailConfigId);

            // Get agent performance (only for managers viewing all data)
            if (!agentId.HasValue)
            {
                summary.AgentPerformance = await GetAgentPerformanceAsync(startDate, endDate, emailConfigId);
            }

            // Get disposition stats
            summary.DispositionStats = await GetDispositionStatsAsync(agentId, startDate, endDate, emailConfigId);

            // Get email configurations
            summary.EmailConfigurations = await GetEmailConfigurationsAsync();

            return summary;
        }

        public async Task<List<StatusCountDto>> GetStatusCountsAsync(int? agentId = null, DateTime? startDate = null, DateTime? endDate = null, int? emailConfigId = null)
        {
            var counts = new List<StatusCountDto>();
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();

            var whereClauses = new List<string>();
            if (agentId.HasValue)
            {
                whereClauses.Add("AssignedToUserId = @AgentId");
                cmd.Parameters.AddWithValue("@AgentId", agentId.Value);
            }
            if (startDate.HasValue)
            {
                whereClauses.Add("CreatedAt >= @StartDate");
                cmd.Parameters.AddWithValue("@StartDate", startDate.Value);
            }
            if (endDate.HasValue)
            {
                whereClauses.Add("CreatedAt <= @EndDate");
                cmd.Parameters.AddWithValue("@EndDate", endDate.Value);
            }
            if (emailConfigId.HasValue)
            {
                whereClauses.Add("EmailConfigId = @EmailConfigId");
                cmd.Parameters.AddWithValue("@EmailConfigId", emailConfigId.Value);
            }

            var whereClause = whereClauses.Count > 0 ? "WHERE " + string.Join(" AND ", whereClauses) : "";

            cmd.CommandText = $@"
                SELECT Status, COUNT(*) as Count
                FROM dbo.Interactions
                {whereClause}
                GROUP BY Status
                ORDER BY Status";

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var status = reader.GetString(0);
                counts.Add(new StatusCountDto
                {
                    Status = status,
                    Count = reader.GetInt32(1),
                    Color = GetStatusColor(status)
                });
            }

            // Ensure all statuses are present
            var allStatuses = new[] { "Open", "Assigned", "Resolved", "Closed" };
            foreach (var status in allStatuses)
            {
                if (!counts.Any(c => c.Status.Equals(status, StringComparison.OrdinalIgnoreCase)))
                {
                    counts.Add(new StatusCountDto { Status = status, Count = 0, Color = GetStatusColor(status) });
                }
            }

            return counts.OrderBy(c => c.Status).ToList();
        }

        private string GetStatusColor(string status)
        {
            return status.ToLower() switch
            {
                "open" => "#dc3545",      // red
                "assigned" => "#ffc107",   // yellow
                "resolved" => "#28a745",   // green
                "closed" => "#6c757d",     // gray
                _ => "#17a2b8"             // teal
            };
        }

        public async Task<List<TrendDataDto>> GetTrendDataAsync(string period, int? agentId = null, DateTime? startDate = null, DateTime? endDate = null, int? emailConfigId = null)
        {
            var trends = new List<TrendDataDto>();
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();

            string dateFormat = period switch
            {
                "day" => "CONVERT(varchar(10), CreatedAt, 120)",
                "week" => "CONVERT(varchar(7), CreatedAt, 120) + '-W' + CAST(DATEPART(week, CreatedAt) as varchar)",
                "month" => "CONVERT(varchar(7), CreatedAt, 120)",
                _ => "CONVERT(varchar(10), CreatedAt, 120)"
            };

            var whereClauses = new List<string>();
            if (agentId.HasValue)
            {
                whereClauses.Add("AssignedToUserId = @AgentId");
                cmd.Parameters.AddWithValue("@AgentId", agentId.Value);
            }
            
            // Default date range based on period
            if (!startDate.HasValue)
            {
                startDate = period switch
                {
                    "day" => DateTime.UtcNow.AddDays(-30),
                    "week" => DateTime.UtcNow.AddDays(-90),
                    "month" => DateTime.UtcNow.AddYears(-1),
                    _ => DateTime.UtcNow.AddDays(-30)
                };
            }

            whereClauses.Add("CreatedAt >= @StartDate");
            cmd.Parameters.AddWithValue("@StartDate", startDate.Value);

            if (endDate.HasValue)
            {
                whereClauses.Add("CreatedAt <= @EndDate");
                cmd.Parameters.AddWithValue("@EndDate", endDate.Value);
            }
            if (emailConfigId.HasValue)
            {
                whereClauses.Add("EmailConfigId = @EmailConfigId");
                cmd.Parameters.AddWithValue("@EmailConfigId", emailConfigId.Value);
            }

            var whereClause = whereClauses.Count > 0 ? "WHERE " + string.Join(" AND ", whereClauses) : "";

            cmd.CommandText = $@"
                SELECT 
                    {dateFormat} as Period,
                    SUM(CASE WHEN Status = 'Open' THEN 1 ELSE 0 END) as OpenCount,
                    SUM(CASE WHEN Status = 'Assigned' THEN 1 ELSE 0 END) as AssignedCount,
                    SUM(CASE WHEN Status = 'Resolved' THEN 1 ELSE 0 END) as ResolvedCount,
                    SUM(CASE WHEN Status = 'Closed' THEN 1 ELSE 0 END) as ClosedCount,
                    COUNT(*) as Total
                FROM dbo.Interactions
                {whereClause}
                GROUP BY {dateFormat}
                ORDER BY {dateFormat}";

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                trends.Add(new TrendDataDto
                {
                    Period = reader.GetString(0),
                    Open = reader.GetInt32(1),
                    Assigned = reader.GetInt32(2),
                    Resolved = reader.GetInt32(3),
                    Closed = reader.GetInt32(4),
                    Total = reader.GetInt32(5)
                });
            }

            return trends;
        }

        public async Task<List<AgentPerformanceDto>> GetAgentPerformanceAsync(DateTime? startDate = null, DateTime? endDate = null, int? emailConfigId = null)
        {
            var performance = new List<AgentPerformanceDto>();
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();

            var whereClauses = new List<string> { "i.AssignedToUserId IS NOT NULL" };
            if (startDate.HasValue)
            {
                whereClauses.Add("i.CreatedAt >= @StartDate");
                cmd.Parameters.AddWithValue("@StartDate", startDate.Value);
            }
            if (endDate.HasValue)
            {
                whereClauses.Add("i.CreatedAt <= @EndDate");
                cmd.Parameters.AddWithValue("@EndDate", endDate.Value);
            }
            if (emailConfigId.HasValue)
            {
                whereClauses.Add("i.EmailConfigId = @EmailConfigId");
                cmd.Parameters.AddWithValue("@EmailConfigId", emailConfigId.Value);
            }

            var whereClause = "WHERE " + string.Join(" AND ", whereClauses);

            cmd.CommandText = $@"
                SELECT 
                    u.Id as AgentId,
                    u.FullName as AgentName,
                    COUNT(*) as TotalAssigned,
                    SUM(CASE WHEN i.Status = 'Open' THEN 1 ELSE 0 END) as OpenCount,
                    SUM(CASE WHEN i.Status = 'Resolved' THEN 1 ELSE 0 END) as ResolvedCount,
                    SUM(CASE WHEN i.Status = 'Closed' THEN 1 ELSE 0 END) as ClosedCount,
                    CAST(AVG(CAST(CASE WHEN i.ResolvedAt IS NOT NULL THEN DATEDIFF(hour, i.CreatedAt, i.ResolvedAt) ELSE NULL END AS FLOAT)) AS FLOAT) as AvgResolutionHours
                FROM dbo.Interactions i
                INNER JOIN dbo.Users u ON i.AssignedToUserId = u.Id
                {whereClause}
                GROUP BY u.Id, u.FullName
                ORDER BY TotalAssigned DESC";

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                performance.Add(new AgentPerformanceDto
                {
                    AgentId = reader.GetInt32(0),
                    AgentName = reader.GetString(1),
                    TotalAssigned = reader.GetInt32(2),
                    Open = reader.GetInt32(3),
                    Resolved = reader.GetInt32(4),
                    Closed = reader.GetInt32(5),
                    AvgResolutionTimeHours = reader.IsDBNull(6) ? 0 : reader.GetDouble(6)
                });
            }

            return performance;
        }

        public async Task<List<DispositionStatusDto>> GetDispositionStatsAsync(int? agentId = null, DateTime? startDate = null, DateTime? endDate = null, int? emailConfigId = null)
        {
            var stats = new List<DispositionStatusDto>();
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();

            var whereClauses = new List<string> { "a.DispositionId IS NOT NULL" };
            if (agentId.HasValue)
            {
                whereClauses.Add("i.AssignedToUserId = @AgentId");
                cmd.Parameters.AddWithValue("@AgentId", agentId.Value);
            }
            if (startDate.HasValue)
            {
                whereClauses.Add("i.CreatedAt >= @StartDate");
                cmd.Parameters.AddWithValue("@StartDate", startDate.Value);
            }
            if (endDate.HasValue)
            {
                whereClauses.Add("i.CreatedAt <= @EndDate");
                cmd.Parameters.AddWithValue("@EndDate", endDate.Value);
            }
            if (emailConfigId.HasValue)
            {
                whereClauses.Add("i.EmailConfigId = @EmailConfigId");
                cmd.Parameters.AddWithValue("@EmailConfigId", emailConfigId.Value);
            }

            var whereClause = "WHERE " + string.Join(" AND ", whereClauses);

            cmd.CommandText = $@"
                SELECT 
                    d.Name as DispositionName,
                    SUM(CASE WHEN i.Status = 'Open' THEN 1 ELSE 0 END) as OpenCount,
                    SUM(CASE WHEN i.Status = 'Assigned' THEN 1 ELSE 0 END) as AssignedCount,
                    SUM(CASE WHEN i.Status = 'Resolved' THEN 1 ELSE 0 END) as ResolvedCount,
                    SUM(CASE WHEN i.Status = 'Closed' THEN 1 ELSE 0 END) as ClosedCount,
                    COUNT(*) as Total
                FROM dbo.Actions a
                INNER JOIN dbo.Interactions i ON a.InteractionId = i.Id
                INNER JOIN dbo.Dispositions d ON a.DispositionId = d.Id
                {whereClause}
                GROUP BY d.Name
                ORDER BY Total DESC";

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                stats.Add(new DispositionStatusDto
                {
                    DispositionName = reader.GetString(0),
                    Open = reader.GetInt32(1),
                    Assigned = reader.GetInt32(2),
                    Resolved = reader.GetInt32(3),
                    Closed = reader.GetInt32(4),
                    Total = reader.GetInt32(5)
                });
            }

            return stats;
        }

        public async Task<List<EmailConfigDto>> GetEmailConfigurationsAsync()
        {
            var configs = new List<EmailConfigDto>();
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            // Use correct column names: EmailId and MailboxUserPrincipalName
            cmd.CommandText = "SELECT Id, MailboxUserPrincipalName, EmailId FROM dbo.EmailConfiguration WHERE IsActive = 1 ORDER BY MailboxUserPrincipalName";

            try
            {
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var mailbox = reader.IsDBNull(1) ? "" : reader.GetString(1);
                    var emailId = reader.IsDBNull(2) ? mailbox : reader.GetString(2);
                    
                    configs.Add(new EmailConfigDto
                    {
                        Id = reader.GetInt32(0),
                        EmailAddress = mailbox,
                        DisplayName = string.IsNullOrEmpty(emailId) ? mailbox : emailId
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching email configurations");
                // Table may not exist or have different schema, return empty list
            }

            return configs;
        }

        public async Task<List<User>> GetAgentsAsync()
        {
            var agents = new List<User>();
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT Id, Username, Email, FullName, Role, IsActive, CreatedAt, LastLoginAt FROM dbo.Users WHERE Role = 'Agent' AND IsActive = 1 ORDER BY FullName";

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                agents.Add(new User
                {
                    Id = reader.GetInt32(0),
                    Username = reader.GetString(1),
                    Email = reader.GetString(2),
                    FullName = reader.GetString(3),
                    Role = reader.GetString(4),
                    IsActive = reader.GetBoolean(5),
                    CreatedAt = reader.GetDateTime(6),
                    LastLoginAt = reader.IsDBNull(7) ? null : reader.GetDateTime(7)
                });
            }

            return agents;
        }

        // User Management Methods
        public async Task<List<UserDto>> GetAllUsersAsync(string? search = null)
        {
            var users = new List<UserDto>();
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            
            var whereClause = "";
            if (!string.IsNullOrEmpty(search))
            {
                whereClause = "WHERE Username LIKE @Search OR FullName LIKE @Search OR Email LIKE @Search";
                cmd.Parameters.AddWithValue("@Search", $"%{search}%");
            }

            cmd.CommandText = $@"
                SELECT Id, Username, Email, FullName, Role, IsActive, 
                       CreatedAt, LastLoginAt
                FROM dbo.Users
                {whereClause}
                ORDER BY FullName";

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                users.Add(new UserDto
                {
                    Id = reader.GetInt32(0),
                    Username = reader.GetString(1),
                    Email = reader.GetString(2),
                    FullName = reader.GetString(3),
                    Role = reader.GetString(4),
                    IsActive = reader.GetBoolean(5),
                    FailedLoginAttempts = 0, // Column not in database
                    IsLocked = false, // Column not in database
                    CreatedAt = reader.GetDateTime(6),
                    LastLoginAt = reader.IsDBNull(7) ? null : reader.GetDateTime(7)
                });
            }

            return users;
        }

        public async Task<UserDto?> GetUserByIdAsync(int userId)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT Id, Username, Email, FullName, Role, IsActive, 
                       CreatedAt, LastLoginAt
                FROM dbo.Users WHERE Id = @UserId";
            cmd.Parameters.AddWithValue("@UserId", userId);

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new UserDto
                {
                    Id = reader.GetInt32(0),
                    Username = reader.GetString(1),
                    Email = reader.GetString(2),
                    FullName = reader.GetString(3),
                    Role = reader.GetString(4),
                    IsActive = reader.GetBoolean(5),
                    FailedLoginAttempts = 0, // Column not in database
                    IsLocked = false, // Column not in database
                    CreatedAt = reader.GetDateTime(6),
                    LastLoginAt = reader.IsDBNull(7) ? null : reader.GetDateTime(7)
                };
            }

            return null;
        }

        public async Task<int> CreateUserAsync(CreateUserRequest request)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            
            // Hash the password using simple SHA256 (in production, use BCrypt or similar)
            var passwordHash = HashPassword(request.Password);
            
            cmd.CommandText = @"
                INSERT INTO dbo.Users (Username, PasswordHash, Email, FullName, Role, IsActive, CreatedAt)
                OUTPUT INSERTED.Id
                VALUES (@Username, @PasswordHash, @Email, @FullName, @Role, 1, @CreatedAt)";

            cmd.Parameters.AddWithValue("@Username", request.Username);
            cmd.Parameters.AddWithValue("@PasswordHash", passwordHash);
            cmd.Parameters.AddWithValue("@Email", request.Email);
            cmd.Parameters.AddWithValue("@FullName", request.FullName);
            cmd.Parameters.AddWithValue("@Role", request.Role);
            cmd.Parameters.AddWithValue("@CreatedAt", DateTime.UtcNow);

            var result = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(result);
        }

        public async Task UpdateUserAsync(int userId, UpdateUserRequest request)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();

            var setClauses = new List<string>();
            if (!string.IsNullOrEmpty(request.Email))
            {
                setClauses.Add("Email = @Email");
                cmd.Parameters.AddWithValue("@Email", request.Email);
            }
            if (!string.IsNullOrEmpty(request.FullName))
            {
                setClauses.Add("FullName = @FullName");
                cmd.Parameters.AddWithValue("@FullName", request.FullName);
            }
            if (!string.IsNullOrEmpty(request.Role))
            {
                setClauses.Add("Role = @Role");
                cmd.Parameters.AddWithValue("@Role", request.Role);
            }
            if (request.IsActive.HasValue)
            {
                setClauses.Add("IsActive = @IsActive");
                cmd.Parameters.AddWithValue("@IsActive", request.IsActive.Value);
            }

            if (setClauses.Count == 0) return;

            cmd.CommandText = $"UPDATE dbo.Users SET {string.Join(", ", setClauses)} WHERE Id = @UserId";
            cmd.Parameters.AddWithValue("@UserId", userId);

            await cmd.ExecuteNonQueryAsync();
        }

        public async Task ResetUserPasswordAsync(int userId, string newPassword)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            
            var passwordHash = HashPassword(newPassword);
            
            cmd.CommandText = @"
                UPDATE dbo.Users 
                SET PasswordHash = @PasswordHash
                WHERE Id = @UserId";

            cmd.Parameters.AddWithValue("@UserId", userId);
            cmd.Parameters.AddWithValue("@PasswordHash", passwordHash);

            await cmd.ExecuteNonQueryAsync();
        }

        public async Task UnlockUserAsync(int userId)
        {
            // FailedLoginAttempts column not in database - this is a no-op
            // If you add the column later, uncomment the code below:
            // using var conn = GetConnection();
            // using var cmd = conn.CreateCommand();
            // cmd.CommandText = "UPDATE dbo.Users SET FailedLoginAttempts = 0 WHERE Id = @UserId";
            // cmd.Parameters.AddWithValue("@UserId", userId);
            // await cmd.ExecuteNonQueryAsync();
            await Task.CompletedTask;
        }

        public async Task ToggleUserActiveAsync(int userId)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE dbo.Users SET IsActive = CASE WHEN IsActive = 1 THEN 0 ELSE 1 END WHERE Id = @UserId";
            cmd.Parameters.AddWithValue("@UserId", userId);
            await cmd.ExecuteNonQueryAsync();
        }

        private string HashPassword(string password)
        {
            using var sha256 = System.Security.Cryptography.SHA256.Create();
            var bytes = sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(password));
            return Convert.ToBase64String(bytes);
        }

        // Email Configuration Management Methods (uses existing EmailConfiguration table for Graph API)
        public async Task<List<EmailConfigFullDto>> GetAllEmailConfigurationsAsync()
        {
            var configs = new List<EmailConfigFullDto>();
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT Id, EmailId, TenantId, ClientId, ClientSecret, MailboxUserPrincipalName, 
                       IsActive, CreatedAt, CreatedBy, UpdatedAt, UpdatedBy
                FROM dbo.EmailConfiguration
                ORDER BY EmailId";

            try
            {
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    configs.Add(new EmailConfigFullDto
                    {
                        Id = reader.GetInt32(0),
                        EmailId = reader.IsDBNull(1) ? "" : reader.GetString(1),
                        TenantId = reader.IsDBNull(2) ? "" : reader.GetString(2),
                        ClientId = reader.IsDBNull(3) ? "" : reader.GetString(3),
                        ClientSecret = reader.IsDBNull(4) ? "" : "********", // Mask secret
                        MailboxUserPrincipalName = reader.IsDBNull(5) ? "" : reader.GetString(5),
                        IsActive = reader.GetBoolean(6),
                        CreatedAt = reader.GetDateTime(7),
                        CreatedBy = reader.IsDBNull(8) ? null : reader.GetString(8),
                        UpdatedAt = reader.IsDBNull(9) ? null : reader.GetDateTime(9),
                        UpdatedBy = reader.IsDBNull(10) ? null : reader.GetString(10)
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error reading EmailConfiguration table");
            }

            return configs;
        }

        public async Task<EmailConfigFullDto?> GetEmailConfigurationByIdAsync(int id)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT Id, EmailId, TenantId, ClientId, ClientSecret, MailboxUserPrincipalName, 
                       IsActive, CreatedAt, CreatedBy, UpdatedAt, UpdatedBy
                FROM dbo.EmailConfiguration
                WHERE Id = @Id";
            cmd.Parameters.AddWithValue("@Id", id);

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new EmailConfigFullDto
                {
                    Id = reader.GetInt32(0),
                    EmailId = reader.IsDBNull(1) ? "" : reader.GetString(1),
                    TenantId = reader.IsDBNull(2) ? "" : reader.GetString(2),
                    ClientId = reader.IsDBNull(3) ? "" : reader.GetString(3),
                    ClientSecret = reader.IsDBNull(4) ? "" : reader.GetString(4), // Full secret for editing
                    MailboxUserPrincipalName = reader.IsDBNull(5) ? "" : reader.GetString(5),
                    IsActive = reader.GetBoolean(6),
                    CreatedAt = reader.GetDateTime(7),
                    CreatedBy = reader.IsDBNull(8) ? null : reader.GetString(8),
                    UpdatedAt = reader.IsDBNull(9) ? null : reader.GetDateTime(9),
                    UpdatedBy = reader.IsDBNull(10) ? null : reader.GetString(10)
                };
            }

            return null;
        }

        public async Task<int> CreateEmailConfigurationAsync(CreateEmailConfigRequest request, string createdBy)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                INSERT INTO dbo.EmailConfiguration (EmailId, TenantId, ClientId, ClientSecret, MailboxUserPrincipalName, IsActive, CreatedAt, CreatedBy)
                OUTPUT INSERTED.Id
                VALUES (@EmailId, @TenantId, @ClientId, @ClientSecret, @MailboxUserPrincipalName, 1, @CreatedAt, @CreatedBy)";

            cmd.Parameters.AddWithValue("@EmailId", request.EmailId);
            cmd.Parameters.AddWithValue("@TenantId", request.TenantId);
            cmd.Parameters.AddWithValue("@ClientId", request.ClientId);
            cmd.Parameters.AddWithValue("@ClientSecret", request.ClientSecret);
            cmd.Parameters.AddWithValue("@MailboxUserPrincipalName", request.MailboxUserPrincipalName);
            cmd.Parameters.AddWithValue("@CreatedAt", DateTime.UtcNow);
            cmd.Parameters.AddWithValue("@CreatedBy", createdBy);

            var result = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(result);
        }

        public async Task UpdateEmailConfigurationAsync(int id, UpdateEmailConfigRequest request, string updatedBy)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();

            var setClauses = new List<string> { "UpdatedAt = @UpdatedAt", "UpdatedBy = @UpdatedBy" };
            cmd.Parameters.AddWithValue("@UpdatedAt", DateTime.UtcNow);
            cmd.Parameters.AddWithValue("@UpdatedBy", updatedBy);

            if (!string.IsNullOrEmpty(request.EmailId))
            {
                setClauses.Add("EmailId = @EmailId");
                cmd.Parameters.AddWithValue("@EmailId", request.EmailId);
            }
            if (!string.IsNullOrEmpty(request.TenantId))
            {
                setClauses.Add("TenantId = @TenantId");
                cmd.Parameters.AddWithValue("@TenantId", request.TenantId);
            }
            if (!string.IsNullOrEmpty(request.ClientId))
            {
                setClauses.Add("ClientId = @ClientId");
                cmd.Parameters.AddWithValue("@ClientId", request.ClientId);
            }
            if (!string.IsNullOrEmpty(request.ClientSecret))
            {
                setClauses.Add("ClientSecret = @ClientSecret");
                cmd.Parameters.AddWithValue("@ClientSecret", request.ClientSecret);
            }
            if (!string.IsNullOrEmpty(request.MailboxUserPrincipalName))
            {
                setClauses.Add("MailboxUserPrincipalName = @MailboxUserPrincipalName");
                cmd.Parameters.AddWithValue("@MailboxUserPrincipalName", request.MailboxUserPrincipalName);
            }
            if (request.IsActive.HasValue)
            {
                setClauses.Add("IsActive = @IsActive");
                cmd.Parameters.AddWithValue("@IsActive", request.IsActive.Value);
            }

            cmd.CommandText = $"UPDATE dbo.EmailConfiguration SET {string.Join(", ", setClauses)} WHERE Id = @Id";
            cmd.Parameters.AddWithValue("@Id", id);

            await cmd.ExecuteNonQueryAsync();
        }

        public async Task DeleteEmailConfigurationAsync(int id)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE dbo.EmailConfiguration SET IsActive = 0 WHERE Id = @Id";
            cmd.Parameters.AddWithValue("@Id", id);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task<List<int>> GetUserEmailAccessAsync(int userId)
        {
            var emailConfigIds = new List<int>();
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT EmailConfigId FROM dbo.UserEmailAccess WHERE UserId = @UserId";
            cmd.Parameters.AddWithValue("@UserId", userId);

            try
            {
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    emailConfigIds.Add(reader.GetInt32(0));
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "UserEmailAccess table may not exist");
            }

            return emailConfigIds;
        }

        public async Task UpdateUserEmailAccessAsync(int userId, List<int> emailConfigIds, string updatedBy)
        {
            using var conn = GetConnection();

            // Delete existing access
            using (var deleteCmd = conn.CreateCommand())
            {
                deleteCmd.CommandText = "DELETE FROM dbo.UserEmailAccess WHERE UserId = @UserId";
                deleteCmd.Parameters.AddWithValue("@UserId", userId);
                await deleteCmd.ExecuteNonQueryAsync();
            }

            // Insert new access
            foreach (var emailConfigId in emailConfigIds)
            {
                using var insertCmd = conn.CreateCommand();
                insertCmd.CommandText = @"
                    INSERT INTO dbo.UserEmailAccess (UserId, EmailConfigId, CreatedAt, CreatedBy)
                    VALUES (@UserId, @EmailConfigId, @CreatedAt, @CreatedBy)";
                insertCmd.Parameters.AddWithValue("@UserId", userId);
                insertCmd.Parameters.AddWithValue("@EmailConfigId", emailConfigId);
                insertCmd.Parameters.AddWithValue("@CreatedAt", DateTime.UtcNow);
                insertCmd.Parameters.AddWithValue("@CreatedBy", updatedBy);
                await insertCmd.ExecuteNonQueryAsync();
            }
        }

        // Get interactions filtered by email config for agents
        public async Task<List<InteractionDto>> GetInteractionsWithEmailFilterAsync(
            string? status = null, 
            int? assignedToUserId = null, 
            int? emailConfigId = null,
            List<int>? allowedEmailConfigIds = null,
            int page = 1, 
            int pageSize = 50)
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
            if (emailConfigId.HasValue)
            {
                whereClauses.Add("i.EmailConfigId = @EmailConfigId");
                cmd.Parameters.AddWithValue("@EmailConfigId", emailConfigId.Value);
            }
            if (allowedEmailConfigIds != null && allowedEmailConfigIds.Count > 0)
            {
                whereClauses.Add($"i.EmailConfigId IN ({string.Join(",", allowedEmailConfigIds)})");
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

        // ============================================================================
        // DISPOSITION METHODS
        // ============================================================================

        public async Task<List<DispositionDto>> GetDispositionsAsync(bool activeOnly = false)
        {
            var dispositions = new List<DispositionDto>();
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();

            var whereClause = activeOnly ? "WHERE IsActive = 1" : "";
            cmd.CommandText = $@"
                SELECT Id, Name, Description, IsActive 
                FROM dbo.Dispositions 
                {whereClause}
                ORDER BY Name";

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                dispositions.Add(new DispositionDto
                {
                    Id = reader.GetInt32(0),
                    Name = reader.GetString(1),
                    Description = reader.IsDBNull(2) ? "" : reader.GetString(2),
                    IsActive = reader.GetBoolean(3),
                    DisplayOrder = 0
                });
            }

            return dispositions;
        }

        public async Task<DispositionDto?> GetDispositionByIdAsync(int id)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT Id, Name, Description, IsActive FROM dbo.Dispositions WHERE Id = @Id";
            cmd.Parameters.AddWithValue("@Id", id);

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new DispositionDto
                {
                    Id = reader.GetInt32(0),
                    Name = reader.GetString(1),
                    Description = reader.IsDBNull(2) ? "" : reader.GetString(2),
                    IsActive = reader.GetBoolean(3),
                    DisplayOrder = 0
                };
            }
            return null;
        }

        public async Task<int> CreateDispositionAsync(DispositionDto dto)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                INSERT INTO dbo.Dispositions (Name, Description, IsActive, CreatedAt)
                OUTPUT INSERTED.Id
                VALUES (@Name, @Description, @IsActive, @CreatedAt)";
            cmd.Parameters.AddWithValue("@Name", dto.Name);
            cmd.Parameters.AddWithValue("@Description", dto.Description ?? "");
            cmd.Parameters.AddWithValue("@IsActive", dto.IsActive);
            cmd.Parameters.AddWithValue("@CreatedAt", DateTime.UtcNow);

            var id = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(id);
        }

        public async Task UpdateDispositionAsync(DispositionDto dto)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                UPDATE dbo.Dispositions 
                SET Name = @Name, Description = @Description, IsActive = @IsActive, 
                    UpdatedAt = @UpdatedAt
                WHERE Id = @Id";
            cmd.Parameters.AddWithValue("@Id", dto.Id);
            cmd.Parameters.AddWithValue("@Name", dto.Name);
            cmd.Parameters.AddWithValue("@Description", dto.Description ?? "");
            cmd.Parameters.AddWithValue("@IsActive", dto.IsActive);
            cmd.Parameters.AddWithValue("@UpdatedAt", DateTime.UtcNow);

            await cmd.ExecuteNonQueryAsync();
        }

        public async Task DeleteDispositionAsync(int id)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM dbo.Dispositions WHERE Id = @Id";
            cmd.Parameters.AddWithValue("@Id", id);
            await cmd.ExecuteNonQueryAsync();
        }

        // Sub-Dispositions
        public async Task<List<SubDispositionDto>> GetSubDispositionsAsync(int dispositionId, bool activeOnly = false)
        {
            var subDispositions = new List<SubDispositionDto>();
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();

            var whereClause = activeOnly ? "AND IsActive = 1" : "";
            cmd.CommandText = $@"
                SELECT Id, DispositionId, Name, Description, IsActive 
                FROM dbo.SubDispositions 
                WHERE DispositionId = @DispositionId {whereClause}
                ORDER BY Name";
            cmd.Parameters.AddWithValue("@DispositionId", dispositionId);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                subDispositions.Add(new SubDispositionDto
                {
                    Id = reader.GetInt32(0),
                    DispositionId = reader.GetInt32(1),
                    Name = reader.GetString(2),
                    Description = reader.IsDBNull(3) ? "" : reader.GetString(3),
                    IsActive = reader.GetBoolean(4),
                    DisplayOrder = 0
                });
            }

            return subDispositions;
        }

        public async Task<int> CreateSubDispositionAsync(SubDispositionDto dto)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                INSERT INTO dbo.SubDispositions (DispositionId, Name, Description, IsActive, CreatedAt)
                OUTPUT INSERTED.Id
                VALUES (@DispositionId, @Name, @Description, @IsActive, @CreatedAt)";
            cmd.Parameters.AddWithValue("@DispositionId", dto.DispositionId);
            cmd.Parameters.AddWithValue("@Name", dto.Name);
            cmd.Parameters.AddWithValue("@Description", dto.Description ?? "");
            cmd.Parameters.AddWithValue("@IsActive", dto.IsActive);
            cmd.Parameters.AddWithValue("@CreatedAt", DateTime.UtcNow);

            var id = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(id);
        }

        public async Task UpdateSubDispositionAsync(SubDispositionDto dto)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                UPDATE dbo.SubDispositions 
                SET Name = @Name, Description = @Description, IsActive = @IsActive, 
                    UpdatedAt = @UpdatedAt
                WHERE Id = @Id";
            cmd.Parameters.AddWithValue("@Id", dto.Id);
            cmd.Parameters.AddWithValue("@Name", dto.Name);
            cmd.Parameters.AddWithValue("@Description", dto.Description ?? "");
            cmd.Parameters.AddWithValue("@IsActive", dto.IsActive);
            cmd.Parameters.AddWithValue("@UpdatedAt", DateTime.UtcNow);

            await cmd.ExecuteNonQueryAsync();
        }

        public async Task DeleteSubDispositionAsync(int id)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM dbo.SubDispositions WHERE Id = @Id";
            cmd.Parameters.AddWithValue("@Id", id);
            await cmd.ExecuteNonQueryAsync();
        }

        // ============== TEMPLATES ==============

        public async Task<List<TemplateDto>> GetTemplatesAsync(bool activeOnly = false)
        {
            var templates = new List<TemplateDto>();
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();

            var whereClause = activeOnly ? "WHERE t.IsActive = 1" : "";
            cmd.CommandText = $@"
                SELECT t.Id, t.Title, t.HtmlContent, t.IsActive, t.CreatedAt, u.FullName
                FROM dbo.Templates t
                LEFT JOIN dbo.Users u ON t.CreatedBy = u.Id
                {whereClause}
                ORDER BY t.Title";

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                templates.Add(new TemplateDto
                {
                    Id = reader.GetInt32(0),
                    Title = reader.GetString(1),
                    HtmlContent = reader.GetString(2),
                    IsActive = reader.GetBoolean(3),
                    CreatedAt = reader.GetDateTime(4),
                    CreatedByName = reader.IsDBNull(5) ? null : reader.GetString(5)
                });
            }

            return templates;
        }

        public async Task<TemplateDto?> GetTemplateByIdAsync(int id)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT t.Id, t.Title, t.HtmlContent, t.IsActive, t.CreatedAt, u.FullName
                FROM dbo.Templates t
                LEFT JOIN dbo.Users u ON t.CreatedBy = u.Id
                WHERE t.Id = @Id";
            cmd.Parameters.AddWithValue("@Id", id);

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new TemplateDto
                {
                    Id = reader.GetInt32(0),
                    Title = reader.GetString(1),
                    HtmlContent = reader.GetString(2),
                    IsActive = reader.GetBoolean(3),
                    CreatedAt = reader.GetDateTime(4),
                    CreatedByName = reader.IsDBNull(5) ? null : reader.GetString(5)
                };
            }
            return null;
        }

        public async Task<int> CreateTemplateAsync(string title, string htmlContent, int createdBy)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                INSERT INTO dbo.Templates (Title, HtmlContent, IsActive, CreatedAt, CreatedBy)
                OUTPUT INSERTED.Id
                VALUES (@Title, @HtmlContent, 1, @CreatedAt, @CreatedBy)";
            cmd.Parameters.AddWithValue("@Title", title);
            cmd.Parameters.AddWithValue("@HtmlContent", htmlContent);
            cmd.Parameters.AddWithValue("@CreatedAt", GetIstTime());
            cmd.Parameters.AddWithValue("@CreatedBy", createdBy);

            var id = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(id);
        }

        public async Task UpdateTemplateAsync(int id, string? title, string? htmlContent, bool? isActive, int updatedBy)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            
            var setClauses = new List<string>();
            if (title != null) { setClauses.Add("Title = @Title"); cmd.Parameters.AddWithValue("@Title", title); }
            if (htmlContent != null) { setClauses.Add("HtmlContent = @HtmlContent"); cmd.Parameters.AddWithValue("@HtmlContent", htmlContent); }
            if (isActive.HasValue) { setClauses.Add("IsActive = @IsActive"); cmd.Parameters.AddWithValue("@IsActive", isActive.Value); }
            
            setClauses.Add("UpdatedAt = @UpdatedAt");
            setClauses.Add("UpdatedBy = @UpdatedBy");
            cmd.Parameters.AddWithValue("@UpdatedAt", GetIstTime());
            cmd.Parameters.AddWithValue("@UpdatedBy", updatedBy);
            cmd.Parameters.AddWithValue("@Id", id);

            cmd.CommandText = $"UPDATE dbo.Templates SET {string.Join(", ", setClauses)} WHERE Id = @Id";
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task DeleteTemplateAsync(int id)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM dbo.Templates WHERE Id = @Id";
            cmd.Parameters.AddWithValue("@Id", id);
            await cmd.ExecuteNonQueryAsync();
        }

        // ============== AGEING REPORTS ==============

        private DateTime GetIstTime()
        {
            return DateTime.UtcNow.AddHours(5).AddMinutes(30);
        }

        public async Task<AgeingReportDto> GetAgeingReportAsync(DateTime? startDate, DateTime? endDate, int? agentId)
        {
            var report = new AgeingReportDto();
            using var conn = GetConnection();

            // Get ticket ageing data
            using (var cmd = conn.CreateCommand())
            {
                var whereClauses = new List<string>();
                if (startDate.HasValue)
                {
                    whereClauses.Add("CreatedAt >= @StartDate");
                    cmd.Parameters.AddWithValue("@StartDate", startDate.Value.Date);
                }
                if (endDate.HasValue)
                {
                    whereClauses.Add("CreatedAt < @EndDate");
                    cmd.Parameters.AddWithValue("@EndDate", endDate.Value.Date.AddDays(1));
                }
                if (agentId.HasValue)
                {
                    whereClauses.Add("AssignedToUserId = @AgentId");
                    cmd.Parameters.AddWithValue("@AgentId", agentId.Value);
                }

                var whereClause = whereClauses.Count > 0 ? "WHERE " + string.Join(" AND ", whereClauses) : "";

                cmd.CommandText = $@"
                    SELECT TOP 500 TicketId, Status, CreatedAt, AssignedAt, ResolvedAt
                    FROM dbo.Interactions
                    {whereClause}
                    ORDER BY CreatedAt DESC";

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var createdAt = reader.GetDateTime(2);
                    var assignedAt = reader.IsDBNull(3) ? (DateTime?)null : reader.GetDateTime(3);
                    var resolvedAt = reader.IsDBNull(4) ? (DateTime?)null : reader.GetDateTime(4);

                    double? createdToAssigned = assignedAt.HasValue ? (assignedAt.Value - createdAt).TotalHours : null;
                    double? createdToResolved = resolvedAt.HasValue ? (resolvedAt.Value - createdAt).TotalHours : null;
                    double? assignedToResolved = (assignedAt.HasValue && resolvedAt.HasValue) ? (resolvedAt.Value - assignedAt.Value).TotalHours : null;

                    // Determine ageing status based on hours since creation
                    var hoursSinceCreation = (GetIstTime() - createdAt).TotalHours;
                    var ageingStatus = hoursSinceCreation < 24 ? "Green" : hoursSinceCreation < 48 ? "Yellow" : "Red";

                    report.TicketAgeing.Add(new TicketAgeingDto
                    {
                        TicketId = reader.GetString(0),
                        Status = reader.GetString(1),
                        CreatedAt = createdAt,
                        AssignedAt = assignedAt,
                        ResolvedAt = resolvedAt,
                        CreatedToAssignedHours = createdToAssigned,
                        CreatedToResolvedHours = createdToResolved,
                        AssignedToResolvedHours = assignedToResolved,
                        AgeingStatus = ageingStatus
                    });
                }
            }

            // Get agent ageing data
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
                    SELECT 
                        u.Id, u.FullName,
                        COUNT(i.Id) as TotalTickets,
                        AVG(CASE WHEN i.AssignedAt IS NOT NULL THEN DATEDIFF(HOUR, i.CreatedAt, i.AssignedAt) ELSE NULL END) as AvgCreatedToAssigned,
                        AVG(CASE WHEN i.ResolvedAt IS NOT NULL THEN DATEDIFF(HOUR, i.CreatedAt, i.ResolvedAt) ELSE NULL END) as AvgCreatedToResolved,
                        AVG(CASE WHEN i.AssignedAt IS NOT NULL AND i.ResolvedAt IS NOT NULL THEN DATEDIFF(HOUR, i.AssignedAt, i.ResolvedAt) ELSE NULL END) as AvgAssignedToResolved,
                        SUM(CASE WHEN i.Status IN ('Open', 'Assigned') THEN 1 ELSE 0 END) as OpenTickets,
                        SUM(CASE WHEN i.Status IN ('Resolved', 'Closed') THEN 1 ELSE 0 END) as ResolvedTickets
                    FROM dbo.Users u
                    LEFT JOIN dbo.Interactions i ON u.Id = i.AssignedToUserId
                    WHERE u.Role = 'Agent' AND u.IsActive = 1
                    GROUP BY u.Id, u.FullName
                    ORDER BY u.FullName";

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    report.AgentAgeing.Add(new AgentAgeingDto
                    {
                        AgentId = reader.GetInt32(0),
                        AgentName = reader.GetString(1),
                        TotalTickets = reader.GetInt32(2),
                        AvgCreatedToAssignedHours = reader.IsDBNull(3) ? 0 : reader.GetInt32(3),
                        AvgCreatedToResolvedHours = reader.IsDBNull(4) ? 0 : reader.GetInt32(4),
                        AvgAssignedToResolvedHours = reader.IsDBNull(5) ? 0 : reader.GetInt32(5),
                        OpenTickets = reader.GetInt32(6),
                        ResolvedTickets = reader.GetInt32(7)
                    });
                }
            }

            // Calculate summary
            if (report.TicketAgeing.Count > 0)
            {
                report.Summary.AvgCreatedToAssignedHours = report.TicketAgeing
                    .Where(t => t.CreatedToAssignedHours.HasValue)
                    .Select(t => t.CreatedToAssignedHours!.Value)
                    .DefaultIfEmpty(0)
                    .Average();

                report.Summary.AvgCreatedToResolvedHours = report.TicketAgeing
                    .Where(t => t.CreatedToResolvedHours.HasValue)
                    .Select(t => t.CreatedToResolvedHours!.Value)
                    .DefaultIfEmpty(0)
                    .Average();

                report.Summary.AvgAssignedToResolvedHours = report.TicketAgeing
                    .Where(t => t.AssignedToResolvedHours.HasValue)
                    .Select(t => t.AssignedToResolvedHours!.Value)
                    .DefaultIfEmpty(0)
                    .Average();

                report.Summary.GreenCount = report.TicketAgeing.Count(t => t.AgeingStatus == "Green");
                report.Summary.YellowCount = report.TicketAgeing.Count(t => t.AgeingStatus == "Yellow");
                report.Summary.RedCount = report.TicketAgeing.Count(t => t.AgeingStatus == "Red");
            }

            return report;
        }

        public async Task<List<InteractionLogDto>> GetInteractionLogsAsync(string interactionId)
        {
            var logs = new List<InteractionLogDto>();
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();

            cmd.CommandText = @"
                SELECT l.Id, l.InteractionId, l.Action, l.OldValue, l.NewValue, l.PerformedAt, u.FullName, l.Remarks
                FROM dbo.InteractionLogs l
                LEFT JOIN dbo.Users u ON l.PerformedBy = u.Id
                WHERE l.InteractionId = @InteractionId
                ORDER BY l.PerformedAt DESC";
            cmd.Parameters.AddWithValue("@InteractionId", interactionId);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                logs.Add(new InteractionLogDto
                {
                    Id = reader.GetInt32(0),
                    InteractionId = reader.GetString(1),
                    Action = reader.GetString(2),
                    OldValue = reader.IsDBNull(3) ? null : reader.GetString(3),
                    NewValue = reader.IsDBNull(4) ? null : reader.GetString(4),
                    PerformedAt = reader.GetDateTime(5),
                    PerformedByName = reader.IsDBNull(6) ? null : reader.GetString(6),
                    Remarks = reader.IsDBNull(7) ? null : reader.GetString(7)
                });
            }

            return logs;
        }

        public async Task LogInteractionChangeAsync(string interactionId, string action, string? oldValue, string? newValue, int? performedBy, string? remarks)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                INSERT INTO dbo.InteractionLogs (InteractionId, Action, OldValue, NewValue, PerformedBy, PerformedAt, Remarks)
                VALUES (@InteractionId, @Action, @OldValue, @NewValue, @PerformedBy, @PerformedAt, @Remarks)";
            cmd.Parameters.AddWithValue("@InteractionId", interactionId);
            cmd.Parameters.AddWithValue("@Action", action);
            cmd.Parameters.AddWithValue("@OldValue", (object?)oldValue ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@NewValue", (object?)newValue ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@PerformedBy", (object?)performedBy ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@PerformedAt", GetIstTime());
            cmd.Parameters.AddWithValue("@Remarks", (object?)remarks ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }

        // Get email config by ID
        public async Task<EmailConfigFullDto?> GetEmailConfigByIdAsync(int id)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT Id, EmailId, TenantId, ClientId, ClientSecret, MailboxUserPrincipalName, IsActive, CreatedAt, UpdatedAt, CreatedBy, UpdatedBy
                FROM dbo.EmailConfiguration WHERE Id = @Id";
            cmd.Parameters.AddWithValue("@Id", id);

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new EmailConfigFullDto
                {
                    Id = reader.GetInt32(0),
                    EmailId = reader.IsDBNull(1) ? "" : reader.GetString(1),
                    TenantId = reader.IsDBNull(2) ? "" : reader.GetString(2),
                    ClientId = reader.IsDBNull(3) ? "" : reader.GetString(3),
                    ClientSecret = reader.IsDBNull(4) ? "" : reader.GetString(4),
                    MailboxUserPrincipalName = reader.IsDBNull(5) ? "" : reader.GetString(5),
                    IsActive = reader.GetBoolean(6),
                    CreatedAt = reader.IsDBNull(7) ? DateTime.MinValue : reader.GetDateTime(7),
                    UpdatedAt = reader.IsDBNull(8) ? null : reader.GetDateTime(8),
                    CreatedBy = reader.IsDBNull(9) ? null : reader.GetString(9),
                    UpdatedBy = reader.IsDBNull(10) ? null : reader.GetString(10)
                };
            }
            return null;
        }

        // Save outgoing email with copied attachments
        public async Task SaveOutgoingEmailWithAttachmentsAsync(EmailDump email, string sourceEmailId, bool isPendingSend = true)
        {
            using var conn = GetConnection();
            
            // First, insert the email
            using var emailCmd = conn.CreateCommand();
            emailCmd.CommandText = @"
                INSERT INTO dbo.EmailDump (Id, MessageId, FromEmailId, ToEmailId, Subject, BodyHtml, BodyPlainText, 
                    Direction, CreatedAt, CreatedBy, InteractionId, IsActive, IsPendingSend)
                VALUES (@Id, @MessageId, @FromEmailId, @ToEmailId, @Subject, @BodyHtml, @BodyPlainText, 
                    @Direction, @CreatedAt, @CreatedBy, @InteractionId, @IsActive, @IsPendingSend)";

            emailCmd.Parameters.AddWithValue("@Id", email.Id);
            emailCmd.Parameters.AddWithValue("@MessageId", Guid.NewGuid().ToString());
            emailCmd.Parameters.AddWithValue("@FromEmailId", email.FromEmailId);
            emailCmd.Parameters.AddWithValue("@ToEmailId", email.ToEmailId);
            emailCmd.Parameters.AddWithValue("@Subject", email.Subject);
            emailCmd.Parameters.AddWithValue("@BodyHtml", email.BodyHtml);
            emailCmd.Parameters.AddWithValue("@BodyPlainText", email.BodyPlainText);
            emailCmd.Parameters.AddWithValue("@Direction", "Outgoing");
            emailCmd.Parameters.AddWithValue("@CreatedAt", DateTime.UtcNow);
            emailCmd.Parameters.AddWithValue("@CreatedBy", email.CreatedBy);
            emailCmd.Parameters.AddWithValue("@InteractionId", email.InteractionId ?? (object)DBNull.Value);
            emailCmd.Parameters.AddWithValue("@IsActive", true);
            emailCmd.Parameters.AddWithValue("@IsPendingSend", isPendingSend ? 1 : 0);

            await emailCmd.ExecuteNonQueryAsync();

            // Copy attachments from source email
            using var copyCmd = conn.CreateCommand();
            copyCmd.CommandText = @"
                INSERT INTO dbo.Attachments (Id, EmailDumpId, FileName, FileSize, ContentType, FilePath, CreatedAt)
                SELECT NEWID(), @NewEmailId, FileName, FileSize, ContentType, FilePath, GETUTCDATE()
                FROM dbo.Attachments WHERE EmailDumpId = @SourceEmailId";
            copyCmd.Parameters.AddWithValue("@NewEmailId", email.Id);
            copyCmd.Parameters.AddWithValue("@SourceEmailId", sourceEmailId);

            await copyCmd.ExecuteNonQueryAsync();
        }

        // Forward Email Master Data Methods
        public async Task<List<ForwardEmailDto>> GetAllForwardEmailsAsync()
        {
            var forwardEmails = new List<ForwardEmailDto>();
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"SELECT Id, EmailAddress, Department, Description, IsActive, CreatedAt, UpdatedAt, CreatedBy, UpdatedBy 
                                FROM dbo.ForwardEmails ORDER BY Department, EmailAddress";

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                forwardEmails.Add(new ForwardEmailDto
                {
                    Id = reader.GetInt32(0),
                    EmailAddress = reader.GetString(1),
                    Department = reader.GetString(2),
                    Description = reader.IsDBNull(3) ? null : reader.GetString(3),
                    IsActive = reader.GetBoolean(4),
                    CreatedAt = reader.GetDateTime(5),
                    UpdatedAt = reader.IsDBNull(6) ? null : reader.GetDateTime(6),
                    CreatedBy = reader.IsDBNull(7) ? null : reader.GetString(7),
                    UpdatedBy = reader.IsDBNull(8) ? null : reader.GetString(8)
                });
            }

            return forwardEmails;
        }

        public async Task<List<ForwardEmailDto>> GetActiveForwardEmailsAsync()
        {
            var forwardEmails = new List<ForwardEmailDto>();
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"SELECT Id, EmailAddress, Department, Description, IsActive, CreatedAt, UpdatedAt, CreatedBy, UpdatedBy 
                                FROM dbo.ForwardEmails WHERE IsActive = 1 ORDER BY Department, EmailAddress";

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                forwardEmails.Add(new ForwardEmailDto
                {
                    Id = reader.GetInt32(0),
                    EmailAddress = reader.GetString(1),
                    Department = reader.GetString(2),
                    Description = reader.IsDBNull(3) ? null : reader.GetString(3),
                    IsActive = reader.GetBoolean(4),
                    CreatedAt = reader.GetDateTime(5),
                    UpdatedAt = reader.IsDBNull(6) ? null : reader.GetDateTime(6),
                    CreatedBy = reader.IsDBNull(7) ? null : reader.GetString(7),
                    UpdatedBy = reader.IsDBNull(8) ? null : reader.GetString(8)
                });
            }

            return forwardEmails;
        }

        public async Task<ForwardEmailDto?> GetForwardEmailByIdAsync(int id)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"SELECT Id, EmailAddress, Department, Description, IsActive, CreatedAt, UpdatedAt, CreatedBy, UpdatedBy 
                                FROM dbo.ForwardEmails WHERE Id = @Id";
            cmd.Parameters.AddWithValue("@Id", id);

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new ForwardEmailDto
                {
                    Id = reader.GetInt32(0),
                    EmailAddress = reader.GetString(1),
                    Department = reader.GetString(2),
                    Description = reader.IsDBNull(3) ? null : reader.GetString(3),
                    IsActive = reader.GetBoolean(4),
                    CreatedAt = reader.GetDateTime(5),
                    UpdatedAt = reader.IsDBNull(6) ? null : reader.GetDateTime(6),
                    CreatedBy = reader.IsDBNull(7) ? null : reader.GetString(7),
                    UpdatedBy = reader.IsDBNull(8) ? null : reader.GetString(8)
                };
            }

            return null;
        }

        public async Task<int> CreateForwardEmailAsync(CreateForwardEmailRequest request, string createdBy)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"INSERT INTO dbo.ForwardEmails (EmailAddress, Department, Description, IsActive, CreatedAt, CreatedBy) 
                                OUTPUT INSERTED.Id
                                VALUES (@EmailAddress, @Department, @Description, 1, @CreatedAt, @CreatedBy)";

            cmd.Parameters.AddWithValue("@EmailAddress", request.EmailAddress);
            cmd.Parameters.AddWithValue("@Department", request.Department);
            cmd.Parameters.AddWithValue("@Description", request.Description ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@CreatedAt", DateTime.UtcNow);
            cmd.Parameters.AddWithValue("@CreatedBy", createdBy);

            return (int)await cmd.ExecuteScalarAsync();
        }

        public async Task UpdateForwardEmailAsync(int id, UpdateForwardEmailRequest request, string updatedBy)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();

            var updates = new List<string>();
            if (request.EmailAddress != null)
            {
                updates.Add("EmailAddress = @EmailAddress");
                cmd.Parameters.AddWithValue("@EmailAddress", request.EmailAddress);
            }
            if (request.Department != null)
            {
                updates.Add("Department = @Department");
                cmd.Parameters.AddWithValue("@Department", request.Department);
            }
            if (request.Description != null)
            {
                updates.Add("Description = @Description");
                cmd.Parameters.AddWithValue("@Description", request.Description);
            }
            if (request.IsActive.HasValue)
            {
                updates.Add("IsActive = @IsActive");
                cmd.Parameters.AddWithValue("@IsActive", request.IsActive.Value);
            }

            updates.Add("UpdatedAt = @UpdatedAt");
            updates.Add("UpdatedBy = @UpdatedBy");
            cmd.Parameters.AddWithValue("@UpdatedAt", DateTime.UtcNow);
            cmd.Parameters.AddWithValue("@UpdatedBy", updatedBy);

            cmd.CommandText = $"UPDATE dbo.ForwardEmails SET {string.Join(", ", updates)} WHERE Id = @Id";
            cmd.Parameters.AddWithValue("@Id", id);

            await cmd.ExecuteNonQueryAsync();
        }

        public async Task DeleteForwardEmailAsync(int id)
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM dbo.ForwardEmails WHERE Id = @Id";
            cmd.Parameters.AddWithValue("@Id", id);
            await cmd.ExecuteNonQueryAsync();
        }

        // Get ticket report with all required fields in IST timezone
        public async Task<TicketReportResponse> GetTicketReportAsync(DateTime? startDate, DateTime? endDate, 
            string? status, int? agentId, int? dispositionId, int? configId = null)
        {
            const int IST_OFFSET_MINUTES = 330; // IST is UTC+5:30
            var response = new TicketReportResponse();
            
            try
            {
                using var conn = GetConnection();
                using var cmd = conn.CreateCommand();
                
                // Build WHERE clause dynamically
                var whereClauses = new List<string>();
                
                if (startDate.HasValue)
                {
                    whereClauses.Add("i.CreatedAt >= @StartDate");
                    cmd.Parameters.AddWithValue("@StartDate", startDate.Value.ToUniversalTime());
                }
                
            if (endDate.HasValue)
            {
                whereClauses.Add("i.CreatedAt <= @EndDate");
                cmd.Parameters.AddWithValue("@EndDate", endDate.Value.ToUniversalTime());
            }
            
            if (!string.IsNullOrWhiteSpace(status))
            {
                whereClauses.Add("i.Status = @Status");
                cmd.Parameters.AddWithValue("@Status", status);
            }
            
            if (agentId.HasValue && agentId.Value > 0)
            {
                whereClauses.Add("i.AssignedToUserId = @AgentId");
                cmd.Parameters.AddWithValue("@AgentId", agentId.Value);
            }
            
            if (dispositionId.HasValue && dispositionId.Value > 0)
            {
                whereClauses.Add("resolver.DispositionId = @DispositionId");
                cmd.Parameters.AddWithValue("@DispositionId", dispositionId.Value);
            }
            
            if (configId.HasValue && configId.Value > 0)
            {
                whereClauses.Add("i.EmailConfigId = @ConfigId");
                cmd.Parameters.AddWithValue("@ConfigId", configId.Value);
            }
            
            var whereClause = whereClauses.Count > 0 ? "WHERE " + string.Join(" AND ", whereClauses) : "";
            
            // Main query - get all ticket details including user login and email config
            // Convert dates to IST (UTC+5:30) by adding 330 minutes
            cmd.CommandText = $@"
                SELECT 
                    i.Id,
                    i.TicketId,
                    i.Subject,
                    d.Name AS Disposition,
                    sd.Name AS SubDisposition,
                    DATEADD(MINUTE, {IST_OFFSET_MINUTES}, i.CreatedAt) AS CreatedOn_IST,
                    u.FullName AS AssignedToUser,
                    u.Username AS AssignedToUserLogin,
                    CASE WHEN i.AssignedAt IS NOT NULL THEN DATEADD(MINUTE, {IST_OFFSET_MINUTES}, i.AssignedAt) ELSE NULL END AS AssignedOn_IST,
                    CASE WHEN i.ResolvedAt IS NOT NULL THEN DATEADD(MINUTE, {IST_OFFSET_MINUTES}, i.ResolvedAt) ELSE NULL END AS ResolvedAt_IST,
                    resolver.PerformedByName AS ResolvedBy,
                    i.Status,
                    i.Name AS CustomerName,
                    i.EmailId AS CustomerEmail,
                    i.EmailConfigId,
                    ec.EmailId AS EmailConfigName
                FROM dbo.Interactions i
                LEFT JOIN dbo.Users u ON i.AssignedToUserId = u.Id
                LEFT JOIN dbo.EmailConfiguration ec ON i.EmailConfigId = ec.Id
                LEFT JOIN (
                    SELECT a.InteractionId, a.PerformedByName, a.DispositionId, a.SubDispositionId
                    FROM dbo.Actions a
                    WHERE a.ActionType = 'Resolve'
                    AND a.ActionDateTime = (
                        SELECT MAX(a2.ActionDateTime)
                        FROM dbo.Actions a2
                        WHERE a2.InteractionId = a.InteractionId
                        AND a2.ActionType = 'Resolve'
                    )
                ) resolver ON i.Id = resolver.InteractionId
                LEFT JOIN dbo.Dispositions d ON resolver.DispositionId = d.Id
                LEFT JOIN dbo.SubDispositions sd ON resolver.SubDispositionId = sd.Id
                {whereClause}
                ORDER BY i.CreatedAt DESC";
            
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var ticket = new TicketReportDto
                {
                    Id = reader.GetString(0), // Interaction ID
                    TicketId = reader.GetString(1),
                    Subject = reader.IsDBNull(2) ? "" : reader.GetString(2),
                    Disposition = reader.IsDBNull(3) ? null : reader.GetString(3),
                    SubDisposition = reader.IsDBNull(4) ? null : reader.GetString(4),
                    CreatedOn = reader.GetDateTime(5), // Already in IST
                    AssignedToUser = reader.IsDBNull(6) ? null : reader.GetString(6),
                    AssignedToUserLogin = reader.IsDBNull(7) ? null : reader.GetString(7),
                    AssignedOn = reader.IsDBNull(8) ? null : reader.GetDateTime(8), // Already in IST
                    ResolvedAt = reader.IsDBNull(9) ? null : reader.GetDateTime(9), // Already in IST
                    ResolvedBy = reader.IsDBNull(10) ? null : reader.GetString(10),
                    Status = reader.GetString(11),
                    CustomerName = reader.GetString(12),
                    CustomerEmail = reader.GetString(13),
                    EmailConfigId = reader.IsDBNull(14) ? null : reader.GetInt32(14),
                    EmailConfigName = reader.IsDBNull(15) ? null : reader.GetString(15)
                };
                response.Tickets.Add(ticket);
            }
            
            // Calculate summary counts
            response.TotalCount = response.Tickets.Count;
            response.OpenCount = response.Tickets.Count(t => t.Status == "Open");
            response.ClosedCount = response.Tickets.Count(t => t.Status == "Closed" || t.Status == "Resolved");
            response.InProgressCount = response.Tickets.Count(t => t.Status == "In Progress" || t.Status == "Assigned");
            
            _logger?.LogInformation("Ticket report query returned {Count} tickets", response.Tickets.Count);
            
            return response;
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Error in GetTicketReportAsync: {Message}", ex.Message);
                throw;
            }
        }
    }
}
