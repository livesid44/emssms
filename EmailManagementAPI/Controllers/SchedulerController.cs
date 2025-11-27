using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using EmailManagementAPI.Services;
using EmailManagementAPI.DTOs;

namespace EmailManagementAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Manager")]
    public class SchedulerController : ControllerBase
    {
        private readonly ILogger<SchedulerController> _logger;
        private readonly AutoAssignmentBackgroundService? _autoAssignService;

        public SchedulerController(ILogger<SchedulerController> logger, IServiceProvider serviceProvider)
        {
            _logger = logger;
            // Get the auto-assignment service if registered
            _autoAssignService = serviceProvider.GetServices<IHostedService>()
                .OfType<AutoAssignmentBackgroundService>()
                .FirstOrDefault();
        }

        // ============== EMAIL POLLING (INCOMING) ==============
        
        [HttpGet("status")]
        public ActionResult<SchedulerStatusDto> GetStatus()
        {
            var service = EmailPollingBackgroundService.Instance;
            if (service == null)
            {
                return Ok(new SchedulerStatusDto
                {
                    IsEnabled = false,
                    IntervalSeconds = 300,
                    LastRunTime = null,
                    LastRunStatus = "Service not initialized"
                });
            }

            return Ok(new SchedulerStatusDto
            {
                IsEnabled = service.IsEnabled,
                IntervalSeconds = service.PollingIntervalSeconds,
                LastRunTime = service.LastRunTime,
                LastRunStatus = service.LastRunStatus
            });
        }

        [HttpPost("enable")]
        public async Task<IActionResult> Enable()
        {
            var service = EmailPollingBackgroundService.Instance;
            if (service == null)
            {
                return StatusCode(500, "Service not initialized");
            }

            service.SetEnabled(true);
            await service.SaveSettingsToDatabase();
            _logger.LogInformation("Scheduler enabled by {User}", User.Identity?.Name);
            return Ok(new { message = "Scheduler enabled" });
        }

        [HttpPost("disable")]
        public async Task<IActionResult> Disable()
        {
            var service = EmailPollingBackgroundService.Instance;
            if (service == null)
            {
                return StatusCode(500, "Service not initialized");
            }

            service.SetEnabled(false);
            await service.SaveSettingsToDatabase();
            _logger.LogInformation("Scheduler disabled by {User}", User.Identity?.Name);
            return Ok(new { message = "Scheduler disabled" });
        }

        [HttpPost("interval")]
        public async Task<IActionResult> SetInterval([FromBody] SetIntervalRequest request)
        {
            var service = EmailPollingBackgroundService.Instance;
            if (service == null)
            {
                return StatusCode(500, "Service not initialized");
            }

            if (request.IntervalSeconds < 60 || request.IntervalSeconds > 3600)
            {
                return BadRequest("Interval must be between 60 and 3600 seconds");
            }

            service.SetInterval(request.IntervalSeconds);
            await service.SaveSettingsToDatabase();
            _logger.LogInformation("Scheduler interval set to {Seconds} by {User}", request.IntervalSeconds, User.Identity?.Name);
            return Ok(new { message = $"Interval set to {request.IntervalSeconds} seconds" });
        }

        [HttpPost("run-now")]
        public async Task<IActionResult> RunNow()
        {
            var service = EmailPollingBackgroundService.Instance;
            if (service == null)
            {
                return StatusCode(500, "Service not initialized");
            }

            _logger.LogInformation("Manual poll triggered by {User}", User.Identity?.Name);
            
            // Run in background
            _ = Task.Run(() => service.TriggerManualPoll());
            
            return Ok(new { message = "Email polling started" });
        }

        // ============== EMAIL SENDING (OUTGOING) ==============

        [HttpGet("sending/status")]
        public ActionResult<SendingSchedulerStatusDto> GetSendingStatus()
        {
            var service = EmailSendingBackgroundService.Instance;
            if (service == null)
            {
                return Ok(new SendingSchedulerStatusDto
                {
                    IsEnabled = false,
                    IntervalSeconds = 60,
                    LastRunTime = null,
                    LastRunStatus = "Service not initialized",
                    LastSentCount = 0,
                    LastFailedCount = 0
                });
            }

            return Ok(new SendingSchedulerStatusDto
            {
                IsEnabled = service.IsEnabled,
                IntervalSeconds = service.SendingIntervalSeconds,
                LastRunTime = service.LastRunTime,
                LastRunStatus = service.LastRunStatus,
                LastSentCount = service.LastSentCount,
                LastFailedCount = service.LastFailedCount
            });
        }

        [HttpPost("sending/enable")]
        public async Task<IActionResult> EnableSending()
        {
            var service = EmailSendingBackgroundService.Instance;
            if (service == null)
            {
                return StatusCode(500, "Sending service not initialized");
            }

            service.SetEnabled(true);
            await service.SaveSettingsToDatabase();
            _logger.LogInformation("Email sending scheduler enabled by {User}", User.Identity?.Name);
            return Ok(new { message = "Sending scheduler enabled" });
        }

        [HttpPost("sending/disable")]
        public async Task<IActionResult> DisableSending()
        {
            var service = EmailSendingBackgroundService.Instance;
            if (service == null)
            {
                return StatusCode(500, "Sending service not initialized");
            }

            service.SetEnabled(false);
            await service.SaveSettingsToDatabase();
            _logger.LogInformation("Email sending scheduler disabled by {User}", User.Identity?.Name);
            return Ok(new { message = "Sending scheduler disabled" });
        }

        [HttpPost("sending/interval")]
        public async Task<IActionResult> SetSendingInterval([FromBody] SetIntervalRequest request)
        {
            var service = EmailSendingBackgroundService.Instance;
            if (service == null)
            {
                return StatusCode(500, "Sending service not initialized");
            }

            if (request.IntervalSeconds < 30 || request.IntervalSeconds > 3600)
            {
                return BadRequest("Interval must be between 30 and 3600 seconds");
            }

            service.SetInterval(request.IntervalSeconds);
            await service.SaveSettingsToDatabase();
            _logger.LogInformation("Sending scheduler interval set to {Seconds} by {User}", request.IntervalSeconds, User.Identity?.Name);
            return Ok(new { message = $"Sending interval set to {request.IntervalSeconds} seconds" });
        }

        [HttpPost("sending/run-now")]
        public async Task<IActionResult> RunSendingNow()
        {
            var service = EmailSendingBackgroundService.Instance;
            if (service == null)
            {
                return StatusCode(500, "Sending service not initialized");
            }

            _logger.LogInformation("Manual email send triggered by {User}", User.Identity?.Name);
            
            // Run in background
            _ = Task.Run(() => service.TriggerManualSend());
            
            return Ok(new { message = "Email sending started" });
        }

        // ============== AUTO-ASSIGNMENT ==============

        [HttpGet("auto-assign/status")]
        public async Task<ActionResult<AutoAssignmentSettingsDto>> GetAutoAssignStatus()
        {
            if (_autoAssignService == null)
            {
                return Ok(new AutoAssignmentSettingsDto
                {
                    IsEnabled = false,
                    MaxTicketsPerAgent = 50,
                    AssignmentLogic = "ROUND_ROBIN",
                    IntervalSeconds = 300,
                    LastRunStatus = "Service not initialized"
                });
            }

            await _autoAssignService.LoadSettingsFromDatabase();

            return Ok(new AutoAssignmentSettingsDto
            {
                IsEnabled = _autoAssignService.IsEnabled,
                IntervalSeconds = _autoAssignService.IntervalSeconds,
                LastRunAt = _autoAssignService.LastRunAt,
                LastRunStatus = _autoAssignService.LastRunStatus,
                MaxTicketsPerAgent = _autoAssignService.MaxTicketsPerAgent,
                ExcludedAgentIds = _autoAssignService.ExcludedAgentIds,
                AssignmentLogic = _autoAssignService.AssignmentLogic
            });
        }

        [HttpPost("auto-assign/enable")]
        public async Task<IActionResult> EnableAutoAssign()
        {
            if (_autoAssignService == null)
            {
                return StatusCode(500, "Auto-assignment service not initialized");
            }

            _autoAssignService.Enable();
            await _autoAssignService.UpdateSettings(null, null, null, null);
            _logger.LogInformation("Auto-assignment enabled by {User}", User.Identity?.Name);
            return Ok(new { message = "Auto-assignment enabled" });
        }

        [HttpPost("auto-assign/disable")]
        public async Task<IActionResult> DisableAutoAssign()
        {
            if (_autoAssignService == null)
            {
                return StatusCode(500, "Auto-assignment service not initialized");
            }

            _autoAssignService.Disable();
            await _autoAssignService.UpdateSettings(null, null, null, null);
            _logger.LogInformation("Auto-assignment disabled by {User}", User.Identity?.Name);
            return Ok(new { message = "Auto-assignment disabled" });
        }

        [HttpPost("auto-assign/settings")]
        public async Task<IActionResult> UpdateAutoAssignSettings([FromBody] UpdateAutoAssignmentRequest request)
        {
            if (_autoAssignService == null)
            {
                return StatusCode(500, "Auto-assignment service not initialized");
            }

            await _autoAssignService.UpdateSettings(
                request.MaxTicketsPerAgent,
                request.ExcludedAgentIds,
                request.AssignmentLogic,
                request.IntervalSeconds
            );

            _logger.LogInformation("Auto-assignment settings updated by {User}", User.Identity?.Name);
            return Ok(new { message = "Settings updated" });
        }

        [HttpPost("auto-assign/run-now")]
        public async Task<IActionResult> RunAutoAssignNow()
        {
            if (_autoAssignService == null)
            {
                return StatusCode(500, "Auto-assignment service not initialized");
            }

            _logger.LogInformation("Manual auto-assignment triggered by {User}", User.Identity?.Name);
            var result = await _autoAssignService.RunNow();
            return Ok(new { message = result });
        }
    }

    public class SchedulerStatusDto
    {
        public bool IsEnabled { get; set; }
        public int IntervalSeconds { get; set; }
        public DateTime? LastRunTime { get; set; }
        public string LastRunStatus { get; set; } = "";
    }

    public class SendingSchedulerStatusDto
    {
        public bool IsEnabled { get; set; }
        public int IntervalSeconds { get; set; }
        public DateTime? LastRunTime { get; set; }
        public string LastRunStatus { get; set; } = "";
        public int LastSentCount { get; set; }
        public int LastFailedCount { get; set; }
    }

    public class SetIntervalRequest
    {
        public int IntervalSeconds { get; set; }
    }
}
