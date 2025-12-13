using System;
using System.IO;
using Microsoft.Extensions.Logging;

public class DocumentManager
{
    private readonly Database _db;
    private readonly ILogger<DocumentManager> _logger;
    private readonly string _uploadDirectory;

    public DocumentManager(Database db, string uploadDirectory, ILogger<DocumentManager> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _uploadDirectory = uploadDirectory ?? throw new ArgumentNullException(nameof(uploadDirectory));

        // Ensure upload directory exists
        if (!Directory.Exists(_uploadDirectory))
        {
            Directory.CreateDirectory(_uploadDirectory);
            _logger.LogInformation("Created upload directory: {Directory}", _uploadDirectory);
        }
    }

    /// <summary>
    /// Uploads a document and associates it with an entity
    /// </summary>
    public DocumentAttachment UploadDocument(string filePath, string entityType, string entityId, string fileType = "Other", string uploadedBy = "System")
    {
        if (string.IsNullOrEmpty(filePath)) throw new ArgumentNullException(nameof(filePath));
        if (!File.Exists(filePath)) throw new FileNotFoundException("File not found", filePath);
        if (string.IsNullOrEmpty(entityType)) throw new ArgumentNullException(nameof(entityType));
        if (string.IsNullOrEmpty(entityId)) throw new ArgumentNullException(nameof(entityId));

        _logger.LogInformation("Uploading document: {FilePath}", filePath);

        var fileName = Path.GetFileName(filePath);
        var fileInfo = new FileInfo(filePath);
        var fileExtension = Path.GetExtension(filePath);
        
        // Generate unique file name to avoid conflicts
        var uniqueFileName = $"{Guid.NewGuid()}{fileExtension}";
        var destinationPath = Path.Combine(_uploadDirectory, uniqueFileName);

        // Copy file to upload directory
        File.Copy(filePath, destinationPath, overwrite: false);
        _logger.LogInformation("File copied to: {DestinationPath}", destinationPath);

        // Create document record
        var document = new DocumentAttachment
        {
            Id = Guid.NewGuid().ToString(),
            FileName = fileName,
            FileType = fileType,
            FilePath = destinationPath,
            FileSizeBytes = fileInfo.Length,
            ContentType = GetContentType(fileExtension),
            EntityType = entityType,
            EntityId = entityId,
            UploadedDateUtc = DateTime.UtcNow,
            UploadedBy = uploadedBy
        };

        _db.InsertDocumentAttachment(document);
        _logger.LogInformation("Document uploaded: {FileName} for {EntityType} {EntityId}", fileName, entityType, entityId);

        return document;
    }

    /// <summary>
    /// Gets MIME content type based on file extension
    /// </summary>
    private string GetContentType(string extension)
    {
        return extension.ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".doc" => "application/msword",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".xls" => "application/vnd.ms-excel",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            ".txt" => "text/plain",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".gif" => "image/gif",
            ".zip" => "application/zip",
            ".csv" => "text/csv",
            _ => "application/octet-stream"
        };
    }

    /// <summary>
    /// Creates a document attachment record for a BRD (Business Requirements Document)
    /// </summary>
    public DocumentAttachment UploadBRD(string filePath, string taskId, string uploadedBy = "System")
    {
        return UploadDocument(filePath, "Task", taskId, "BRD", uploadedBy);
    }

    /// <summary>
    /// Creates a document attachment record for technical documentation
    /// </summary>
    public DocumentAttachment UploadTechnicalDocument(string filePath, string applicationId, string uploadedBy = "System")
    {
        return UploadDocument(filePath, "Application", applicationId, "Design", uploadedBy);
    }
}
