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
                // Validate request
                if (string.IsNullOrWhiteSpace(request.ToEmailId))
                {
                    return BadRequest(new { message = "To email address is required" });
                }
                
                if (string.IsNullOrWhiteSpace(request.BodyHtml) && string.IsNullOrWhiteSpace(request.BodyPlainText))
                {
                    return BadRequest(new { message = "Email body cannot be empty" });
                }
                
                var username = User.FindFirst(ClaimTypes.Name)?.Value ?? "Unknown";
                
                _logger.LogInformation("Processing reply for interaction {InteractionId}, To: {To}, HTML length: {HtmlLen}, Plain text length: {PlainLen}", 
                    request.InteractionId, request.ToEmailId, request.BodyHtml?.Length ?? 0, request.BodyPlainText?.Length ?? 0);
                
                // Get the original emails to extract proper To/CC distribution
                var originalEmails = await _databaseService.GetEmailsByInteractionIdAsync(request.InteractionId);
                var firstIncomingEmail = originalEmails.FirstOrDefault(e => e.Direction == "Incoming");
                
                // Get the "From" email address from the interaction's EmailConfigId
                // This ensures we always reply from the correct mailbox that received the original email
                var fromEmailId = await _databaseService.GetInteractionFromEmailAsync(request.InteractionId);
                if (string.IsNullOrEmpty(fromEmailId))
                {
                    // CRITICAL: This should rarely happen - log as error
                    _logger.LogError("Failed to get From email for interaction {InteractionId}. EmailConfigId may be missing or invalid.", request.InteractionId);
                    
                    // Fallback: try to get from the first active email config (last resort to prevent failure)
                    fromEmailId = await _databaseService.GetFirstActiveEmailConfigAddressAsync();
                    
                    if (string.IsNullOrEmpty(fromEmailId))
                    {
                        return StatusCode(500, new { message = "Unable to determine From email address. No active email configurations found." });
                    }
                    
                    _logger.LogWarning("Using fallback email config for interaction {InteractionId}: {FromEmail}", request.InteractionId, fromEmailId);
                }
                
                // Determine proper To and CC recipients
                // Primary recipient (customer) should be in To, others in CC
                string toEmailId = request.ToEmailId; // This is the customer (FromEmailId from original)
                string ccEmailId = "";
                
                if (firstIncomingEmail != null)
                {
                    // Parse ToEmailId from original email (these were recipients of original email)
                    // Exclude the fromEmailId (our mailbox) and put others in CC
                    var originalRecipients = firstIncomingEmail.ToEmailId?
                        .Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(e => e.Trim())
                        .Where(e => !string.IsNullOrEmpty(e) && !e.Equals(fromEmailId, StringComparison.OrdinalIgnoreCase))
                        .ToList() ?? new List<string>();
                    
                    if (originalRecipients.Any())
                    {
                        ccEmailId = string.Join(";", originalRecipients);
                    }
                }
                
                // Ensure HTML content is safe - trim any excessive whitespace but preserve formatting
                var bodyHtml = request.BodyHtml?.Trim() ?? "";
                var bodyPlainText = request.BodyPlainText?.Trim() ?? "";
                
                // Create outgoing email record with IsPendingSend = true
                var emailDump = new EmailDump
                {
                    Id = Guid.NewGuid().ToString(),
                    MessageId = Guid.NewGuid().ToString(),
                    FromEmailId = fromEmailId ?? "",
                    ToEmailId = toEmailId,
                    CcEmailId = ccEmailId,
                    Subject = request.Subject ?? "Re: ",
                    BodyHtml = bodyHtml,
                    BodyPlainText = bodyPlainText,
                    Direction = "Outgoing",
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = username,
                    InteractionId = request.InteractionId,
                    IsActive = true
                };

                // Save with IsPendingSend = true so the sending service will pick it up
                await _databaseService.SaveOutgoingEmailAsync(emailDump, isPendingSend: true);
                
                _logger.LogInformation("Successfully saved outgoing email for interaction {InteractionId}", request.InteractionId);

                // Record action
                var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
                var fullName = User.FindFirst("FullName")?.Value ?? username;

                var action = new ActionRecord
                {
                    Id = Guid.NewGuid().ToString(),
                    InteractionId = request.InteractionId,
                    ActionType = "Reply",
                    Remarks = $"Reply queued to {request.ToEmailId} from {fromEmailId}",
                    ActionDateTime = DateTime.UtcNow,
                    PerformedByUserId = userId,
                    PerformedByName = fullName,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = username
                };

                await _databaseService.RecordActionAsync(action);

                return Ok(new { message = "Reply queued for sending", fromEmail = fromEmailId });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error replying to email for interaction {InteractionId}: {Message}", request.InteractionId, ex.Message);
                return StatusCode(500, new { message = $"An error occurred while saving the reply: {ex.Message}" });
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

        [HttpPost("forward")]
        public async Task<IActionResult> ForwardEmail([FromBody] ForwardEmailRequest request)
        {
            try
            {
                var username = User.FindFirst(ClaimTypes.Name)?.Value ?? "Unknown";
                var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
                var fullName = User.FindFirst("FullName")?.Value ?? username;

                // Get the forward-to email config
                var forwardToConfig = await _databaseService.GetEmailConfigByIdAsync(request.ForwardToEmailConfigId);
                if (forwardToConfig == null)
                {
                    return BadRequest(new { message = "Invalid forward email configuration" });
                }

                var forwardToEmail = !string.IsNullOrEmpty(forwardToConfig.EmailId) 
                    ? forwardToConfig.EmailId 
                    : forwardToConfig.MailboxUserPrincipalName;

                // Get the original emails from interaction
                var originalEmails = await _databaseService.GetEmailsByInteractionIdAsync(request.InteractionId);
                var firstEmail = originalEmails.FirstOrDefault(e => e.Direction == "Incoming");

                if (firstEmail == null)
                {
                    return BadRequest(new { message = "No incoming email to forward" });
                }

                // Get the "From" email address from the interaction's original email config
                var fromEmailId = await _databaseService.GetInteractionFromEmailAsync(request.InteractionId);
                if (string.IsNullOrEmpty(fromEmailId))
                {
                    fromEmailId = await _databaseService.GetFirstActiveEmailConfigAddressAsync();
                }

                // Create forwarded email record
                var forwardedEmail = new EmailDump
                {
                    Id = Guid.NewGuid().ToString(),
                    MessageId = Guid.NewGuid().ToString(),
                    FromEmailId = fromEmailId ?? "",
                    ToEmailId = forwardToEmail,
                    Subject = $"Fwd: {firstEmail.Subject}",
                    BodyHtml = $"<p><strong>---------- Forwarded message ----------</strong></p>" +
                               $"<p>From: {firstEmail.FromEmailId}<br/>" +
                               $"Date: {firstEmail.CreatedAt:MMMM dd, yyyy HH:mm}<br/>" +
                               $"Subject: {firstEmail.Subject}</p>" +
                               $"<hr/>{firstEmail.BodyHtml}",
                    BodyPlainText = $"---------- Forwarded message ----------\n" +
                                   $"From: {firstEmail.FromEmailId}\n" +
                                   $"Date: {firstEmail.CreatedAt:MMMM dd, yyyy HH:mm}\n" +
                                   $"Subject: {firstEmail.Subject}\n\n" +
                                   $"{firstEmail.BodyPlainText}",
                    Direction = "Outgoing",
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = username,
                    InteractionId = request.InteractionId,
                    IsActive = true
                };

                // Save with IsPendingSend = true and copy attachments
                await _databaseService.SaveOutgoingEmailWithAttachmentsAsync(forwardedEmail, firstEmail.Id, isPendingSend: true);

                // Record action
                var action = new ActionRecord
                {
                    Id = Guid.NewGuid().ToString(),
                    InteractionId = request.InteractionId,
                    ActionType = "Forward",
                    Remarks = $"Forwarded to {forwardToEmail}. {request.Remarks}".Trim(),
                    ActionDateTime = DateTime.UtcNow,
                    PerformedByUserId = userId,
                    PerformedByName = fullName,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = username
                };

                await _databaseService.RecordActionAsync(action);

                return Ok(new { message = "Email forwarded successfully", forwardedTo = forwardToEmail });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error forwarding email");
                return StatusCode(500, new { message = "An error occurred while forwarding the email" });
            }
        }

        [HttpPost("forward-master")]
        public async Task<IActionResult> ForwardEmailFromMaster([FromBody] ForwardEmailMasterRequest request)
        {
            try
            {
                var username = User.FindFirst(ClaimTypes.Name)?.Value ?? "Unknown";
                var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
                var fullName = User.FindFirst("FullName")?.Value ?? username;

                // Get the forward-to email from ForwardEmails master table
                var forwardToMaster = await _databaseService.GetForwardEmailByIdAsync(request.ForwardToEmailId);
                if (forwardToMaster == null)
                {
                    return BadRequest(new { message = "Invalid forward email" });
                }

                var forwardToEmail = forwardToMaster.EmailAddress;

                // Get the original emails from interaction
                var originalEmails = await _databaseService.GetEmailsByInteractionIdAsync(request.InteractionId);
                var firstEmail = originalEmails.FirstOrDefault(e => e.Direction == "Incoming");

                if (firstEmail == null)
                {
                    return BadRequest(new { message = "No incoming email to forward" });
                }

                // Get the "From" email address from the interaction's original email config
                var fromEmailId = await _databaseService.GetInteractionFromEmailAsync(request.InteractionId);
                if (string.IsNullOrEmpty(fromEmailId))
                {
                    fromEmailId = await _databaseService.GetFirstActiveEmailConfigAddressAsync();
                }

                // Create forwarded email record
                var forwardedEmail = new EmailDump
                {
                    Id = Guid.NewGuid().ToString(),
                    MessageId = Guid.NewGuid().ToString(),
                    FromEmailId = fromEmailId ?? "",
                    ToEmailId = forwardToEmail,
                    Subject = $"Fwd: {firstEmail.Subject}",
                    BodyHtml = $"<p><strong>---------- Forwarded message ----------</strong></p>" +
                               $"<p>From: {firstEmail.FromEmailId}<br/>" +
                               $"Date: {firstEmail.CreatedAt:MMMM dd, yyyy HH:mm}<br/>" +
                               $"Subject: {firstEmail.Subject}</p>" +
                               $"<hr/>{firstEmail.BodyHtml}",
                    BodyPlainText = $"---------- Forwarded message ----------\n" +
                                   $"From: {firstEmail.FromEmailId}\n" +
                                   $"Date: {firstEmail.CreatedAt:MMMM dd, yyyy HH:mm}\n" +
                                   $"Subject: {firstEmail.Subject}\n\n" +
                                   $"{firstEmail.BodyPlainText}",
                    Direction = "Outgoing",
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = username,
                    InteractionId = request.InteractionId,
                    IsActive = true
                };

                // Save with IsPendingSend = true and copy attachments
                await _databaseService.SaveOutgoingEmailWithAttachmentsAsync(forwardedEmail, firstEmail.Id, isPendingSend: true);

                // Record action
                var action = new ActionRecord
                {
                    Id = Guid.NewGuid().ToString(),
                    InteractionId = request.InteractionId,
                    ActionType = "Forward",
                    Remarks = $"Forwarded to {forwardToEmail} ({forwardToMaster.Department}). {request.Remarks}".Trim(),
                    ActionDateTime = DateTime.UtcNow,
                    PerformedByUserId = userId,
                    PerformedByName = fullName,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = username
                };

                await _databaseService.RecordActionAsync(action);

                return Ok(new { message = "Email forwarded successfully", forwardedTo = forwardToEmail, department = forwardToMaster.Department });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error forwarding email from master");
                return StatusCode(500, new { message = "An error occurred while forwarding the email" });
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
