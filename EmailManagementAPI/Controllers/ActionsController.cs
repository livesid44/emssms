using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using EmailManagementAPI.DTOs;
using EmailManagementAPI.Services;
using MailGraphSqlite.Models;
using System.Security.Claims;

namespace EmailManagementAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class ActionsController : ControllerBase
    {
        private readonly DatabaseService _databaseService;
        private readonly ILogger<ActionsController> _logger;

        public ActionsController(DatabaseService databaseService, ILogger<ActionsController> logger)
        {
            _databaseService = databaseService;
            _logger = logger;
        }

        [HttpPost]
        public async Task<IActionResult> RecordAction([FromBody] RecordActionRequest request)
        {
            try
            {
                var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
                var username = User.FindFirst(ClaimTypes.Name)?.Value ?? "Unknown";
                var fullName = User.FindFirst("FullName")?.Value ?? username;

                var action = new ActionRecord
                {
                    Id = Guid.NewGuid().ToString(),
                    InteractionId = request.InteractionId,
                    ActionType = request.ActionType,
                    DispositionId = request.DispositionId,
                    SubDispositionId = request.SubDispositionId,
                    Remarks = request.Remarks,
                    ActionDateTime = DateTime.UtcNow,
                    PerformedByUserId = userId,
                    PerformedByName = fullName,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = username
                };

                await _databaseService.RecordActionAsync(action);

                return Ok(new { message = "Action recorded successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error recording action");
                return StatusCode(500, new { message = "An error occurred while recording the action" });
            }
        }

        [HttpPost("reply")]
        public async Task<IActionResult> ReplyEmail([FromBody] ReplyEmailRequest request)
        {
            try
            {
                var username = User.FindFirst(ClaimTypes.Name)?.Value ?? "Unknown";
                
                // Create outgoing email record
                var emailDump = new EmailDump
                {
                    Id = Guid.NewGuid().ToString(),
                    MessageId = Guid.NewGuid().ToString(),
                    FromEmailId = User.FindFirst(ClaimTypes.Email)?.Value ?? "",
                    ToEmailId = request.ToEmailId,
                    Subject = request.Subject,
                    BodyHtml = request.BodyHtml,
                    BodyPlainText = request.BodyPlainText,
                    Direction = "Outgoing",
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = username,
                    InteractionId = request.InteractionId,
                    IsActive = true
                };

                await _databaseService.SaveOutgoingEmailAsync(emailDump);

                // Record action
                var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
                var fullName = User.FindFirst("FullName")?.Value ?? username;

                var action = new ActionRecord
                {
                    Id = Guid.NewGuid().ToString(),
                    InteractionId = request.InteractionId,
                    ActionType = "Reply",
                    Remarks = $"Replied to {request.ToEmailId}",
                    ActionDateTime = DateTime.UtcNow,
                    PerformedByUserId = userId,
                    PerformedByName = fullName,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = username
                };

                await _databaseService.RecordActionAsync(action);

                return Ok(new { message = "Reply saved successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error replying to email");
                return StatusCode(500, new { message = "An error occurred while saving the reply" });
            }
        }

        [HttpGet("dispositions")]
        public async Task<IActionResult> GetDispositions()
        {
            try
            {
                var dispositions = await _databaseService.GetDispositionsAsync();
                return Ok(dispositions);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving dispositions");
                return StatusCode(500, new { message = "An error occurred while retrieving dispositions" });
            }
        }

        [HttpGet("interaction/{interactionId}")]
        public async Task<IActionResult> GetActionHistory(string interactionId)
        {
            try
            {
                var actions = await _databaseService.GetActionHistoryAsync(interactionId);
                return Ok(actions);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving action history for {InteractionId}", interactionId);
                return StatusCode(500, new { message = "An error occurred while retrieving action history" });
            }
        }
    }
}
