using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using EmailManagementAPI.Services;

namespace EmailManagementAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Manager")]
    public class SchedulerController : ControllerBase
    {
        private readonly ILogger<SchedulerController> _logger;

        public SchedulerController(ILogger<SchedulerController> logger)
        {
            _logger = logger;
        }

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
    }

    public class SchedulerStatusDto
    {
        public bool IsEnabled { get; set; }
        public int IntervalSeconds { get; set; }
        public DateTime? LastRunTime { get; set; }
        public string LastRunStatus { get; set; } = "";
    }

    public class SetIntervalRequest
    {
        public int IntervalSeconds { get; set; }
    }
}
