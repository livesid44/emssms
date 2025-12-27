using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using EmailManagementAPI.Services;
using EmailManagementAPI.DTOs;

namespace EmailManagementAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class EmailConfigController : ControllerBase
    {
        private readonly DatabaseService _databaseService;
        private readonly ILogger<EmailConfigController> _logger;

        public EmailConfigController(DatabaseService databaseService, ILogger<EmailConfigController> logger)
        {
            _databaseService = databaseService;
            _logger = logger;
        }

        [HttpGet]
        public async Task<ActionResult<List<EmailConfigFullDto>>> GetEmailConfigs()
        {
            try
            {
                var configs = await _databaseService.GetAllEmailConfigurationsAsync();
                return Ok(configs);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting email configurations");
                return StatusCode(500, "Error retrieving email configurations");
            }
        }

        // Separate endpoint for simple list (used by dropdowns in Manage Users, etc.)
        [HttpGet("simple")]
        public async Task<ActionResult<List<EmailConfigDto>>> GetEmailConfigsSimple()
        {
            try
            {
                var fullConfigs = await _databaseService.GetAllEmailConfigurationsAsync();
                // Map to simpler DTO for dropdowns
                var configs = fullConfigs.Select(c => new EmailConfigDto
                {
                    Id = c.Id,
                    EmailAddress = c.EmailId ?? c.MailboxUserPrincipalName ?? "",
                    DisplayName = c.MailboxUserPrincipalName ?? c.EmailId ?? ""
                }).ToList();
                return Ok(configs);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting email configurations");
                return StatusCode(500, "Error retrieving email configurations");
            }
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<EmailConfigDto>> GetEmailConfig(int id)
        {
            try
            {
                var config = await _databaseService.GetEmailConfigurationByIdAsync(id);
                if (config == null)
                    return NotFound();
                return Ok(config);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting email configuration {Id}", id);
                return StatusCode(500, "Error retrieving email configuration");
            }
        }

        [HttpPost]
        [Authorize(Roles = "Manager")]
        public async Task<ActionResult<int>> CreateEmailConfig([FromBody] CreateEmailConfigRequest request)
        {
            try
            {
                var username = User.Identity?.Name ?? "System";
                var id = await _databaseService.CreateEmailConfigurationAsync(request, username);
                return Ok(id);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating email configuration");
                return StatusCode(500, "Error creating email configuration");
            }
        }

        [HttpPut("{id}")]
        [Authorize(Roles = "Manager")]
        public async Task<IActionResult> UpdateEmailConfig(int id, [FromBody] UpdateEmailConfigRequest request)
        {
            try
            {
                var username = User.Identity?.Name ?? "System";
                await _databaseService.UpdateEmailConfigurationAsync(id, request, username);
                return Ok();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating email configuration {Id}", id);
                return StatusCode(500, "Error updating email configuration");
            }
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = "Manager")]
        public async Task<IActionResult> DeleteEmailConfig(int id)
        {
            try
            {
                await _databaseService.DeleteEmailConfigurationAsync(id);
                return Ok();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting email configuration {Id}", id);
                return StatusCode(500, "Error deleting email configuration");
            }
        }

        [HttpGet("user/{userId}/access")]
        [Authorize(Roles = "Manager")]
        public async Task<ActionResult<List<int>>> GetUserEmailAccess(int userId)
        {
            try
            {
                var emailConfigIds = await _databaseService.GetUserEmailAccessAsync(userId);
                return Ok(emailConfigIds);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting user email access for user {UserId}", userId);
                return StatusCode(500, "Error retrieving user email access");
            }
        }

        [HttpPut("user/{userId}/access")]
        [Authorize(Roles = "Manager")]
        public async Task<IActionResult> UpdateUserEmailAccess(int userId, [FromBody] List<int> emailConfigIds)
        {
            try
            {
                var username = User.Identity?.Name ?? "System";
                await _databaseService.UpdateUserEmailAccessAsync(userId, emailConfigIds, username);
                return Ok();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating user email access for user {UserId}", userId);
                return StatusCode(500, "Error updating user email access");
            }
        }
    }
}
