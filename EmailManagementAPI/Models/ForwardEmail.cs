namespace MailGraphSqlite.Models
{
    public class ForwardEmail
    {
        public int Id { get; set; }
        public string EmailAddress { get; set; } = "";
        public string Department { get; set; } = "";
        public string? Description { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? CreatedBy { get; set; }
        public string? UpdatedBy { get; set; }
    }
}
