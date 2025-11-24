using System;

namespace MailGraphSqlite.Models
{
    public class ActionRecord
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string InteractionId { get; set; } = "";
        public string ActionType { get; set; } = ""; // Forward/Resolve/Reply
        public int? DispositionId { get; set; }
        public int? SubDispositionId { get; set; }
        public string Remarks { get; set; } = "";
        public DateTime ActionDateTime { get; set; }
        public int PerformedByUserId { get; set; }
        public string PerformedByName { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public string CreatedBy { get; set; } = "API";
    }
}
