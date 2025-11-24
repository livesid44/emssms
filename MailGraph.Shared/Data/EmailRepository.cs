using System.Data;
using MailGraph.Shared.Models;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace MailGraph.Shared.Data;

public class EmailRepository : IEmailRepository, IDisposable
{
    private readonly string _connectionString;
    private readonly ILogger<EmailRepository>? _logger;

    public EmailRepository(string connectionString, ILogger<EmailRepository>? logger = null)
    {
        if (string.IsNullOrEmpty(connectionString))
            throw new ArgumentNullException(nameof(connectionString));
        _connectionString = connectionString;
        _logger = logger;
    }

    public async Task<IEnumerable<EmailRecord>> GetAllEmailsAsync(int page = 1, int pageSize = 50)
    {
        var emails = new List<EmailRecord>();
        var offset = (page - 1) * pageSize;

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        var sql = @"SELECT Id, MessageId, InternetMessageId, Subject, BodyHtml, BodyText, 
                    SentTo, SentFrom, Cc, Bcc, SentDateTimeUtc, ReceivedDateTimeUtc, RawJson
                    FROM dbo.Emails
                    ORDER BY ReceivedDateTimeUtc DESC
                    OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY";

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@Offset", offset);
        cmd.Parameters.AddWithValue("@PageSize", pageSize);

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            emails.Add(MapEmailRecord(reader));
        }

        _logger?.LogDebug("Retrieved {Count} emails for page {Page}", emails.Count, page);
        return emails;
    }

    public async Task<EmailRecord?> GetEmailByIdAsync(string id)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        var sql = @"SELECT Id, MessageId, InternetMessageId, Subject, BodyHtml, BodyText, 
                    SentTo, SentFrom, Cc, Bcc, SentDateTimeUtc, ReceivedDateTimeUtc, RawJson
                    FROM dbo.Emails
                    WHERE Id = @Id";

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@Id", id);

        await using var reader = await cmd.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            return MapEmailRecord(reader);
        }

        return null;
    }

    public async Task<int> GetEmailCountAsync()
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        var sql = "SELECT COUNT(*) FROM dbo.Emails";
        await using var cmd = new SqlCommand(sql, conn);
        
        var result = await cmd.ExecuteScalarAsync();
        return Convert.ToInt32(result);
    }

    public async Task<IEnumerable<EmailRecord>> SearchEmailsAsync(string searchTerm, int page = 1, int pageSize = 50)
    {
        var emails = new List<EmailRecord>();
        var offset = (page - 1) * pageSize;

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        var sql = @"SELECT Id, MessageId, InternetMessageId, Subject, BodyHtml, BodyText, 
                    SentTo, SentFrom, Cc, Bcc, SentDateTimeUtc, ReceivedDateTimeUtc, RawJson
                    FROM dbo.Emails
                    WHERE Subject LIKE @SearchTerm 
                       OR SentFrom LIKE @SearchTerm 
                       OR SentTo LIKE @SearchTerm
                       OR BodyText LIKE @SearchTerm
                    ORDER BY ReceivedDateTimeUtc DESC
                    OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY";

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@SearchTerm", $"%{searchTerm}%");
        cmd.Parameters.AddWithValue("@Offset", offset);
        cmd.Parameters.AddWithValue("@PageSize", pageSize);

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            emails.Add(MapEmailRecord(reader));
        }

        _logger?.LogDebug("Search found {Count} emails for term '{Term}'", emails.Count, searchTerm);
        return emails;
    }

    private static EmailRecord MapEmailRecord(SqlDataReader reader)
    {
        return new EmailRecord
        {
            Id = reader.GetString(reader.GetOrdinal("Id")),
            MessageId = reader.IsDBNull(reader.GetOrdinal("MessageId")) ? "" : reader.GetString(reader.GetOrdinal("MessageId")),
            InternetMessageId = reader.IsDBNull(reader.GetOrdinal("InternetMessageId")) ? "" : reader.GetString(reader.GetOrdinal("InternetMessageId")),
            Subject = reader.IsDBNull(reader.GetOrdinal("Subject")) ? "" : reader.GetString(reader.GetOrdinal("Subject")),
            BodyHtml = reader.IsDBNull(reader.GetOrdinal("BodyHtml")) ? "" : reader.GetString(reader.GetOrdinal("BodyHtml")),
            BodyText = reader.IsDBNull(reader.GetOrdinal("BodyText")) ? "" : reader.GetString(reader.GetOrdinal("BodyText")),
            SentTo = reader.IsDBNull(reader.GetOrdinal("SentTo")) ? "" : reader.GetString(reader.GetOrdinal("SentTo")),
            SentFrom = reader.IsDBNull(reader.GetOrdinal("SentFrom")) ? "" : reader.GetString(reader.GetOrdinal("SentFrom")),
            Cc = reader.IsDBNull(reader.GetOrdinal("Cc")) ? "" : reader.GetString(reader.GetOrdinal("Cc")),
            Bcc = reader.IsDBNull(reader.GetOrdinal("Bcc")) ? "" : reader.GetString(reader.GetOrdinal("Bcc")),
            SentDateTimeUtc = reader.IsDBNull(reader.GetOrdinal("SentDateTimeUtc")) ? null : reader.GetDateTime(reader.GetOrdinal("SentDateTimeUtc")),
            ReceivedDateTimeUtc = reader.IsDBNull(reader.GetOrdinal("ReceivedDateTimeUtc")) ? null : reader.GetDateTime(reader.GetOrdinal("ReceivedDateTimeUtc")),
            RawJson = reader.IsDBNull(reader.GetOrdinal("RawJson")) ? "" : reader.GetString(reader.GetOrdinal("RawJson"))
        };
    }

    public void Dispose()
    {
        // No persistent connection to dispose - connections are opened/closed per operation
    }
}
