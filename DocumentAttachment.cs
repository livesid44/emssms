using System;

public class DocumentAttachment
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string FileName { get; set; } = "";
    public string FileType { get; set; } = ""; // BRD, SRS, Design, Other
    public string FilePath { get; set; } = ""; // Path to stored file
    public long FileSizeBytes { get; set; } = 0;
    public string ContentType { get; set; } = ""; // MIME type
    
    // Related entity
    public string EntityType { get; set; } = ""; // Task, Application, Server
    public string EntityId { get; set; } = "";
    
    public string Description { get; set; } = "";
    public DateTime UploadedDateUtc { get; set; } = DateTime.UtcNow;
    public string UploadedBy { get; set; } = "";
}
