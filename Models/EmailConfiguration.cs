using System;

namespace MailGraphSqlite.Models
{
    public class EmailConfiguration
    {
        public int Id { get; set; }
        public string EmailId { get; set; } = "";
        public string TenantId { get; set; } = "";
        public string ClientId { get; set; } = "";
        public string ClientSecret { get; set; } = "";
        public string MailboxUserPrincipalName { get; set; } = "";
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public string CreatedBy { get; set; } = "System";
        public DateTime? UpdatedAt { get; set; }
        public string? UpdatedBy { get; set; }
    }
}
