using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using EmailManagementAPI.DTOs;
using EmailManagementAPI.Services;
using System.Security.Claims;

namespace EmailManagementAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class TemplatesController : ControllerBase
    {
        private readonly DatabaseService _dbService;
        private readonly ILogger<TemplatesController> _logger;

        public TemplatesController(DatabaseService dbService, ILogger<TemplatesController> logger)
        {
            _dbService = dbService;
            _logger = logger;
        }

        // GET: api/Templates
        [HttpGet]
        public async Task<IActionResult> GetTemplates([FromQuery] bool activeOnly = false)
        {
            try
            {
                var templates = await _dbService.GetTemplatesAsync(activeOnly);
                return Ok(templates);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting templates");
                return StatusCode(500, "Error retrieving templates");
            }
        }

        // GET: api/Templates/active - Get only active templates
        [HttpGet("active")]
        public async Task<IActionResult> GetActiveTemplates()
        {
            try
            {
                var templates = await _dbService.GetTemplatesAsync(true);
                return Ok(templates);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting active templates");
                return StatusCode(500, "Error retrieving templates");
            }
        }

        // GET: api/Templates/5
        [HttpGet("{id}")]
        public async Task<IActionResult> GetTemplate(int id)
        {
            try
            {
                var template = await _dbService.GetTemplateByIdAsync(id);
                if (template == null)
                    return NotFound();
                return Ok(template);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting template {Id}", id);
                return StatusCode(500, "Error retrieving template");
            }
        }

        // POST: api/Templates (Manager only)
        [HttpPost]
        [Authorize(Roles = "Manager")]
        public async Task<IActionResult> CreateTemplate([FromBody] CreateTemplateRequest request)
        {
            try
            {
                var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
                var id = await _dbService.CreateTemplateAsync(request.Title, request.HtmlContent, userId);
                return Ok(new { Id = id, Message = "Template created successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating template");
                return StatusCode(500, "Error creating template");
            }
        }

        // PUT: api/Templates/5 (Manager only)
        [HttpPut("{id}")]
        [Authorize(Roles = "Manager")]
        public async Task<IActionResult> UpdateTemplate(int id, [FromBody] UpdateTemplateRequest request)
        {
            try
            {
                var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
                await _dbService.UpdateTemplateAsync(id, request.Title, request.HtmlContent, request.IsActive, userId);
                return Ok(new { Message = "Template updated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating template {Id}", id);
                return StatusCode(500, "Error updating template");
            }
        }

        // DELETE: api/Templates/5 (Manager only)
        [HttpDelete("{id}")]
        [Authorize(Roles = "Manager")]
        public async Task<IActionResult> DeleteTemplate(int id)
        {
            try
            {
                await _dbService.DeleteTemplateAsync(id);
                return Ok(new { Message = "Template deleted successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting template {Id}", id);
                return StatusCode(500, "Error deleting template");
            }
        }
    }
}
