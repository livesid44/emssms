using System;

namespace MailGraphSqlite.Models
{
    public class User
    {
        public int Id { get; set; }
        public string Username { get; set; } = "";
        public string PasswordHash { get; set; } = "";
        public string Email { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Role { get; set; } = "Agent"; // Manager/Agent
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public string CreatedBy { get; set; } = "System";
        public DateTime? UpdatedAt { get; set; }
        public string? UpdatedBy { get; set; }
        public DateTime? LastLoginAt { get; set; }
        
        // Authentication type: "Password" or "LDAP"
        public string? AuthType { get; set; } = "Password";
        
        // LDAP domain for domain-based authentication (e.g., "xyz.com")
        public string? LdapDomain { get; set; }
    }
}
