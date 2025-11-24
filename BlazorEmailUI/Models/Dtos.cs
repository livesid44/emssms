namespace BlazorEmailUI.Models
{
    public class LoginRequest
    {
        public string Username { get; set; } = "";
        public string Password { get; set; } = "";
    }

    public class LoginResponse
    {
        public string Token { get; set; } = "";
        public string Username { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Role { get; set; } = "";
        public string Email { get; set; } = "";
    }

    public class UserInfo
    {
        public string Username { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Role { get; set; } = "";
        public string Email { get; set; } = "";
        public string Token { get; set; } = "";
    }

    public class InteractionDto
    {
        public string Id { get; set; } = "";
        public string TicketId { get; set; } = "";
        public string Name { get; set; } = "";
        public string EmailId { get; set; } = "";
        public string Status { get; set; } = "";
        public string Subject { get; set; } = "";
        public int? AssignedToUserId { get; set; }
        public string? AssignedToUserName { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public DateTime? ResolvedAt { get; set; }
        public int EmailCount { get; set; }
    }

    public class EmailDto
    {
        public string Id { get; set; } = "";
        public string FromEmailId { get; set; } = "";
        public string ToEmailId { get; set; } = "";
        public string Subject { get; set; } = "";
        public string BodyHtml { get; set; } = "";
        public string BodyPlainText { get; set; } = "";
        public string Direction { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public List<AttachmentDto> Attachments { get; set; } = new();
    }

    public class AttachmentDto
    {
        public string Id { get; set; } = "";
        public string FileName { get; set; } = "";
        public long FileSize { get; set; }
        public string ContentType { get; set; } = "";
    }

    public class DispositionDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public List<SubDispositionDto> SubDispositions { get; set; } = new();
    }

    public class SubDispositionDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
    }

    public class AssignTicketRequest
    {
        public string InteractionId { get; set; } = "";
        public int AssignedToUserId { get; set; }
    }

    public class RecordActionRequest
    {
        public string InteractionId { get; set; } = "";
        public string ActionType { get; set; } = "";
        public int? DispositionId { get; set; }
        public int? SubDispositionId { get; set; }
        public string Remarks { get; set; } = "";
    }

    public class ReplyEmailRequest
    {
        public string InteractionId { get; set; } = "";
        public string ToEmailId { get; set; } = "";
        public string Subject { get; set; } = "";
        public string BodyHtml { get; set; } = "";
        public string BodyPlainText { get; set; } = "";
    }
}
