using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using System.Net.Http;
using System.Text;
using CampaignManager.Data.Context;
using CampaignManager.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace CampaignManager.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AiController : ControllerBase
{
    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<AiController> _logger;
    private readonly CampaignDbContext _context;

    public AiController(IConfiguration configuration, IHttpClientFactory httpClientFactory, ILogger<AiController> logger, CampaignDbContext context)
    {
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _context = context;
    }

    /// <summary>
    /// Get OpenAI API key from database settings or appsettings.json
    /// </summary>
    private async Task<(string? ApiKey, string Model)> GetAISettingsAsync()
    {
        try
        {
            // First try to get from database settings
            var aiSettings = await _context.PlatformSettings
                .FirstOrDefaultAsync(s => s.Key == "OpenAI");
            
            if (aiSettings != null && !string.IsNullOrEmpty(aiSettings.Value))
            {
                var settings = JsonSerializer.Deserialize<JsonElement>(aiSettings.Value);
                var apiKey = settings.TryGetProperty("ApiKey", out var keyProp) ? keyProp.GetString() : null;
                var model = settings.TryGetProperty("Model", out var modelProp) ? modelProp.GetString() ?? "gpt-3.5-turbo" : "gpt-3.5-turbo";
                if (!string.IsNullOrEmpty(apiKey))
                    return (apiKey, model);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not read AI settings from database, falling back to appsettings.json");
        }

        // Fallback to appsettings.json
        var configKey = _configuration["OpenAI:ApiKey"];
        return (configKey, "gpt-3.5-turbo");
    }

    /// <summary>
    /// Test AI connection
    /// </summary>
    [HttpPost("test-connection")]
    public async Task<IActionResult> TestConnection()
    {
        var (apiKey, model) = await GetAISettingsAsync();
        
        if (string.IsNullOrEmpty(apiKey))
        {
            return Ok(new { success = true, message = "Using built-in templates (no OpenAI key configured)" });
        }

        try
        {
            using var client = _httpClientFactory.CreateClient();
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {apiKey}");
            
            var response = await client.GetAsync("https://api.openai.com/v1/models");
            if (response.IsSuccessStatusCode)
            {
                return Ok(new { success = true, message = "OpenAI connection successful!" });
            }
            return BadRequest(new { success = false, message = "OpenAI API key is invalid" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// Generate an email template based on context
    /// </summary>
    [HttpPost("generate-email-template")]
    public async Task<IActionResult> GenerateEmailTemplate([FromBody] EmailTemplateRequest request)
    {
        try
        {
            var (apiKey, model) = await GetAISettingsAsync();
            
            // If no OpenAI key, use built-in templates based on context
            if (string.IsNullOrEmpty(apiKey))
            {
                var template = GenerateBuiltInEmailTemplate(request);
                return Ok(new { success = true, data = template });
            }

            // Use OpenAI if key is configured
            var prompt = $@"Generate a professional HTML email template for the following context:

Campaign Purpose: {request.Context}
Target Audience: {request.TargetAudience ?? "General"}
Tone: {request.Tone ?? "Professional"}
Available dynamic fields to use (wrap in double curly braces like {{{{FieldName}}}}): {string.Join(", ", request.AvailableFields ?? new List<string>())}

Requirements:
1. Use clean, mobile-responsive HTML with inline CSS
2. Include a clear subject line
3. Use the dynamic fields appropriately in the template
4. Keep it concise and action-oriented
5. Include a call-to-action button

Return the response as JSON with 'subject' and 'body' fields.";

            var openAiResponse = await CallOpenAI(apiKey, model, prompt);
            return Ok(new { success = true, data = openAiResponse });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating email template");
            // Fallback to built-in template
            var template = GenerateBuiltInEmailTemplate(request);
            return Ok(new { success = true, data = template, fallback = true });
        }
    }

    /// <summary>
    /// Generate strategy recommendations based on prompt
    /// </summary>
    [HttpPost("generate-strategy")]
    public async Task<IActionResult> GenerateStrategy([FromBody] StrategyRequest request)
    {
        try
        {
            var (apiKey, model) = await GetAISettingsAsync();
            
            // If no OpenAI key, use built-in strategy generator
            if (string.IsNullOrEmpty(apiKey))
            {
                var strategy = GenerateBuiltInStrategy(request);
                return Ok(new { success = true, data = strategy });
            }

            // Use OpenAI if key is configured
            var prompt = $@"Generate campaign strategy parameters for the following context:

Campaign Goal: {request.Goal}
Available Channels: {string.Join(", ", request.AvailableChannels ?? new List<string>())}
Industry: {request.Industry ?? "General"}
Additional Context: {request.AdditionalContext ?? "None"}

Provide recommended values for:
1. Channel Sequence (Both/EmailFirst/VoiceFirst)
2. Delay After Upload in minutes (0-1440)
3. Delay Between Channels in minutes (0-1440)
4. Max Email Attempts (1-5)
5. Max Voice Attempts (1-10)
6. Email Retry Delay in hours (1-72)
7. Voice Retry Delay in hours (1-72)
8. Batch Size (10-500)
9. Working Window Start Time (HH:mm)
10. Working Window End Time (HH:mm)
11. Working Days

Return the response as JSON with these exact field names:
channelSequence, delayAfterUploadMinutes, delayBetweenChannelsMinutes, maxEmailAttempts, maxVoiceAttempts, emailRetryDelayHours, voiceRetryDelayHours, batchSize, windowStartTime, windowEndTime, workingDays, reasoning";

            var openAiResponse = await CallOpenAI(apiKey, model, prompt);
            return Ok(new { success = true, data = openAiResponse });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating strategy");
            // Fallback to built-in strategy
            var strategy = GenerateBuiltInStrategy(request);
            return Ok(new { success = true, data = strategy, fallback = true });
        }
    }

    private async Task<object> CallOpenAI(string apiKey, string model, string prompt)
    {
        using var client = _httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Add("Authorization", $"Bearer {apiKey}");

        var requestBody = new
        {
            model = model,
            messages = new[]
            {
                new { role = "system", content = "You are a helpful marketing and campaign strategy assistant. Always respond with valid JSON." },
                new { role = "user", content = prompt }
            },
            temperature = 0.7,
            max_tokens = 2000
        };

        var content = new StringContent(JsonSerializer.Serialize(requestBody), Encoding.UTF8, "application/json");
        var response = await client.PostAsync("https://api.openai.com/v1/chat/completions", content);
        
        if (!response.IsSuccessStatusCode)
        {
            throw new Exception($"OpenAI API error: {response.StatusCode}");
        }

        var responseJson = await response.Content.ReadAsStringAsync();
        var openAiResult = JsonSerializer.Deserialize<JsonElement>(responseJson);
        var messageContent = openAiResult.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
        
        // Parse the JSON response from OpenAI
        return JsonSerializer.Deserialize<object>(messageContent ?? "{}");
    }

    private object GenerateBuiltInEmailTemplate(EmailTemplateRequest request)
    {
        var context = request.Context?.ToLower() ?? "";
        var fields = request.AvailableFields ?? new List<string>();

        string subject, body;

        if (context.Contains("welcome") || context.Contains("onboard"))
        {
            subject = "Welcome to {{CompanyName}} - Get Started Today!";
            body = GenerateWelcomeTemplate(fields);
        }
        else if (context.Contains("promo") || context.Contains("offer") || context.Contains("discount"))
        {
            subject = "Exclusive Offer Just for You, {{FirstName}}!";
            body = GeneratePromoTemplate(fields);
        }
        else if (context.Contains("follow") || context.Contains("remind"))
        {
            subject = "Following Up - {{FirstName}}, We Haven't Heard From You";
            body = GenerateFollowUpTemplate(fields);
        }
        else if (context.Contains("survey") || context.Contains("feedback"))
        {
            subject = "We'd Love Your Feedback, {{FirstName}}!";
            body = GenerateSurveyTemplate(fields);
        }
        else if (context.Contains("newsletter") || context.Contains("update"))
        {
            subject = "Your Monthly Update from {{CompanyName}}";
            body = GenerateNewsletterTemplate(fields);
        }
        else
        {
            subject = "Important Information for {{FirstName}}";
            body = GenerateGenericTemplate(fields, request.Context ?? "your campaign");
        }

        return new { subject, body };
    }

    private string GenerateWelcomeTemplate(List<string> fields)
    {
        var firstName = fields.Contains("FirstName") ? "{{FirstName}}" : "there";
        return $@"<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
</head>
<body style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto; padding: 20px; background-color: #f5f5f5;'>
    <div style='background-color: #ffffff; border-radius: 8px; padding: 30px; box-shadow: 0 2px 10px rgba(0,0,0,0.1);'>
        <h1 style='color: #2c3e50; margin-bottom: 20px;'>Welcome Aboard! 🎉</h1>
        <p style='color: #555; line-height: 1.6;'>Hi {firstName},</p>
        <p style='color: #555; line-height: 1.6;'>We're thrilled to have you join us! Your journey with us starts now, and we're here to support you every step of the way.</p>
        <div style='background-color: #f8f9fa; border-left: 4px solid #3498db; padding: 15px; margin: 20px 0;'>
            <p style='margin: 0; color: #555;'><strong>Quick Start:</strong> Log in to your account to explore all the features available to you.</p>
        </div>
        <a href='#' style='display: inline-block; background-color: #3498db; color: white; padding: 12px 30px; text-decoration: none; border-radius: 5px; margin-top: 15px;'>Get Started Now</a>
        <p style='color: #888; font-size: 12px; margin-top: 30px;'>If you have any questions, just reply to this email. We're always here to help!</p>
    </div>
</body>
</html>";
    }

    private string GeneratePromoTemplate(List<string> fields)
    {
        var firstName = fields.Contains("FirstName") ? "{{FirstName}}" : "Valued Customer";
        return $@"<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
</head>
<body style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto; padding: 20px; background-color: #f5f5f5;'>
    <div style='background: linear-gradient(135deg, #667eea 0%, #764ba2 100%); border-radius: 8px; padding: 30px; color: white;'>
        <h1 style='margin-bottom: 10px;'>🎁 Special Offer Inside!</h1>
        <p style='font-size: 18px; opacity: 0.9;'>Don't miss out, {firstName}!</p>
    </div>
    <div style='background-color: #ffffff; border-radius: 0 0 8px 8px; padding: 30px;'>
        <p style='color: #555; line-height: 1.6; font-size: 16px;'>For a limited time, we're offering you an exclusive deal that's too good to pass up.</p>
        <div style='text-align: center; margin: 30px 0;'>
            <span style='font-size: 48px; font-weight: bold; color: #e74c3c;'>25% OFF</span>
            <p style='color: #888;'>Use code: <strong style='color: #e74c3c;'>SPECIAL25</strong></p>
        </div>
        <a href='#' style='display: block; text-align: center; background-color: #e74c3c; color: white; padding: 15px 30px; text-decoration: none; border-radius: 5px; font-weight: bold;'>Claim Your Offer Now</a>
        <p style='color: #888; font-size: 12px; margin-top: 20px; text-align: center;'>Offer expires in 48 hours. Terms and conditions apply.</p>
    </div>
</body>
</html>";
    }

    private string GenerateFollowUpTemplate(List<string> fields)
    {
        var firstName = fields.Contains("FirstName") ? "{{FirstName}}" : "there";
        return $@"<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
</head>
<body style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto; padding: 20px; background-color: #f5f5f5;'>
    <div style='background-color: #ffffff; border-radius: 8px; padding: 30px;'>
        <h1 style='color: #2c3e50;'>Hi {firstName}, just checking in! 👋</h1>
        <p style='color: #555; line-height: 1.6;'>We noticed you haven't completed your action yet, and we wanted to make sure everything is okay.</p>
        <p style='color: #555; line-height: 1.6;'>If you have any questions or need assistance, we're here to help!</p>
        <div style='background-color: #fff3cd; border-radius: 5px; padding: 15px; margin: 20px 0;'>
            <p style='margin: 0; color: #856404;'>⏰ <strong>Reminder:</strong> Your pending action is waiting for you.</p>
        </div>
        <a href='#' style='display: inline-block; background-color: #28a745; color: white; padding: 12px 30px; text-decoration: none; border-radius: 5px;'>Complete Now</a>
        <p style='color: #888; font-size: 12px; margin-top: 30px;'>Need help? Just reply to this email or contact our support team.</p>
    </div>
</body>
</html>";
    }

    private string GenerateSurveyTemplate(List<string> fields)
    {
        var firstName = fields.Contains("FirstName") ? "{{FirstName}}" : "there";
        return $@"<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
</head>
<body style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto; padding: 20px; background-color: #f5f5f5;'>
    <div style='background-color: #ffffff; border-radius: 8px; padding: 30px;'>
        <h1 style='color: #2c3e50;'>Your Opinion Matters! 📝</h1>
        <p style='color: #555; line-height: 1.6;'>Hi {firstName},</p>
        <p style='color: #555; line-height: 1.6;'>We'd love to hear about your experience. Your feedback helps us improve and serve you better.</p>
        <p style='color: #555; line-height: 1.6;'>It only takes 2 minutes!</p>
        <div style='text-align: center; margin: 30px 0;'>
            <a href='#' style='display: inline-block; background-color: #17a2b8; color: white; padding: 15px 40px; text-decoration: none; border-radius: 5px; font-weight: bold;'>Take Quick Survey</a>
        </div>
        <p style='color: #888; font-size: 12px; text-align: center;'>Thank you for helping us improve! 🙏</p>
    </div>
</body>
</html>";
    }

    private string GenerateNewsletterTemplate(List<string> fields)
    {
        var firstName = fields.Contains("FirstName") ? "{{FirstName}}" : "Subscriber";
        return $@"<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
</head>
<body style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto; padding: 20px; background-color: #f5f5f5;'>
    <div style='background-color: #2c3e50; padding: 20px; text-align: center; border-radius: 8px 8px 0 0;'>
        <h1 style='color: white; margin: 0;'>Monthly Newsletter</h1>
    </div>
    <div style='background-color: #ffffff; padding: 30px;'>
        <p style='color: #555;'>Hi {firstName},</p>
        <p style='color: #555; line-height: 1.6;'>Here's what's new this month:</p>
        <div style='border-left: 3px solid #3498db; padding-left: 15px; margin: 20px 0;'>
            <h3 style='color: #2c3e50; margin-bottom: 5px;'>📰 Latest Updates</h3>
            <p style='color: #555; margin: 0;'>Check out our newest features and improvements.</p>
        </div>
        <div style='border-left: 3px solid #2ecc71; padding-left: 15px; margin: 20px 0;'>
            <h3 style='color: #2c3e50; margin-bottom: 5px;'>💡 Tips & Tricks</h3>
            <p style='color: #555; margin: 0;'>Get the most out of our platform with these pro tips.</p>
        </div>
        <a href='#' style='display: inline-block; background-color: #3498db; color: white; padding: 12px 30px; text-decoration: none; border-radius: 5px;'>Read More</a>
    </div>
    <div style='background-color: #ecf0f1; padding: 15px; text-align: center; border-radius: 0 0 8px 8px;'>
        <p style='color: #888; font-size: 12px; margin: 0;'>You're receiving this because you subscribed to our newsletter.</p>
    </div>
</body>
</html>";
    }

    private string GenerateGenericTemplate(List<string> fields, string context)
    {
        var firstName = fields.Contains("FirstName") ? "{{FirstName}}" : "there";
        return $@"<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
</head>
<body style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto; padding: 20px; background-color: #f5f5f5;'>
    <div style='background-color: #ffffff; border-radius: 8px; padding: 30px; box-shadow: 0 2px 10px rgba(0,0,0,0.1);'>
        <h1 style='color: #2c3e50; margin-bottom: 20px;'>Important Update</h1>
        <p style='color: #555; line-height: 1.6;'>Hi {firstName},</p>
        <p style='color: #555; line-height: 1.6;'>We have some important information to share with you regarding {context}.</p>
        <p style='color: #555; line-height: 1.6;'>Please take a moment to review the details below and take any necessary action.</p>
        <div style='background-color: #f8f9fa; border-radius: 5px; padding: 20px; margin: 20px 0;'>
            <p style='margin: 0; color: #555;'>Your next steps:</p>
            <ul style='color: #555;'>
                <li>Review the information</li>
                <li>Take required action</li>
                <li>Contact us if you have questions</li>
            </ul>
        </div>
        <a href='#' style='display: inline-block; background-color: #3498db; color: white; padding: 12px 30px; text-decoration: none; border-radius: 5px;'>Take Action</a>
        <p style='color: #888; font-size: 12px; margin-top: 30px;'>If you have any questions, please don't hesitate to reach out.</p>
    </div>
</body>
</html>";
    }

    private object GenerateBuiltInStrategy(StrategyRequest request)
    {
        var goal = request.Goal?.ToLower() ?? "";
        var channels = request.AvailableChannels ?? new List<string>();
        var hasEmail = channels.Contains("Email") || channels.Contains("email");
        var hasVoice = channels.Contains("Call") || channels.Contains("Voice") || channels.Contains("call") || channels.Contains("voice");

        // Default values
        string channelSequence = "Both";
        int delayAfterUpload = 0;
        int delayBetweenChannels = 30;
        int maxEmailAttempts = 3;
        int maxVoiceAttempts = 3;
        int emailRetryDelay = 24;
        int voiceRetryDelay = 4;
        int batchSize = 50;
        string windowStart = "09:00";
        string windowEnd = "18:00";
        string workingDays = "Mon,Tue,Wed,Thu,Fri";
        string reasoning = "";

        // Adjust based on goal
        if (goal.Contains("urgent") || goal.Contains("immediate") || goal.Contains("critical"))
        {
            channelSequence = hasVoice ? "VoiceFirst" : "Both";
            delayAfterUpload = 0;
            delayBetweenChannels = 15;
            maxVoiceAttempts = 5;
            voiceRetryDelay = 2;
            batchSize = 100;
            reasoning = "Urgent campaigns prioritize immediate voice contact with quick follow-ups and minimal delays.";
        }
        else if (goal.Contains("sales") || goal.Contains("conversion") || goal.Contains("purchase"))
        {
            channelSequence = hasEmail && hasVoice ? "EmailFirst" : "Both";
            delayAfterUpload = 5;
            delayBetweenChannels = 60;
            maxEmailAttempts = 3;
            maxVoiceAttempts = 4;
            emailRetryDelay = 48;
            voiceRetryDelay = 24;
            batchSize = 75;
            reasoning = "Sales campaigns benefit from email warming before voice calls, with thoughtful retry intervals to avoid seeming pushy.";
        }
        else if (goal.Contains("awareness") || goal.Contains("inform") || goal.Contains("announcement"))
        {
            channelSequence = "Both";
            delayAfterUpload = 0;
            delayBetweenChannels = 0;
            maxEmailAttempts = 2;
            maxVoiceAttempts = 1;
            emailRetryDelay = 72;
            voiceRetryDelay = 48;
            batchSize = 200;
            reasoning = "Awareness campaigns can trigger all channels simultaneously with fewer retry attempts since the goal is information delivery.";
        }
        else if (goal.Contains("survey") || goal.Contains("feedback") || goal.Contains("research"))
        {
            channelSequence = "EmailFirst";
            delayAfterUpload = 10;
            delayBetweenChannels = 120;
            maxEmailAttempts = 2;
            maxVoiceAttempts = 2;
            emailRetryDelay = 48;
            voiceRetryDelay = 48;
            batchSize = 100;
            reasoning = "Survey campaigns should start with email to give recipients time to respond before voice follow-up.";
        }
        else if (goal.Contains("reminder") || goal.Contains("follow") || goal.Contains("pending"))
        {
            channelSequence = "EmailFirst";
            delayAfterUpload = 15;
            delayBetweenChannels = 240;
            maxEmailAttempts = 3;
            maxVoiceAttempts = 3;
            emailRetryDelay = 24;
            voiceRetryDelay = 24;
            batchSize = 50;
            reasoning = "Reminder campaigns should give recipients time to act after email before escalating to voice calls.";
        }
        else
        {
            reasoning = "Standard balanced strategy with moderate delays and retry attempts suitable for general campaigns.";
        }

        return new
        {
            channelSequence,
            delayAfterUploadMinutes = delayAfterUpload,
            delayBetweenChannelsMinutes = delayBetweenChannels,
            maxEmailAttempts,
            maxVoiceAttempts,
            emailRetryDelayHours = emailRetryDelay,
            voiceRetryDelayHours = voiceRetryDelay,
            batchSize,
            windowStartTime = windowStart,
            windowEndTime = windowEnd,
            workingDays,
            reasoning
        };
    }
}

public class EmailTemplateRequest
{
    public string? Context { get; set; }
    public string? TargetAudience { get; set; }
    public string? Tone { get; set; }
    public List<string>? AvailableFields { get; set; }
}

public class StrategyRequest
{
    public string? Goal { get; set; }
    public List<string>? AvailableChannels { get; set; }
    public string? Industry { get; set; }
    public string? AdditionalContext { get; set; }
}
