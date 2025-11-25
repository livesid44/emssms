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
    public class DashboardController : ControllerBase
    {
        private readonly DatabaseService _databaseService;
        private readonly ILogger<DashboardController> _logger;

        public DashboardController(DatabaseService databaseService, ILogger<DashboardController> logger)
        {
            _databaseService = databaseService;
            _logger = logger;
        }

        [HttpGet("summary")]
        public async Task<IActionResult> GetDashboardSummary(
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] int? emailConfigId = null)
        {
            try
            {
                var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
                var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");

                // Agents only see their own data
                int? agentFilter = null;
                if (userRole == "Agent")
                {
                    agentFilter = userId;
                }

                var summary = await _databaseService.GetDashboardSummaryAsync(agentFilter, startDate, endDate, emailConfigId);
                return Ok(summary);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving dashboard summary");
                return StatusCode(500, new { message = "An error occurred while retrieving dashboard data" });
            }
        }

        [HttpGet("status-counts")]
        public async Task<IActionResult> GetStatusCounts(
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] int? emailConfigId = null)
        {
            try
            {
                var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
                var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");

                int? agentFilter = null;
                if (userRole == "Agent")
                {
                    agentFilter = userId;
                }

                var counts = await _databaseService.GetStatusCountsAsync(agentFilter, startDate, endDate, emailConfigId);
                return Ok(counts);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving status counts");
                return StatusCode(500, new { message = "An error occurred while retrieving status counts" });
            }
        }

        [HttpGet("trend/{period}")]
        public async Task<IActionResult> GetTrend(
            string period,
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] int? emailConfigId = null)
        {
            try
            {
                if (!new[] { "day", "week", "month" }.Contains(period.ToLower()))
                {
                    return BadRequest(new { message = "Invalid period. Use 'day', 'week', or 'month'" });
                }

                var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
                var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");

                int? agentFilter = null;
                if (userRole == "Agent")
                {
                    agentFilter = userId;
                }

                var trend = await _databaseService.GetTrendDataAsync(period.ToLower(), agentFilter, startDate, endDate, emailConfigId);
                return Ok(trend);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving trend data");
                return StatusCode(500, new { message = "An error occurred while retrieving trend data" });
            }
        }

        [HttpGet("agent-performance")]
        [Authorize(Roles = "Manager")]
        public async Task<IActionResult> GetAgentPerformance(
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] int? emailConfigId = null)
        {
            try
            {
                var performance = await _databaseService.GetAgentPerformanceAsync(startDate, endDate, emailConfigId);
                return Ok(performance);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving agent performance");
                return StatusCode(500, new { message = "An error occurred while retrieving agent performance" });
            }
        }

        [HttpGet("disposition-stats")]
        public async Task<IActionResult> GetDispositionStats(
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] int? emailConfigId = null)
        {
            try
            {
                var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
                var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");

                int? agentFilter = null;
                if (userRole == "Agent")
                {
                    agentFilter = userId;
                }

                var stats = await _databaseService.GetDispositionStatsAsync(agentFilter, startDate, endDate, emailConfigId);
                return Ok(stats);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving disposition stats");
                return StatusCode(500, new { message = "An error occurred while retrieving disposition stats" });
            }
        }

        [HttpGet("email-configs")]
        public async Task<IActionResult> GetEmailConfigurations()
        {
            try
            {
                var configs = await _databaseService.GetEmailConfigurationsAsync();
                return Ok(configs);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving email configurations");
                return StatusCode(500, new { message = "An error occurred while retrieving email configurations" });
            }
        }

        [HttpGet("agents")]
        [Authorize(Roles = "Manager")]
        public async Task<IActionResult> GetAgents()
        {
            try
            {
                var agents = await _databaseService.GetAgentsAsync();
                return Ok(agents.Select(a => new { a.Id, a.FullName, a.Email }));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving agents");
                return StatusCode(500, new { message = "An error occurred while retrieving agents" });
            }
        }
    }
}
