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
    public class InteractionsController : ControllerBase
    {
        private readonly DatabaseService _databaseService;
        private readonly ILogger<InteractionsController> _logger;

        public InteractionsController(DatabaseService databaseService, ILogger<InteractionsController> logger)
        {
            _databaseService = databaseService;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> GetInteractions(
            [FromQuery] string? status = null,
            [FromQuery] int? emailConfigId = null,
            [FromQuery] DateTime? fromDate = null,
            [FromQuery] DateTime? toDate = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50)
        {
            try
            {
                var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
                var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");

                // Agents only see tickets assigned to them
                int? assignedToFilter = null;
                if (userRole == "Agent")
                {
                    assignedToFilter = userId;
                }

                var interactions = await _databaseService.GetInteractionsAsync(status, assignedToFilter, emailConfigId, fromDate, toDate, page, pageSize);
                return Ok(interactions);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving interactions");
                return StatusCode(500, new { message = "An error occurred while retrieving interactions" });
            }
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetInteractionById(string id)
        {
            try
            {
                var interaction = await _databaseService.GetInteractionByIdAsync(id);
                if (interaction == null)
                {
                    return NotFound(new { message = "Interaction not found" });
                }

                // Check if agent is trying to access unassigned ticket
                var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
                var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");

                if (userRole == "Agent" && interaction.AssignedToUserId != userId)
                {
                    return Forbid();
                }

                return Ok(interaction);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving interaction {Id}", id);
                return StatusCode(500, new { message = "An error occurred while retrieving the interaction" });
            }
        }

        [HttpPost("{id}/assign")]
        [Authorize(Roles = "Manager")]
        public async Task<IActionResult> AssignInteraction(string id, [FromBody] AssignTicketRequest request)
        {
            try
            {
                var username = User.FindFirst(ClaimTypes.Name)?.Value ?? "Unknown";
                
                await _databaseService.AssignInteractionAsync(id, request.AssignedToUserId, username);
                
                return Ok(new { message = "Interaction assigned successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error assigning interaction {Id}", id);
                return StatusCode(500, new { message = "An error occurred while assigning the interaction" });
            }
        }

        [HttpGet("{id}/emails")]
        public async Task<IActionResult> GetInteractionEmails(string id)
        {
            try
            {
                // Verify access
                var interaction = await _databaseService.GetInteractionByIdAsync(id);
                if (interaction == null)
                {
                    return NotFound(new { message = "Interaction not found" });
                }

                var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
                var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");

                if (userRole == "Agent" && interaction.AssignedToUserId != userId)
                {
                    return Forbid();
                }

                var emails = await _databaseService.GetEmailsByInteractionIdAsync(id);
                return Ok(emails);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving emails for interaction {Id}", id);
                return StatusCode(500, new { message = "An error occurred while retrieving emails" });
            }
        }

        [HttpGet("export")]
        [Authorize(Roles = "Manager")]
        public async Task<IActionResult> ExportInteractions([FromQuery] string? status = null)
        {
            try
            {
                var interactions = await _databaseService.GetInteractionsAsync(status, null, null, null, null, 1, 10000);
                
                // Generate CSV
                var csv = new System.Text.StringBuilder();
                csv.AppendLine("TicketId,Name,EmailId,Status,Subject,AssignedTo,CreatedAt,UpdatedAt,ResolvedAt");
                
                foreach (var interaction in interactions)
                {
                    csv.AppendLine($"\"{interaction.TicketId}\",\"{interaction.Name}\",\"{interaction.EmailId}\",\"{interaction.Status}\",\"{interaction.Subject}\",\"{interaction.AssignedToUserName}\",\"{interaction.CreatedAt:yyyy-MM-dd HH:mm:ss}\",\"{interaction.UpdatedAt:yyyy-MM-dd HH:mm:ss}\",\"{interaction.ResolvedAt:yyyy-MM-dd HH:mm:ss}\"");
                }

                var bytes = System.Text.Encoding.UTF8.GetBytes(csv.ToString());
                return File(bytes, "text/csv", $"interactions_export_{DateTime.UtcNow:yyyyMMddHHmmss}.csv");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error exporting interactions");
                return StatusCode(500, new { message = "An error occurred while exporting interactions" });
            }
        }
    }
}
