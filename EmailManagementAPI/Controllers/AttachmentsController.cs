using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using EmailManagementAPI.Services;

namespace EmailManagementAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class AttachmentsController : ControllerBase
    {
        private readonly DatabaseService _db;
        private readonly ILogger<AttachmentsController> _logger;
        private readonly IConfiguration _configuration;

        public AttachmentsController(DatabaseService db, ILogger<AttachmentsController> logger, IConfiguration configuration)
        {
            _db = db;
            _logger = logger;
            _configuration = configuration;
        }

        [HttpGet("{id}/download")]
        public async Task<IActionResult> DownloadAttachment(string id)
        {
            try
            {
                var attachment = await _db.GetAttachmentByIdAsync(id);
                if (attachment == null)
                {
                    return NotFound(new { message = "Attachment not found" });
                }

                // Check if file exists
                if (!System.IO.File.Exists(attachment.FilePath))
                {
                    _logger.LogWarning("Attachment file not found on disk: {FilePath}", attachment.FilePath);
                    return NotFound(new { message = "Attachment file not found on disk" });
                }

                // Read the file
                var fileBytes = await System.IO.File.ReadAllBytesAsync(attachment.FilePath);
                
                // Return file with proper content type
                var contentType = attachment.ContentType ?? "application/octet-stream";
                return File(fileBytes, contentType, attachment.FileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error downloading attachment {AttachmentId}", id);
                return StatusCode(500, new { message = "Error downloading attachment" });
            }
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetAttachment(string id)
        {
            try
            {
                var attachment = await _db.GetAttachmentByIdAsync(id);
                if (attachment == null)
                {
                    return NotFound(new { message = "Attachment not found" });
                }
                return Ok(attachment);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting attachment {AttachmentId}", id);
                return StatusCode(500, new { message = "Error getting attachment details" });
            }
        }
    }
}
