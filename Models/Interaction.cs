using System;

namespace MailGraphSqlite.Models
{
    public class Interaction
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string TicketId { get; set; } = "";
        public string Name { get; set; } = "";
        public string EmailId { get; set; } = "";
        public string Status { get; set; } = "Open"; // Open/Assigned/Resolved
        public string Subject { get; set; } = "";
        public int? AssignedToUserId { get; set; }
        public int? EmailConfigId { get; set; } // For filtering by email configuration
        public DateTime CreatedAt { get; set; }
        public string CreatedBy { get; set; } = "System";
        public DateTime? UpdatedAt { get; set; }
        public string? UpdatedBy { get; set; }
        public DateTime? ResolvedAt { get; set; }
    }
}
