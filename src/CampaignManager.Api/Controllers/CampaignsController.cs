using System.Security.Claims;
using CampaignManager.Api.Services;
using CampaignManager.Data.Repositories;
using CampaignManager.Shared.DTOs;
using CampaignManager.Shared.Models;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampaignManager.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class CampaignsController : ControllerBase
{
    private readonly ICampaignService _campaignService;
    private readonly ILeadService _leadService;
    private readonly IUnitOfWork _unitOfWork;

    public CampaignsController(ICampaignService campaignService, ILeadService leadService, IUnitOfWork unitOfWork)
    {
        _campaignService = campaignService;
        _leadService = leadService;
        _unitOfWork = unitOfWork;
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CampaignDto>> GetById(Guid id)
    {
        var campaign = await _campaignService.GetByIdAsync(id);
        if (campaign == null)
        {
            return NotFound();
        }
        return Ok(campaign);
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<CampaignDto>>> GetCampaigns([FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var projectId = await GetCurrentProjectIdAsync();
        if (projectId == null)
        {
            return BadRequest("Project context required");
        }

        var result = await _campaignService.GetCampaignsAsync(projectId.Value, page, pageSize);
        return Ok(result);
    }

    [HttpPost]
    [Authorize(Roles = "SuperAdmin,SubAdmin,Supervisor")]
    public async Task<ActionResult<ApiResponse<CampaignDto>>> Create([FromBody] CreateCampaignRequest request)
    {
        var projectId = await GetCurrentProjectIdAsync();
        var userId = GetCurrentUserId();
        if (projectId == null || userId == null)
        {
            return BadRequest(ApiResponse<CampaignDto>.ErrorResponse("Project and user context required. SuperAdmin users should have at least one project in the system."));
        }

        var result = await _campaignService.CreateCampaignAsync(projectId.Value, userId.Value, request);
        if (!result.Success)
        {
            return BadRequest(result);
        }
        return Ok(result);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,Supervisor")]
    public async Task<ActionResult<ApiResponse<CampaignDto>>> Update(Guid id, [FromBody] UpdateCampaignRequest request)
    {
        var result = await _campaignService.UpdateCampaignAsync(id, request);
        if (!result.Success)
        {
            return BadRequest(result);
        }
        return Ok(result);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "SuperAdmin,SubAdmin")]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id)
    {
        var result = await _campaignService.DeleteCampaignAsync(id);
        if (!result.Success)
        {
            return BadRequest(result);
        }
        return Ok(result);
    }

    // Campaign Fields
    [HttpGet("{id:guid}/fields")]
    public async Task<ActionResult<List<CampaignFieldDto>>> GetFields(Guid id)
    {
        var result = await _campaignService.GetFieldsAsync(id);
        return Ok(result);
    }

    [HttpPost("{id:guid}/fields")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,Supervisor")]
    public async Task<ActionResult<ApiResponse<CampaignFieldDto>>> AddField(Guid id, [FromBody] CreateCampaignFieldRequest request)
    {
        var result = await _campaignService.AddFieldAsync(id, request);
        if (!result.Success)
        {
            return BadRequest(result);
        }
        return Ok(result);
    }

    [HttpDelete("fields/{fieldId:guid}")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,Supervisor")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteField(Guid fieldId)
    {
        var result = await _campaignService.DeleteFieldAsync(fieldId);
        if (!result.Success)
        {
            return BadRequest(result);
        }
        return Ok(result);
    }

    // API Config
    [HttpGet("{id:guid}/api-config")]
    public async Task<ActionResult<CampaignApiConfigDto>> GetApiConfig(Guid id)
    {
        var result = await _campaignService.GetApiConfigAsync(id);
        if (result == null)
        {
            return NotFound();
        }
        return Ok(result);
    }

    [HttpPut("{id:guid}/api-config")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,Supervisor")]
    public async Task<ActionResult<ApiResponse<CampaignApiConfigDto>>> UpdateApiConfig(Guid id, [FromBody] UpdateApiConfigRequest request)
    {
        var result = await _campaignService.UpdateApiConfigAsync(id, request);
        if (!result.Success)
        {
            return BadRequest(result);
        }
        return Ok(result);
    }

    // Strategy
    [HttpGet("{id:guid}/strategy")]
    public async Task<ActionResult<CampaignStrategyDto>> GetStrategy(Guid id)
    {
        var result = await _campaignService.GetStrategyAsync(id);
        if (result == null)
        {
            return NotFound();
        }
        return Ok(result);
    }

    [HttpPut("{id:guid}/strategy")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,Supervisor")]
    public async Task<ActionResult<ApiResponse<CampaignStrategyDto>>> UpdateStrategy(Guid id, [FromBody] UpdateStrategyRequest request)
    {
        var result = await _campaignService.UpdateStrategyAsync(id, request);
        if (!result.Success)
        {
            return BadRequest(result);
        }
        return Ok(result);
    }

    // Scheduler
    [HttpPost("{id:guid}/scheduler/toggle")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,Supervisor")]
    public async Task<ActionResult<ApiResponse<bool>>> ToggleScheduler(Guid id, [FromQuery] bool enable)
    {
        var result = await _campaignService.ToggleSchedulerAsync(id, enable);
        if (!result.Success)
        {
            return BadRequest(result);
        }
        return Ok(result);
    }

    // Leads
    [HttpGet("{id:guid}/leads")]
    public async Task<ActionResult<PagedResult<LeadDto>>> GetLeads(
        Guid id,
        [FromQuery] LeadStatus? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var result = await _leadService.GetLeadsAsync(id, status, page, pageSize);
        return Ok(result);
    }

    [HttpPost("{id:guid}/leads")]
    public async Task<ActionResult<ApiResponse<LeadDto>>> CreateLead(Guid id, [FromBody] CreateLeadRequest request)
    {
        var result = await _leadService.CreateLeadAsync(id, request);
        if (!result.Success)
        {
            return BadRequest(result);
        }
        return Ok(result);
    }

    [HttpPost("{id:guid}/leads/bulk")]
    public async Task<ActionResult<BulkLeadUploadResult>> BulkUploadLeads(Guid id, [FromBody] BulkLeadUploadRequest request)
    {
        var result = await _leadService.BulkUploadLeadsAsync(id, request);
        return Ok(result);
    }

    /// <summary>
    /// Upload leads from Excel file
    /// </summary>
    [HttpPost("{id:guid}/leads/upload")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,Supervisor")]
    public async Task<ActionResult<BulkLeadUploadResult>> UploadExcel(Guid id, IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new BulkLeadUploadResult { Errors = new List<string> { "No file uploaded" } });
        }

        var campaign = await _campaignService.GetByIdAsync(id);
        if (campaign == null)
        {
            return NotFound(new BulkLeadUploadResult { Errors = new List<string> { "Campaign not found" } });
        }

        var leads = new List<Dictionary<string, object?>>();

        try
        {
            using var stream = file.OpenReadStream();
            using var workbook = new XLWorkbook(stream);
            var worksheet = workbook.Worksheet(1);

            // Get headers from first row
            var headers = new List<string>();
            var headerRow = worksheet.Row(1);
            var lastColumn = headerRow.LastCellUsed()?.Address.ColumnNumber ?? 0;
            
            for (int col = 1; col <= lastColumn; col++)
            {
                var headerValue = headerRow.Cell(col).GetValue<string>();
                headers.Add(headerValue?.Trim() ?? $"Column{col}");
            }

            // Read data rows
            var lastRow = worksheet.LastRowUsed()?.RowNumber() ?? 1;
            for (int row = 2; row <= lastRow; row++)
            {
                var currentRow = worksheet.Row(row);
                var lead = new Dictionary<string, object?>();
                bool hasData = false;

                for (int col = 0; col < headers.Count; col++)
                {
                    var cell = currentRow.Cell(col + 1);
                    var value = cell.GetValue<string>();
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        hasData = true;
                        lead[headers[col]] = value;
                    }
                }

                if (hasData)
                {
                    leads.Add(lead);
                }
            }

            if (leads.Count == 0)
            {
                return BadRequest(new BulkLeadUploadResult { Errors = new List<string> { "No data rows found in Excel file" } });
            }

            // Directly create leads from the parsed Excel data
            var result = new BulkLeadUploadResult { TotalCount = leads.Count };
            var leadEntities = new List<CampaignLead>();

            foreach (var leadData in leads)
            {
                try
                {
                    var lead = new CampaignLead
                    {
                        CampaignId = id,
                        Data = System.Text.Json.JsonSerializer.Serialize(leadData),
                        Status = LeadStatus.Queued,
                        EmailStatus = LeadEmailStatus.Pending,
                        CallStatus = LeadCallStatus.Pending,
                        CreatedAt = DateTime.UtcNow
                    };
                    leadEntities.Add(lead);
                    result.SuccessCount++;
                }
                catch (Exception ex)
                {
                    result.FailedCount++;
                    result.Errors.Add($"Error processing lead: {ex.Message}");
                }
            }

            await _unitOfWork.Repository<CampaignLead>().AddRangeAsync(leadEntities);
            await _unitOfWork.SaveChangesAsync();
            
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new BulkLeadUploadResult 
            { 
                Errors = new List<string> { $"Error parsing Excel file: {ex.Message}" } 
            });
        }
    }

    // Stats
    [HttpGet("{id:guid}/stats")]
    public async Task<ActionResult<CampaignStatsDto>> GetStats(Guid id)
    {
        var result = await _leadService.GetCampaignStatsAsync(id);
        return Ok(result);
    }

    [HttpGet("{id:guid}/queue-status")]
    public async Task<ActionResult<QueueStatusDto>> GetQueueStatus(Guid id)
    {
        var result = await _leadService.GetQueueStatusAsync(id);
        return Ok(result);
    }

    /// <summary>
    /// Download a sample Excel template with campaign fields as headers
    /// </summary>
    [HttpGet("{id:guid}/template")]
    [AllowAnonymous]
    public async Task<IActionResult> DownloadTemplate(Guid id)
    {
        var campaign = await _campaignService.GetByIdAsync(id);
        if (campaign == null)
        {
            return NotFound();
        }

        using var workbook = new ClosedXML.Excel.XLWorkbook();
        var worksheet = workbook.Worksheets.Add("Leads");
        
        // Add headers from campaign fields
        var fields = campaign.Fields.OrderBy(f => f.DisplayOrder).ToList();
        for (int i = 0; i < fields.Count; i++)
        {
            var cell = worksheet.Cell(1, i + 1);
            cell.Value = fields[i].FieldName;
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = ClosedXML.Excel.XLColor.LightBlue;
            
            // Add comment with field info
            cell.CreateComment().AddText($"{fields[i].DisplayName}\nType: {fields[i].FieldType}\n{(fields[i].IsRequired ? "Required" : "Optional")}");
            
            // Auto-fit column width
            worksheet.Column(i + 1).Width = Math.Max(15, fields[i].FieldName.Length + 5);
        }
        
        // Add sample row with placeholder data
        for (int i = 0; i < fields.Count; i++)
        {
            var field = fields[i];
            var sampleValue = field.FieldType switch
            {
                FieldType.Email => "example@email.com",
                FieldType.Phone => "+1234567890",
                FieldType.Number => "123",
                FieldType.Date => DateTime.Now.ToString("yyyy-MM-dd"),
                FieldType.Boolean => "true",
                _ => $"Sample {field.DisplayName}"
            };
            worksheet.Cell(2, i + 1).Value = sampleValue;
        }

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;
        
        var fileName = $"{campaign.Name.Replace(" ", "_")}_Template.xlsx";
        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    /// <summary>
    /// Test SendGrid API configuration by sending a test email
    /// </summary>
    [HttpPost("{id:guid}/test-email")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,Supervisor")]
    public async Task<ActionResult<TestApiResponse>> TestEmailApi(Guid id, [FromBody] TestApiRequest request)
    {
        try
        {
            var campaign = await _campaignService.GetByIdAsync(id);
            if (campaign == null)
            {
                return NotFound(new TestApiResponse { Success = false, Message = "Campaign not found" });
            }

            var apiConfig = campaign.ApiConfig;
            if (apiConfig == null || string.IsNullOrEmpty(apiConfig.SendGridApiKey))
            {
                return BadRequest(new TestApiResponse { Success = false, Message = "SendGrid API key not configured" });
            }

            if (string.IsNullOrEmpty(request.TestEmail))
            {
                return BadRequest(new TestApiResponse { Success = false, Message = "Test email address required" });
            }

            // Send test email using SendGrid
            var client = new SendGrid.SendGridClient(apiConfig.SendGridApiKey);
            var from = new SendGrid.Helpers.Mail.EmailAddress(
                apiConfig.SendGridFromEmail ?? "noreply@example.com",
                apiConfig.SendGridFromName ?? "Campaign Manager");
            var to = new SendGrid.Helpers.Mail.EmailAddress(request.TestEmail);
            var subject = apiConfig.EmailSubject ?? "Test Email from Campaign Manager";
            var htmlContent = apiConfig.EmailTemplateHtml ?? "<p>This is a test email to verify your SendGrid configuration.</p>";

            // Replace any field placeholders with sample values
            foreach (var field in campaign.Fields)
            {
                htmlContent = htmlContent.Replace("{{" + field.FieldName + "}}", $"[Sample {field.DisplayName}]");
                subject = subject.Replace("{{" + field.FieldName + "}}", $"[Sample {field.DisplayName}]");
            }

            var msg = SendGrid.Helpers.Mail.MailHelper.CreateSingleEmail(from, to, subject, null, htmlContent);
            var response = await client.SendEmailAsync(msg);

            // Log the test
            var log = new SchedulerLog
            {
                CampaignId = id,
                LogType = response.IsSuccessStatusCode ? SchedulerLogType.ApiTestSuccess : SchedulerLogType.ApiTestFailed,
                Channel = "Email",
                Status = response.IsSuccessStatusCode ? "Success" : "Failed",
                Message = response.IsSuccessStatusCode ? $"Test email sent to {request.TestEmail}" : $"Failed to send test email",
                Details = $"HTTP Status: {(int)response.StatusCode} {response.StatusCode}"
            };
            await _unitOfWork.Repository<SchedulerLog>().AddAsync(log);
            await _unitOfWork.SaveChangesAsync();

            if (response.IsSuccessStatusCode)
            {
                return Ok(new TestApiResponse 
                { 
                    Success = true, 
                    Message = $"Test email sent successfully to {request.TestEmail}",
                    Details = $"HTTP Status: {(int)response.StatusCode}"
                });
            }
            else
            {
                var body = await response.Body.ReadAsStringAsync();
                return BadRequest(new TestApiResponse 
                { 
                    Success = false, 
                    Message = $"SendGrid API returned error: {response.StatusCode}",
                    Details = body
                });
            }
        }
        catch (Exception ex)
        {
            // Log the error
            var log = new SchedulerLog
            {
                CampaignId = id,
                LogType = SchedulerLogType.ApiTestFailed,
                Channel = "Email",
                Status = "Error",
                Message = "Exception during test email",
                Details = ex.Message
            };
            await _unitOfWork.Repository<SchedulerLog>().AddAsync(log);
            await _unitOfWork.SaveChangesAsync();

            return BadRequest(new TestApiResponse 
            { 
                Success = false, 
                Message = $"Error testing SendGrid API: {ex.Message}",
                Details = ex.ToString()
            });
        }
    }

    /// <summary>
    /// Test Voice API configuration by making a test call
    /// </summary>
    [HttpPost("{id:guid}/test-voice")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,Supervisor")]
    public async Task<ActionResult<TestApiResponse>> TestVoiceApi(Guid id, [FromBody] TestApiRequest request)
    {
        try
        {
            var campaign = await _campaignService.GetByIdAsync(id);
            if (campaign == null)
            {
                return NotFound(new TestApiResponse { Success = false, Message = "Campaign not found" });
            }

            var apiConfig = campaign.ApiConfig;
            if (apiConfig == null || string.IsNullOrEmpty(apiConfig.WebExApiEndpoint))
            {
                return BadRequest(new TestApiResponse { Success = false, Message = "Voice API endpoint not configured" });
            }

            if (string.IsNullOrEmpty(request.TestPhone))
            {
                return BadRequest(new TestApiResponse { Success = false, Message = "Test phone number required" });
            }

            // Build request body from template
            var requestBody = apiConfig.VoiceRequestTemplate ?? "{}";
            
            // Replace placeholders with test values
            requestBody = requestBody.Replace("{{LeadId}}", "TEST-LEAD-ID");
            foreach (var field in campaign.Fields)
            {
                if (field.UseForVoice)
                {
                    requestBody = requestBody.Replace("{{" + field.FieldName + "}}", request.TestPhone);
                }
                else
                {
                    requestBody = requestBody.Replace("{{" + field.FieldName + "}}", $"Test-{field.FieldName}");
                }
            }

            // Make HTTP request
            using var httpClient = new HttpClient();
            
            // Add auth header
            if (!string.IsNullOrEmpty(apiConfig.WebExAuthToken))
            {
                httpClient.DefaultRequestHeaders.Authorization = 
                    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiConfig.WebExAuthToken);
            }

            // Add custom headers
            if (!string.IsNullOrEmpty(apiConfig.VoiceHeaders))
            {
                try
                {
                    var headers = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(apiConfig.VoiceHeaders);
                    if (headers != null)
                    {
                        foreach (var header in headers)
                        {
                            httpClient.DefaultRequestHeaders.TryAddWithoutValidation(header.Key, header.Value);
                        }
                    }
                }
                catch { /* Ignore header parsing errors */ }
            }

            var content = new StringContent(requestBody, System.Text.Encoding.UTF8, "application/json");
            var method = (apiConfig.VoiceHttpMethod?.ToUpperInvariant() ?? "POST") switch
            {
                "PUT" => HttpMethod.Put,
                "PATCH" => HttpMethod.Patch,
                _ => HttpMethod.Post
            };

            var httpRequest = new HttpRequestMessage(method, apiConfig.WebExApiEndpoint) { Content = content };
            var response = await httpClient.SendAsync(httpRequest);
            var responseBody = await response.Content.ReadAsStringAsync();

            // Log the test with request and response
            var log = new SchedulerLog
            {
                CampaignId = id,
                LogType = response.IsSuccessStatusCode ? SchedulerLogType.ApiTestSuccess : SchedulerLogType.ApiTestFailed,
                Channel = "Voice",
                Status = response.IsSuccessStatusCode ? "Success" : "Failed",
                Message = response.IsSuccessStatusCode ? $"Test voice call initiated to {request.TestPhone}" : "Voice API test failed",
                Details = $"REQUEST:\n{requestBody}\n\nRESPONSE (HTTP {(int)response.StatusCode}):\n{responseBody}"
            };
            await _unitOfWork.Repository<SchedulerLog>().AddAsync(log);
            await _unitOfWork.SaveChangesAsync();

            return Ok(new TestApiResponse
            {
                Success = response.IsSuccessStatusCode,
                Message = response.IsSuccessStatusCode 
                    ? $"Voice API test successful for {request.TestPhone}" 
                    : $"Voice API returned: {response.StatusCode}",
                Details = $"Request: {requestBody}",
                ApiResponse = responseBody
            });
        }
        catch (Exception ex)
        {
            var log = new SchedulerLog
            {
                CampaignId = id,
                LogType = SchedulerLogType.ApiTestFailed,
                Channel = "Voice",
                Status = "Error",
                Message = "Exception during voice API test",
                Details = ex.Message
            };
            await _unitOfWork.Repository<SchedulerLog>().AddAsync(log);
            await _unitOfWork.SaveChangesAsync();

            return BadRequest(new TestApiResponse
            {
                Success = false,
                Message = $"Error testing Voice API: {ex.Message}",
                Details = ex.ToString()
            });
        }
    }

    /// <summary>
    /// Get scheduler logs for a campaign
    /// </summary>
    [HttpGet("{id:guid}/logs")]
    public async Task<ActionResult<PagedResult<SchedulerLogDto>>> GetSchedulerLogs(
        Guid id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50)
    {
        var logs = await _unitOfWork.Repository<SchedulerLog>()
            .Query()
            .Where(l => l.CampaignId == id)
            .OrderByDescending(l => l.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(l => new SchedulerLogDto
            {
                Id = l.Id,
                CampaignId = l.CampaignId,
                LeadId = l.LeadId,
                LogType = l.LogType.ToString(),
                Channel = l.Channel,
                Status = l.Status,
                Message = l.Message,
                Details = l.Details,
                CreatedAt = l.CreatedAt
            })
            .ToListAsync();

        var totalCount = await _unitOfWork.Repository<SchedulerLog>()
            .Query()
            .Where(l => l.CampaignId == id)
            .CountAsync();

        return Ok(new PagedResult<SchedulerLogDto>
        {
            Items = logs,
            TotalCount = totalCount,
            PageNumber = page,
            PageSize = pageSize
        });
    }

    private Guid? GetCurrentUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim != null && Guid.TryParse(userIdClaim.Value, out var userId))
        {
            return userId;
        }
        return null;
    }

    private Guid? GetCurrentProjectId()
    {
        // First, check for X-Project-Id header (used by SuperAdmin to select tenant)
        if (Request.Headers.TryGetValue("X-Project-Id", out var projectIdHeader))
        {
            var headerValue = projectIdHeader.ToString();
            if (!string.IsNullOrEmpty(headerValue) && Guid.TryParse(headerValue, out var headerProjectId))
            {
                return headerProjectId;
            }
        }

        // Fallback to JWT claim
        var projectIdClaim = User.FindFirst("ProjectId");
        if (projectIdClaim != null && !string.IsNullOrEmpty(projectIdClaim.Value) && Guid.TryParse(projectIdClaim.Value, out var projectId))
        {
            return projectId;
        }
        return null;
    }

    /// <summary>
    /// Gets the current user's project ID. For SuperAdmin users,
    /// checks for X-Project-Id header for tenant selection.
    /// </summary>
    private async Task<Guid?> GetCurrentProjectIdAsync()
    {
        // For SuperAdmin, check for X-Project-Id header (tenant selection)
        var roleClaim = User.FindFirst(ClaimTypes.Role);
        if (roleClaim?.Value == "SuperAdmin")
        {
            // Check header first
            if (Request.Headers.TryGetValue("X-Project-Id", out var headerValue) && 
                Guid.TryParse(headerValue.FirstOrDefault(), out var headerProjectId))
            {
                return headerProjectId;
            }
            
            // Fallback to first available project
            var firstProject = await _unitOfWork.Repository<Project>()
                .Query()
                .OrderBy(p => p.CreatedAt)
                .FirstOrDefaultAsync();
            
            return firstProject?.Id;
        }

        // For other users, get from JWT claim
        var projectIdClaim = User.FindFirst("ProjectId");
        if (projectIdClaim != null && Guid.TryParse(projectIdClaim.Value, out var projectId))
        {
            return projectId;
        }

        return null;
    }

    #region Dispositions

    /// <summary>
    /// Get all dispositions for a campaign
    /// </summary>
    [HttpGet("{id:guid}/dispositions")]
    [AllowAnonymous] // Allow agents to access via CTI popup
    public async Task<ActionResult<ApiResponse<List<CampaignDispositionDto>>>> GetDispositions(Guid id)
    {
        // Try to get from Dispositions table first (used by stored procedure)
        var dispositions = await _unitOfWork.Repository<Disposition>()
            .Query()
            .Include(d => d.LinkedEmailTemplate)
            .Where(d => d.CampaignId == id && d.IsActive)
            .OrderBy(d => d.DisplayOrder)
            .ThenBy(d => d.Name)
            .ToListAsync();
            
        // If no dispositions found in Dispositions table, try CampaignDisposition table (legacy)
        if (!dispositions.Any())
        {
            var campaignDispositions = await _unitOfWork.Repository<CampaignDisposition>()
                .Query()
                .Where(d => d.CampaignId == id && d.IsActive)
                .OrderBy(d => d.DisplayOrder)
                .ThenBy(d => d.Name)
                .ToListAsync();
                
            var legacyDtos = campaignDispositions.Select(d => new CampaignDispositionDto
            {
                Id = d.Id,
                Code = d.Code,
                Name = d.Name,
                ParentId = d.ParentId,
                IsQualified = d.IsQualified,
                RequiresCallback = d.RequiresCallback,
                RequiresDateTime = d.RequiresCallback, // Map for legacy
                ClosesLead = d.ClosesLead,
                DisplayOrder = d.DisplayOrder
            }).ToList();
            
            return Ok(ApiResponse<List<CampaignDispositionDto>>.SuccessResponse(legacyDtos));
        }

        var dtos = dispositions.Select(d => new CampaignDispositionDto
        {
            Id = d.Id,
            Code = d.Code,
            Name = d.Name,
            ParentId = d.ParentId,
            IsQualified = d.IsQualified,
            RequiresCallback = d.RequiresCallback,
            RequiresDateTime = d.RequiresDateTime,
            LinkedEmailTemplateId = d.LinkedEmailTemplateId,
            LinkedEmailTemplateName = d.LinkedEmailTemplate?.Name,
            DisplayOrder = d.DisplayOrder
        }).ToList();

        return Ok(ApiResponse<List<CampaignDispositionDto>>.SuccessResponse(dtos));
    }

    /// <summary>
    /// Add a disposition to a campaign
    /// </summary>
    [HttpPost("{id:guid}/dispositions")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,Supervisor")]
    public async Task<ActionResult<ApiResponse<CampaignDispositionDto>>> AddDisposition(Guid id, [FromBody] CreateCampaignDispositionRequest request)
    {
        var disposition = new CampaignDisposition
        {
            CampaignId = id,
            Code = request.Code,
            Name = request.Name,
            ParentId = request.ParentId,
            IsQualified = request.IsQualified,
            RequiresCallback = request.RequiresCallback,
            ClosesLead = request.ClosesLead,
            DisplayOrder = request.DisplayOrder
        };

        await _unitOfWork.Repository<CampaignDisposition>().AddAsync(disposition);
        await _unitOfWork.SaveChangesAsync();

        var dto = new CampaignDispositionDto
        {
            Id = disposition.Id,
            Code = disposition.Code,
            Name = disposition.Name,
            ParentId = disposition.ParentId,
            IsQualified = disposition.IsQualified,
            RequiresCallback = disposition.RequiresCallback,
            ClosesLead = disposition.ClosesLead,
            DisplayOrder = disposition.DisplayOrder
        };

        return Ok(ApiResponse<CampaignDispositionDto>.SuccessResponse(dto));
    }

    /// <summary>
    /// Update a disposition
    /// </summary>
    [HttpPut("{id:guid}/dispositions/{dispositionId:guid}")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,Supervisor")]
    public async Task<ActionResult<ApiResponse<CampaignDispositionDto>>> UpdateDisposition(Guid id, Guid dispositionId, [FromBody] UpdateDispositionRequest request)
    {
        // Try Disposition table first (from stored procedure)
        var disposition = await _unitOfWork.Repository<Disposition>()
            .Query()
            .FirstOrDefaultAsync(d => d.Id == dispositionId && d.CampaignId == id);
        
        if (disposition != null)
        {
            disposition.Code = request.Code;
            disposition.Name = request.Name;
            disposition.IsQualified = request.IsQualified;
            disposition.RequiresCallback = request.RequiresCallback;
            disposition.RequiresDateTime = request.RequiresDateTime;
            disposition.DisplayOrder = request.DisplayOrder;
            
            // Parse and set LinkedEmailTemplateId
            if (!string.IsNullOrEmpty(request.LinkedEmailTemplateId) && Guid.TryParse(request.LinkedEmailTemplateId, out var templateId))
            {
                disposition.LinkedEmailTemplateId = templateId;
            }
            else
            {
                disposition.LinkedEmailTemplateId = null;
            }
            
            await _unitOfWork.SaveChangesAsync();
            
            return Ok(ApiResponse<CampaignDispositionDto>.SuccessResponse(new CampaignDispositionDto
            {
                Id = disposition.Id,
                Code = disposition.Code,
                Name = disposition.Name,
                ParentId = disposition.ParentId,
                IsQualified = disposition.IsQualified,
                RequiresCallback = disposition.RequiresCallback,
                RequiresDateTime = disposition.RequiresDateTime,
                LinkedEmailTemplateId = disposition.LinkedEmailTemplateId,
                DisplayOrder = disposition.DisplayOrder
            }));
        }
        
        // Try legacy CampaignDisposition table
        var campDisposition = await _unitOfWork.Repository<CampaignDisposition>()
            .Query()
            .FirstOrDefaultAsync(d => d.Id == dispositionId && d.CampaignId == id);
        
        if (campDisposition == null)
        {
            return NotFound(ApiResponse<CampaignDispositionDto>.ErrorResponse("Disposition not found"));
        }
        
        campDisposition.Code = request.Code;
        campDisposition.Name = request.Name;
        campDisposition.IsQualified = request.IsQualified;
        campDisposition.RequiresCallback = request.RequiresCallback;
        campDisposition.DisplayOrder = request.DisplayOrder;
        
        await _unitOfWork.SaveChangesAsync();
        
        return Ok(ApiResponse<CampaignDispositionDto>.SuccessResponse(new CampaignDispositionDto
        {
            Id = campDisposition.Id,
            Code = campDisposition.Code,
            Name = campDisposition.Name,
            ParentId = campDisposition.ParentId,
            IsQualified = campDisposition.IsQualified,
            RequiresCallback = campDisposition.RequiresCallback,
            ClosesLead = campDisposition.ClosesLead,
            DisplayOrder = campDisposition.DisplayOrder
        }));
    }

    /// <summary>
    /// Delete a disposition from a campaign
    /// </summary>
    [HttpDelete("{id:guid}/dispositions/{dispositionId:guid}")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,Supervisor")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteDisposition(Guid id, Guid dispositionId)
    {
        var disposition = await _unitOfWork.Repository<CampaignDisposition>()
            .Query()
            .FirstOrDefaultAsync(d => d.Id == dispositionId && d.CampaignId == id);

        if (disposition == null)
        {
            return NotFound(ApiResponse<bool>.ErrorResponse("Disposition not found"));
        }

        _unitOfWork.Repository<CampaignDisposition>().Remove(disposition);
        await _unitOfWork.SaveChangesAsync();

        return Ok(ApiResponse<bool>.SuccessResponse(true));
    }

    /// <summary>
    /// Copy dispositions from another campaign
    /// </summary>
    [HttpPost("{id:guid}/dispositions/copy/{sourceCampaignId:guid}")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,Supervisor")]
    public async Task<ActionResult<ApiResponse<int>>> CopyDispositions(Guid id, Guid sourceCampaignId)
    {
        var sourceDispositions = await _unitOfWork.Repository<CampaignDisposition>()
            .Query()
            .Where(d => d.CampaignId == sourceCampaignId && d.ParentId == null)
            .ToListAsync();

        var count = 0;
        foreach (var source in sourceDispositions)
        {
            var newDisposition = new CampaignDisposition
            {
                CampaignId = id,
                Code = source.Code,
                Name = source.Name,
                IsQualified = source.IsQualified,
                RequiresCallback = source.RequiresCallback,
                ClosesLead = source.ClosesLead,
                DisplayOrder = source.DisplayOrder
            };
            await _unitOfWork.Repository<CampaignDisposition>().AddAsync(newDisposition);
            count++;

            // Copy sub-dispositions
            var subDispositions = await _unitOfWork.Repository<CampaignDisposition>()
                .Query()
                .Where(d => d.ParentId == source.Id)
                .ToListAsync();

            foreach (var sub in subDispositions)
            {
                var newSub = new CampaignDisposition
                {
                    CampaignId = id,
                    ParentId = newDisposition.Id,
                    Code = sub.Code,
                    Name = sub.Name,
                    IsQualified = sub.IsQualified,
                    RequiresCallback = sub.RequiresCallback,
                    ClosesLead = sub.ClosesLead,
                    DisplayOrder = sub.DisplayOrder
                };
                await _unitOfWork.Repository<CampaignDisposition>().AddAsync(newSub);
                count++;
            }
        }

        await _unitOfWork.SaveChangesAsync();
        return Ok(ApiResponse<int>.SuccessResponse(count, $"Copied {count} dispositions"));
    }

    #endregion

    #region Scripts

    /// <summary>
    /// Get campaign script
    /// </summary>
    [HttpGet("{id:guid}/script")]
    [AllowAnonymous] // Allow agents to access via CTI popup
    public async Task<ActionResult<ApiResponse<string>>> GetScript(Guid id)
    {
        var campaign = await _unitOfWork.Repository<Campaign>()
            .Query()
            .FirstOrDefaultAsync(c => c.Id == id);

        if (campaign == null)
        {
            return NotFound(ApiResponse<string>.ErrorResponse("Campaign not found"));
        }

        return Ok(ApiResponse<string>.SuccessResponse(campaign.Script ?? string.Empty));
    }

    /// <summary>
    /// Update campaign script
    /// </summary>
    [HttpPut("{id:guid}/script")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,Supervisor")]
    public async Task<ActionResult<ApiResponse<bool>>> UpdateScript(Guid id, [FromBody] UpdateScriptRequest request)
    {
        var campaign = await _unitOfWork.Repository<Campaign>()
            .Query()
            .FirstOrDefaultAsync(c => c.Id == id);

        if (campaign == null)
        {
            return NotFound(ApiResponse<bool>.ErrorResponse("Campaign not found"));
        }

        campaign.Script = request.Script;
        campaign.UpdatedAt = DateTime.UtcNow;

        _unitOfWork.Repository<Campaign>().Update(campaign);
        await _unitOfWork.SaveChangesAsync();

        return Ok(ApiResponse<bool>.SuccessResponse(true, "Script updated successfully"));
    }

    #endregion

    #region Email Templates

    /// <summary>
    /// Get all email templates for a campaign
    /// </summary>
    [HttpGet("{id:guid}/templates")]
    [AllowAnonymous] // Allow agents to access via CTI popup
    public async Task<ActionResult<ApiResponse<List<EmailTemplateDto>>>> GetTemplates(Guid id)
    {
        var templates = await _unitOfWork.Repository<EmailTemplate>()
            .Query()
            .Where(t => t.CampaignId == id)
            .OrderBy(t => t.Name)
            .ToListAsync();

        var dtos = templates.Select(t => new EmailTemplateDto
        {
            Id = t.Id,
            CampaignId = t.CampaignId,
            Name = t.Name,
            Subject = t.Subject,
            Body = t.Body,
            IsDefault = t.IsDefault,
            IsActive = t.IsActive
        }).ToList();

        return Ok(ApiResponse<List<EmailTemplateDto>>.SuccessResponse(dtos));
    }

    /// <summary>
    /// Get custom fields for a campaign
    /// </summary>
    [HttpGet("{id:guid}/fields")]
    [AllowAnonymous] // Allow access for template editor
    public async Task<ActionResult<ApiResponse<List<CampaignFieldDto>>>> GetCampaignFields(Guid id)
    {
        var campaign = await _unitOfWork.Repository<Campaign>()
            .Query()
            .FirstOrDefaultAsync(c => c.Id == id);

        if (campaign == null)
            return NotFound(ApiResponse<List<CampaignFieldDto>>.ErrorResponse("Campaign not found"));

        var fields = new List<CampaignFieldDto>();

        // Deserialize custom fields if they exist
        if (!string.IsNullOrEmpty(campaign.CustomFieldsJson))
        {
            try
            {
                var customFields = JsonSerializer.Deserialize<List<CampaignFieldDto>>(campaign.CustomFieldsJson);
                if (customFields != null)
                {
                    fields = customFields;
                }
            }
            catch
            {
                // If deserialization fails, return empty list
            }
        }

        return Ok(ApiResponse<List<CampaignFieldDto>>.SuccessResponse(fields));
    }

    /// <summary>
    /// Add an email template to a campaign
    /// </summary>
    [HttpPost("{id:guid}/templates")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,Supervisor")]
    public async Task<ActionResult<ApiResponse<EmailTemplateDto>>> AddTemplate(Guid id, [FromBody] CreateTemplateRequest request)
    {
        var template = new EmailTemplate
        {
            CampaignId = id,
            Name = request.Name,
            Subject = request.Subject,
            Body = request.Body,
            IsDefault = request.IsDefault
        };

        await _unitOfWork.Repository<EmailTemplate>().AddAsync(template);
        await _unitOfWork.SaveChangesAsync();

        var dto = new EmailTemplateDto
        {
            Id = template.Id,
            Name = template.Name,
            Subject = template.Subject,
            Body = template.Body,
            IsDefault = template.IsDefault
        };

        return Ok(ApiResponse<EmailTemplateDto>.SuccessResponse(dto));
    }

    /// <summary>
    /// Update an email template
    /// </summary>
    [HttpPut("{id:guid}/templates/{templateId:guid}")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,Supervisor")]
    public async Task<ActionResult<ApiResponse<EmailTemplateDto>>> UpdateTemplate(Guid id, Guid templateId, [FromBody] EmailTemplateDto dto)
    {
        var template = await _unitOfWork.Repository<EmailTemplate>()
            .Query()
            .FirstOrDefaultAsync(t => t.Id == templateId && t.CampaignId == id);

        if (template == null)
        {
            return NotFound(ApiResponse<EmailTemplateDto>.ErrorResponse("Template not found"));
        }

        template.Name = dto.Name;
        template.Subject = dto.Subject;
        template.Body = dto.Body;
        template.IsActive = dto.IsActive;
        template.UpdatedAt = DateTime.UtcNow;

        _unitOfWork.Repository<EmailTemplate>().Update(template);
        await _unitOfWork.SaveChangesAsync();

        var result = new EmailTemplateDto
        {
            Id = template.Id,
            CampaignId = template.CampaignId ?? Guid.Empty,
            Name = template.Name,
            Subject = template.Subject,
            Body = template.Body,
            IsDefault = template.IsDefault,
            IsActive = template.IsActive
        };

        return Ok(ApiResponse<EmailTemplateDto>.SuccessResponse(result));
    }

    /// <summary>
    /// Set a template as default
    /// </summary>
    [HttpPost("{id:guid}/templates/{templateId:guid}/set-default")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,Supervisor")]
    public async Task<ActionResult<ApiResponse<bool>>> SetDefaultTemplate(Guid id, Guid templateId)
    {
        // Get all templates for this campaign
        var templates = await _unitOfWork.Repository<EmailTemplate>()
            .FindAsync(t => t.CampaignId == id);

        foreach (var t in templates)
        {
            t.IsDefault = (t.Id == templateId);
            t.UpdatedAt = DateTime.UtcNow;
            _unitOfWork.Repository<EmailTemplate>().Update(t);
        }

        await _unitOfWork.SaveChangesAsync();

        return Ok(ApiResponse<bool>.SuccessResponse(true));
    }

    /// <summary>
    /// Delete an email template
    /// </summary>
    [HttpDelete("{id:guid}/templates/{templateId:guid}")]
    [Authorize(Roles = "SuperAdmin,SubAdmin,Supervisor")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteTemplate(Guid id, Guid templateId)
    {
        var template = await _unitOfWork.Repository<EmailTemplate>()
            .Query()
            .FirstOrDefaultAsync(t => t.Id == templateId && t.CampaignId == id);

        if (template == null)
        {
            return NotFound(ApiResponse<bool>.ErrorResponse("Template not found"));
        }

        _unitOfWork.Repository<EmailTemplate>().Remove(template);
        await _unitOfWork.SaveChangesAsync();

        return Ok(ApiResponse<bool>.SuccessResponse(true));
    }

    #endregion

    #region Lead History

    /// <summary>
    /// Get disposition history for a lead (by phone/email across all campaigns in tenant)
    /// </summary>
    [HttpGet("{campaignId:guid}/leads/{leadId:guid}/history")]
    [AllowAnonymous] // Allow agents to access via CTI popup
    public async Task<ActionResult<ApiResponse<List<LeadHistoryDto>>>> GetLeadHistory(Guid campaignId, Guid leadId)
    {
        var projectId = await GetCurrentProjectIdAsync();
        if (projectId == null)
        {
            return BadRequest(ApiResponse<List<LeadHistoryDto>>.ErrorResponse("Project context required"));
        }

        // Get the lead
        var lead = await _unitOfWork.Repository<CampaignLead>()
            .Query()
            .Include(l => l.Campaign)
            .FirstOrDefaultAsync(l => l.Id == leadId);

        if (lead == null)
        {
            return NotFound(ApiResponse<List<LeadHistoryDto>>.ErrorResponse("Lead not found"));
        }

        var allHistory = new List<LeadHistoryDto>();
        var campaignName = lead.Campaign?.Name ?? "Current Campaign";

        // 1. Get disposition history for this lead
        var leadHistory = await _unitOfWork.Repository<LeadDisposition>()
            .Query()
            .Include(d => d.DisposedBy)
            .Include(d => d.Lead)
            .ThenInclude(l => l!.Campaign)
            .Where(d => d.LeadId == leadId)
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync();

        allHistory.AddRange(leadHistory.Select(h => new LeadHistoryDto
        {
            Id = h.Id,
            DispositionCode = h.DispositionCode,
            SubDispositionCode = h.SubDispositionCode,
            Comments = h.Comments,
            CallbackDateTime = h.CallbackDateTime,
            DisposedByName = h.DisposedBy != null ? $"{h.DisposedBy.FirstName} {h.DisposedBy.LastName}" : "System",
            CreatedAt = h.CreatedAt,
            CampaignName = h.Lead?.Campaign?.Name ?? campaignName,
            LogType = "Disposition"
        }));

        // 2. Get scheduler logs for this lead
        var schedulerLogs = await _unitOfWork.Repository<SchedulerLog>()
            .Query()
            .Where(s => s.LeadId == leadId)
            .OrderByDescending(s => s.CreatedAt)
            .Take(20)
            .ToListAsync();

        allHistory.AddRange(schedulerLogs.Select(s => new LeadHistoryDto
        {
            Id = s.Id,
            DispositionCode = s.Channel,
            SubDispositionCode = s.Status,
            Comments = s.Message ?? s.Details,
            DisposedByName = "Scheduler",
            CreatedAt = s.CreatedAt,
            CampaignName = campaignName,
            LogType = "SchedulerLog"
        }));

        // 3. Try to find other leads with same phone or email in other campaigns (same tenant)
        string? leadPhone = null;
        string? leadEmail = null;
        
        if (!string.IsNullOrEmpty(lead.Data))
        {
            try
            {
                var leadData = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object?>>(lead.Data);
                if (leadData != null)
                {
                    // Find phone
                    var phoneFields = new[] { "Phone", "phone", "PhoneNumber", "phone_number", "Mobile", "mobile", "ContactPhone", "contact_phone" };
                    foreach (var field in phoneFields)
                    {
                        if (leadData.TryGetValue(field, out var val) && val != null)
                        {
                            leadPhone = val is System.Text.Json.JsonElement je ? je.GetString() : val.ToString();
                            if (!string.IsNullOrEmpty(leadPhone)) break;
                        }
                    }
                    
                    // Find email
                    var emailFields = new[] { "Email", "email", "EmailAddress", "email_address", "Email_Id", "email_id" };
                    foreach (var field in emailFields)
                    {
                        if (leadData.TryGetValue(field, out var val) && val != null)
                        {
                            leadEmail = val is System.Text.Json.JsonElement je ? je.GetString() : val.ToString();
                            if (!string.IsNullOrEmpty(leadEmail)) break;
                        }
                    }
                }
            }
            catch { }
        }

        // Find leads in other campaigns with same phone/email
        if (!string.IsNullOrEmpty(leadPhone) || !string.IsNullOrEmpty(leadEmail))
        {
            var otherLeads = await _unitOfWork.Repository<CampaignLead>()
                .Query()
                .Include(l => l.Campaign)
                .Where(l => l.Id != leadId && l.Campaign!.ProjectId == projectId)
                .ToListAsync();

            var matchingLeadIds = new List<Guid>();
            foreach (var otherLead in otherLeads)
            {
                if (string.IsNullOrEmpty(otherLead.Data)) continue;
                
                try
                {
                    var otherData = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object?>>(otherLead.Data);
                    if (otherData == null) continue;
                    
                    bool matches = false;
                    
                    // Check phone match
                    if (!string.IsNullOrEmpty(leadPhone))
                    {
                        var phoneFields = new[] { "Phone", "phone", "PhoneNumber", "phone_number", "Mobile", "mobile" };
                        foreach (var field in phoneFields)
                        {
                            if (otherData.TryGetValue(field, out var val) && val != null)
                            {
                                var otherPhone = val is System.Text.Json.JsonElement je ? je.GetString() : val.ToString();
                                if (otherPhone == leadPhone) { matches = true; break; }
                            }
                        }
                    }
                    
                    // Check email match
                    if (!matches && !string.IsNullOrEmpty(leadEmail))
                    {
                        var emailFields = new[] { "Email", "email", "EmailAddress", "email_address", "Email_Id", "email_id" };
                        foreach (var field in emailFields)
                        {
                            if (otherData.TryGetValue(field, out var val) && val != null)
                            {
                                var otherEmail = val is System.Text.Json.JsonElement je ? je.GetString() : val.ToString();
                                if (otherEmail?.Equals(leadEmail, StringComparison.OrdinalIgnoreCase) == true) { matches = true; break; }
                            }
                        }
                    }
                    
                    if (matches)
                    {
                        matchingLeadIds.Add(otherLead.Id);
                    }
                }
                catch { }
            }

            // Get disposition history for matching leads
            if (matchingLeadIds.Any())
            {
                var crossCampaignHistory = await _unitOfWork.Repository<LeadDisposition>()
                    .Query()
                    .Include(d => d.DisposedBy)
                    .Include(d => d.Lead)
                    .ThenInclude(l => l!.Campaign)
                    .Where(d => matchingLeadIds.Contains(d.LeadId))
                    .OrderByDescending(d => d.CreatedAt)
                    .ToListAsync();

                allHistory.AddRange(crossCampaignHistory.Select(h => new LeadHistoryDto
                {
                    Id = h.Id,
                    DispositionCode = h.DispositionCode,
                    SubDispositionCode = h.SubDispositionCode,
                    Comments = h.Comments,
                    CallbackDateTime = h.CallbackDateTime,
                    DisposedByName = h.DisposedBy != null ? $"{h.DisposedBy.FirstName} {h.DisposedBy.LastName}" : "System",
                    CreatedAt = h.CreatedAt,
                    CampaignName = h.Lead?.Campaign?.Name ?? "Other Campaign",
                    LogType = "Disposition"
                }));
            }
        }

        // Sort all history by date descending
        var sortedHistory = allHistory.OrderByDescending(h => h.CreatedAt).ToList();

        return Ok(ApiResponse<List<LeadHistoryDto>>.SuccessResponse(sortedHistory));
    }

    #endregion
}

#region DTOs

public class CampaignDispositionDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Guid? ParentId { get; set; }
    public bool IsQualified { get; set; }
    public bool RequiresCallback { get; set; }
    public bool RequiresDateTime { get; set; }
    public Guid? LinkedEmailTemplateId { get; set; }
    public string? LinkedEmailTemplateName { get; set; }
    public bool ClosesLead { get; set; }
    public int DisplayOrder { get; set; }
}

public class CreateCampaignDispositionRequest
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Guid? ParentId { get; set; }
    public bool IsQualified { get; set; }
    public bool RequiresCallback { get; set; }
    public bool RequiresDateTime { get; set; }
    public bool ClosesLead { get; set; }
    public int DisplayOrder { get; set; }
    public string? LinkedEmailTemplateId { get; set; }
}

public class UpdateDispositionRequest
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsQualified { get; set; }
    public bool RequiresCallback { get; set; }
    public bool RequiresDateTime { get; set; }
    public bool ClosesLead { get; set; }
    public int DisplayOrder { get; set; }
    public string? LinkedEmailTemplateId { get; set; }
}

public class UpdateScriptRequest
{
    public string? Script { get; set; }
}

public class EmailTemplateDto
{
    public Guid Id { get; set; }
    public Guid? CampaignId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
}

public class CreateTemplateRequest
{
    public string Name { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
}

public class LeadHistoryDto
{
    public Guid Id { get; set; }
    public string DispositionCode { get; set; } = string.Empty;
    public string? SubDispositionCode { get; set; }
    public string? Comments { get; set; }
    public DateTime? CallbackDateTime { get; set; }
    public string DisposedByName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string? CampaignName { get; set; }
    public string LogType { get; set; } = "Disposition"; // Disposition, SchedulerLog
}

#endregion
