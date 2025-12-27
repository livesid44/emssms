using System;

namespace MailGraphSqlite.Models
{
    public class Attachment
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string EmailDumpId { get; set; } = "";
        public string FileName { get; set; } = "";
        public string FilePath { get; set; } = "";
        public long FileSize { get; set; }
        public string ContentType { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public string CreatedBy { get; set; } = "API";
    }
}
