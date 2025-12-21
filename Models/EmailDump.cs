using System;

namespace MailGraphSqlite.Models
{
    public class EmailDump
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string MessageId { get; set; } = "";
        public string InternetMessageId { get; set; } = "";
        public string ConversationId { get; set; } = ""; // For email threading
        public string FromEmailId { get; set; } = ""; // Email without name
        public string ToEmailId { get; set; } = ""; // Email without name
        public string CcEmailId { get; set; } = ""; // Email without name
        public string BccEmailId { get; set; } = ""; // Email without name
        public string Subject { get; set; } = "";
        public string BodyPlainText { get; set; } = "";
        public string BodyHtml { get; set; } = "";
        public bool IsActive { get; set; } = true;
        public string Direction { get; set; } = "Incoming"; // Incoming/Outgoing
        public DateTime CreatedAt { get; set; } // IST
        public string CreatedBy { get; set; } = "API";
        public DateTime? SentDateTimeUtc { get; set; }
        public DateTime? ReceivedDateTimeUtc { get; set; }
        public string? InteractionId { get; set; }
        public string RawJson { get; set; } = "";
        public int? EmailConfigId { get; set; } // The email config that fetched/will send this email
        public bool IsPendingSend { get; set; } = false; // For outgoing emails pending send
    }
}
