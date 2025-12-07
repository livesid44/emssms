using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using CampaignManager.Data.Repositories;
using CampaignManager.Shared.Models;
using System.Security.Claims;

namespace CampaignManager.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class SettingsController : ControllerBase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<SettingsController> _logger;

    public SettingsController(IUnitOfWork unitOfWork, ILogger<SettingsController> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    private Guid GetCurrentProjectId()
    {
        if (Request.Headers.TryGetValue("X-Project-Id", out var headerProjectId) &&
            Guid.TryParse(headerProjectId.FirstOrDefault(), out var parsedHeaderId))
        {
            return parsedHeaderId;
        }

        var projectClaim = User.FindFirst("ProjectId")?.Value;
        return Guid.TryParse(projectClaim, out var projectId) ? projectId : Guid.Empty;
    }

    // GET: api/settings/templates
    [HttpGet("templates")]
    public async Task<ActionResult> GetTemplates()
    {
        try
        {
            var projectId = GetCurrentProjectId();
            Guid? projectIdNullable = projectId == Guid.Empty ? null : projectId;
            
            // Get all templates for this project or system-wide templates
            List<EmailTemplate> templates;
            if (projectIdNullable == null)
            {
                templates = (await _unitOfWork.Repository<EmailTemplate>()
                    .FindAsync(t => t.ProjectId == null)).ToList();
            }
            else
            {
                templates = (await _unitOfWork.Repository<EmailTemplate>()
                    .FindAsync(t => t.ProjectId == projectIdNullable || t.ProjectId == null)).ToList();
            }
            
            // Map to SystemTemplatesDto format for frontend compatibility
            var forgotPassword = templates.FirstOrDefault(t => t.TemplateType == "ForgotPassword");
            var welcome = templates.FirstOrDefault(t => t.TemplateType == "Welcome");
            var registration = templates.FirstOrDefault(t => t.TemplateType == "Registration");
            var onboarding = templates.FirstOrDefault(t => t.TemplateType == "Onboarding");
            
            var result = new SystemTemplatesDto
            {
                ForgotPasswordSubject = forgotPassword?.Subject ?? "",
                ForgotPasswordBody = forgotPassword?.Body ?? "",
                WelcomeSubject = welcome?.Subject ?? "",
                WelcomeBody = welcome?.Body ?? "",
                RegistrationSubject = registration?.Subject ?? "",
                RegistrationBody = registration?.Body ?? "",
                OnboardingSubject = onboarding?.Subject ?? "",
                OnboardingBody = onboarding?.Body ?? ""
            };
            
            // Return in ApiResponse format
            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting email templates");
            return StatusCode(500, new { success = false, message = "Error retrieving templates" });
        }
    }

    // GET: api/settings/templates/{id}
    [HttpGet("templates/{id}")]
    public async Task<ActionResult<EmailTemplate>> GetTemplate(Guid id)
    {
        try
        {
            var template = await _unitOfWork.Repository<EmailTemplate>().GetByIdAsync(id);
            if (template == null)
                return NotFound();

            return Ok(template);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting email template {Id}", id);
            return StatusCode(500, "Error retrieving template");
        }
    }

    // POST: api/settings/templates
    [HttpPost("templates")]
    public async Task<ActionResult> SaveSystemTemplates([FromBody] SystemTemplatesDto templates)
    {
        try
        {
            // For system templates (SuperAdmin), use null as ProjectId to indicate global templates
            var projectId = GetCurrentProjectId();
            Guid? projectIdNullable = projectId == Guid.Empty ? null : projectId;

            // Save or update each template type
            await SaveOrUpdateTemplate(projectIdNullable, "ForgotPassword", templates.ForgotPasswordSubject, templates.ForgotPasswordBody);
            await SaveOrUpdateTemplate(projectIdNullable, "Welcome", templates.WelcomeSubject, templates.WelcomeBody);
            await SaveOrUpdateTemplate(projectIdNullable, "Registration", templates.RegistrationSubject, templates.RegistrationBody);
            await SaveOrUpdateTemplate(projectIdNullable, "Onboarding", templates.OnboardingSubject, templates.OnboardingBody);

            await _unitOfWork.SaveChangesAsync();

            return Ok(new { success = true, message = "Templates saved successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving email templates. Inner: {InnerException}", ex.InnerException?.Message ?? "None");
            var fullMessage = ex.InnerException != null 
                ? $"{ex.Message} Inner: {ex.InnerException.Message}" 
                : ex.Message;
            return StatusCode(500, $"Error saving templates: {fullMessage}");
        }
    }

    private async Task SaveOrUpdateTemplate(Guid? projectId, string templateType, string? subject, string? body)
    {
        if (string.IsNullOrEmpty(subject) && string.IsNullOrEmpty(body))
            return;

        // Handle null comparison properly - need to check both cases
        EmailTemplate? existing;
        if (projectId == null)
        {
            existing = await _unitOfWork.Repository<EmailTemplate>()
                .FirstOrDefaultAsync(t => t.ProjectId == null && t.TemplateType == templateType);
        }
        else
        {
            existing = await _unitOfWork.Repository<EmailTemplate>()
                .FirstOrDefaultAsync(t => t.ProjectId == projectId && t.TemplateType == templateType);
        }

        if (existing != null)
        {
            existing.Subject = subject ?? existing.Subject;
            existing.Body = body ?? existing.Body;
            existing.UpdatedAt = DateTime.UtcNow;
            _unitOfWork.Repository<EmailTemplate>().Update(existing);
        }
        else
        {
            var template = new EmailTemplate
            {
                Id = Guid.NewGuid(),
                ProjectId = projectId,
                CampaignId = null, // Explicitly set for system templates
                Name = templateType,
                TemplateType = templateType,
                Subject = subject ?? "",
                Body = body ?? "",
                IsActive = true,
                IsDefault = false,
                CreatedAt = DateTime.UtcNow
            };
            await _unitOfWork.Repository<EmailTemplate>().AddAsync(template);
        }
    }

    // POST: api/settings/templates/single (for creating single template)
    [HttpPost("templates/single")]
    public async Task<ActionResult<EmailTemplate>> CreateTemplate([FromBody] EmailTemplate template)
    {
        try
        {
            if (template.Id == Guid.Empty)
                template.Id = Guid.NewGuid();
            
            template.ProjectId = GetCurrentProjectId();
            template.CreatedAt = DateTime.UtcNow;

            await _unitOfWork.Repository<EmailTemplate>().AddAsync(template);
            await _unitOfWork.SaveChangesAsync();

            return CreatedAtAction(nameof(GetTemplate), new { id = template.Id }, template);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating email template");
            return StatusCode(500, "Error creating template");
        }
    }

    // PUT: api/settings/templates/{id}
    [HttpPut("templates/{id}")]
    public async Task<ActionResult<EmailTemplate>> UpdateTemplate(Guid id, [FromBody] EmailTemplate template)
    {
        try
        {
            var existing = await _unitOfWork.Repository<EmailTemplate>().GetByIdAsync(id);
            if (existing == null)
                return NotFound();

            existing.Name = template.Name;
            existing.Subject = template.Subject;
            existing.Body = template.Body;
            existing.IsActive = template.IsActive;

            _unitOfWork.Repository<EmailTemplate>().Update(existing);
            await _unitOfWork.SaveChangesAsync();

            return Ok(existing);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating email template {Id}", id);
            return StatusCode(500, "Error updating template");
        }
    }

    // DELETE: api/settings/templates/{id}
    [HttpDelete("templates/{id}")]
    public async Task<ActionResult> DeleteTemplate(Guid id)
    {
        try
        {
            var template = await _unitOfWork.Repository<EmailTemplate>().GetByIdAsync(id);
            if (template == null)
                return NotFound();

            _unitOfWork.Repository<EmailTemplate>().Remove(template);
            await _unitOfWork.SaveChangesAsync();

            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting email template {Id}", id);
            return StatusCode(500, "Error deleting template");
        }
    }

    // GET: api/settings/smtp
    [HttpGet("smtp")]
    public async Task<ActionResult<SmtpSettings>> GetSmtpSettings()
    {
        try
        {
            var projectId = GetCurrentProjectId();
            var settings = await _unitOfWork.Repository<SmtpSettings>().FirstOrDefaultAsync(s => s.ProjectId == projectId);
            return Ok(settings ?? new SmtpSettings { ProjectId = projectId });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting SMTP settings");
            return StatusCode(500, "Error retrieving SMTP settings");
        }
    }

    // POST: api/settings/smtp
    [HttpPost("smtp")]
    public async Task<ActionResult<SmtpSettings>> SaveSmtpSettings([FromBody] SmtpSettings settings)
    {
        try
        {
            var projectId = GetCurrentProjectId();
            var existing = await _unitOfWork.Repository<SmtpSettings>().FirstOrDefaultAsync(s => s.ProjectId == projectId);

            if (existing == null)
            {
                settings.Id = Guid.NewGuid();
                settings.ProjectId = projectId;
                settings.CreatedAt = DateTime.UtcNow;
                await _unitOfWork.Repository<SmtpSettings>().AddAsync(settings);
            }
            else
            {
                existing.Host = settings.Host;
                existing.Port = settings.Port;
                existing.Username = settings.Username;
                existing.Password = settings.Password;
                existing.EnableSsl = settings.EnableSsl;
                existing.FromEmail = settings.FromEmail;
                existing.FromName = settings.FromName;
                existing.UpdatedAt = DateTime.UtcNow;
                _unitOfWork.Repository<SmtpSettings>().Update(existing);
            }

            await _unitOfWork.SaveChangesAsync();
            return Ok(existing ?? settings);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving SMTP settings");
            return StatusCode(500, "Error saving SMTP settings");
        }
    }

    // GET: api/settings/saved-reports
    [HttpGet("saved-reports")]
    public async Task<ActionResult<IEnumerable<SavedReport>>> GetSavedReports()
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var userGuid))
                return BadRequest("Invalid user");

            var reports = await _unitOfWork.Repository<SavedReport>().FindAsync(r => r.UserId == userGuid);
            return Ok(reports);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting saved reports");
            return StatusCode(500, "Error retrieving saved reports");
        }
    }

    // POST: api/settings/saved-reports
    [HttpPost("saved-reports")]
    public async Task<ActionResult<SavedReport>> SaveReport([FromBody] SavedReport report)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var userGuid))
                return BadRequest("Invalid user");

            report.Id = Guid.NewGuid();
            report.UserId = userGuid;
            report.ProjectId = GetCurrentProjectId();
            report.CreatedAt = DateTime.UtcNow;

            await _unitOfWork.Repository<SavedReport>().AddAsync(report);
            await _unitOfWork.SaveChangesAsync();

            return CreatedAtAction(nameof(GetSavedReports), new { id = report.Id }, report);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving report");
            return StatusCode(500, "Error saving report");
        }
    }

    // DELETE: api/settings/saved-reports/{id}
    [HttpDelete("saved-reports/{id}")]
    public async Task<ActionResult> DeleteSavedReport(Guid id)
    {
        try
        {
            var report = await _unitOfWork.Repository<SavedReport>().GetByIdAsync(id);
            if (report == null)
                return NotFound();

            _unitOfWork.Repository<SavedReport>().Remove(report);
            await _unitOfWork.SaveChangesAsync();

            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting saved report {Id}", id);
            return StatusCode(500, "Error deleting report");
        }
    }

    // GET: api/settings/platform
    [HttpGet("platform")]
    [Authorize(Roles = "SuperAdmin")]
    public async Task<ActionResult> GetPlatformSettings()
    {
        try
        {
            var settings = await _unitOfWork.Repository<PlatformSetting>().GetAllAsync();
            var result = new PlatformSettingsDto();
            
            foreach (var setting in settings)
            {
                switch (setting.Key)
                {
                    case "SendGrid":
                        if (!string.IsNullOrEmpty(setting.Value))
                        {
                            var sg = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(setting.Value);
                            result.SendGridApiKey = sg.TryGetProperty("ApiKey", out var k) ? k.GetString() : null;
                            result.SendGridFromEmail = sg.TryGetProperty("FromEmail", out var e) ? e.GetString() : null;
                            result.SendGridFromName = sg.TryGetProperty("FromName", out var n) ? n.GetString() : null;
                        }
                        break;
                    case "Security":
                        if (!string.IsNullOrEmpty(setting.Value))
                        {
                            var sec = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(setting.Value);
                            result.Enforce2FAGlobally = sec.TryGetProperty("Enforce2FA", out var f) && f.GetBoolean();
                            result.SessionTimeoutMinutes = sec.TryGetProperty("SessionTimeout", out var t) ? t.GetInt32() : 60;
                            result.PasswordExpiryDays = sec.TryGetProperty("PasswordExpiry", out var p) ? p.GetInt32() : 90;
                        }
                        break;
                    case "OpenAI":
                        if (!string.IsNullOrEmpty(setting.Value))
                        {
                            var ai = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(setting.Value);
                            result.OpenAIApiKey = ai.TryGetProperty("ApiKey", out var a) ? a.GetString() : null;
                            result.OpenAIModel = ai.TryGetProperty("Model", out var m) ? m.GetString() : "gpt-3.5-turbo";
                        }
                        break;
                }
            }
            
            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting platform settings");
            return StatusCode(500, new { success = false, message = "Error retrieving platform settings" });
        }
    }

    // POST: api/settings/ai
    [HttpPost("ai")]
    [Authorize(Roles = "SuperAdmin")]
    public async Task<ActionResult> SaveAISettings([FromBody] AISettingsDto settings)
    {
        try
        {
            var existing = await _unitOfWork.Repository<PlatformSetting>().FirstOrDefaultAsync(s => s.Key == "OpenAI");
            var value = System.Text.Json.JsonSerializer.Serialize(new { ApiKey = settings.OpenAIApiKey, Model = settings.OpenAIModel });
            
            if (existing == null)
            {
                await _unitOfWork.Repository<PlatformSetting>().AddAsync(new PlatformSetting
                {
                    Id = Guid.NewGuid(),
                    Key = "OpenAI",
                    Value = value,
                    Description = "OpenAI API Configuration",
                    CreatedAt = DateTime.UtcNow
                });
            }
            else
            {
                existing.Value = value;
                existing.UpdatedAt = DateTime.UtcNow;
                _unitOfWork.Repository<PlatformSetting>().Update(existing);
            }
            
            await _unitOfWork.SaveChangesAsync();
            return Ok(new { success = true, message = "AI settings saved" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving AI settings");
            return StatusCode(500, new { success = false, message = "Error saving AI settings" });
        }
    }

    // POST: api/settings/sendgrid
    [HttpPost("sendgrid")]
    [Authorize(Roles = "SuperAdmin")]
    public async Task<ActionResult> SaveSendGridSettings([FromBody] SendGridSettingsDto settings)
    {
        try
        {
            var existing = await _unitOfWork.Repository<PlatformSetting>().FirstOrDefaultAsync(s => s.Key == "SendGrid");
            var value = System.Text.Json.JsonSerializer.Serialize(new { ApiKey = settings.SendGridApiKey, FromEmail = settings.SendGridFromEmail, FromName = settings.SendGridFromName });
            
            if (existing == null)
            {
                await _unitOfWork.Repository<PlatformSetting>().AddAsync(new PlatformSetting
                {
                    Id = Guid.NewGuid(),
                    Key = "SendGrid",
                    Value = value,
                    Description = "SendGrid API Configuration",
                    CreatedAt = DateTime.UtcNow
                });
            }
            else
            {
                existing.Value = value;
                existing.UpdatedAt = DateTime.UtcNow;
                _unitOfWork.Repository<PlatformSetting>().Update(existing);
            }
            
            await _unitOfWork.SaveChangesAsync();
            return Ok(new { success = true, message = "SendGrid settings saved" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving SendGrid settings");
            return StatusCode(500, new { success = false, message = "Error saving SendGrid settings" });
        }
    }

    // POST: api/settings/security
    [HttpPost("security")]
    [Authorize(Roles = "SuperAdmin")]
    public async Task<ActionResult> SaveSecuritySettings([FromBody] SecuritySettingsDto settings)
    {
        try
        {
            var existing = await _unitOfWork.Repository<PlatformSetting>().FirstOrDefaultAsync(s => s.Key == "Security");
            var value = System.Text.Json.JsonSerializer.Serialize(new { Enforce2FA = settings.Enforce2FAGlobally, SessionTimeout = settings.SessionTimeoutMinutes, PasswordExpiry = settings.PasswordExpiryDays });
            
            if (existing == null)
            {
                await _unitOfWork.Repository<PlatformSetting>().AddAsync(new PlatformSetting
                {
                    Id = Guid.NewGuid(),
                    Key = "Security",
                    Value = value,
                    Description = "Security Configuration",
                    CreatedAt = DateTime.UtcNow
                });
            }
            else
            {
                existing.Value = value;
                existing.UpdatedAt = DateTime.UtcNow;
                _unitOfWork.Repository<PlatformSetting>().Update(existing);
            }
            
            await _unitOfWork.SaveChangesAsync();
            return Ok(new { success = true, message = "Security settings saved" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving security settings");
            return StatusCode(500, new { success = false, message = "Error saving security settings" });
        }
    }
}

public class SystemTemplatesDto
{
    public string? ForgotPasswordSubject { get; set; }
    public string? ForgotPasswordBody { get; set; }
    public string? WelcomeSubject { get; set; }
    public string? WelcomeBody { get; set; }
    public string? RegistrationSubject { get; set; }
    public string? RegistrationBody { get; set; }
    public string? OnboardingSubject { get; set; }
    public string? OnboardingBody { get; set; }
}

public class PlatformSettingsDto
{
    public string? SendGridApiKey { get; set; }
    public string? SendGridFromEmail { get; set; }
    public string? SendGridFromName { get; set; }
    public bool Enforce2FAGlobally { get; set; }
    public int SessionTimeoutMinutes { get; set; } = 60;
    public int PasswordExpiryDays { get; set; } = 90;
    public string? OpenAIApiKey { get; set; }
    public string? OpenAIModel { get; set; }
}

public class AISettingsDto
{
    public string? OpenAIApiKey { get; set; }
    public string? OpenAIModel { get; set; }
}

public class SendGridSettingsDto
{
    public string? SendGridApiKey { get; set; }
    public string? SendGridFromEmail { get; set; }
    public string? SendGridFromName { get; set; }
}

public class SecuritySettingsDto
{
    public bool Enforce2FAGlobally { get; set; }
    public int SessionTimeoutMinutes { get; set; }
    public int PasswordExpiryDays { get; set; }
}
