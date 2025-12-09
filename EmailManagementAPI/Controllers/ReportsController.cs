using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using EmailManagementAPI.DTOs;
using EmailManagementAPI.Services;

namespace EmailManagementAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class ReportsController : ControllerBase
    {
        private readonly DatabaseService _dbService;
        private readonly ILogger<ReportsController> _logger;

        public ReportsController(DatabaseService dbService, ILogger<ReportsController> logger)
        {
            _dbService = dbService;
            _logger = logger;
        }

        // GET: api/Reports/ageing
        [HttpGet("ageing")]
        public async Task<IActionResult> GetAgeingReport([FromQuery] DateTime? startDate, [FromQuery] DateTime? endDate, [FromQuery] int? agentId)
        {
            try
            {
                var report = await _dbService.GetAgeingReportAsync(startDate, endDate, agentId);
                return Ok(report);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting ageing report");
                return StatusCode(500, "Error retrieving ageing report");
            }
        }

        // GET: api/Reports/interaction-logs/{interactionId}
        [HttpGet("interaction-logs/{interactionId}")]
        public async Task<IActionResult> GetInteractionLogs(string interactionId)
        {
            try
            {
                var logs = await _dbService.GetInteractionLogsAsync(interactionId);
                return Ok(logs);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting interaction logs for {Id}", interactionId);
                return StatusCode(500, "Error retrieving interaction logs");
            }
        }

        // GET: api/Reports/tickets
        [HttpGet("tickets")]
        public async Task<IActionResult> GetTicketReport([FromQuery] DateTime? startDate, [FromQuery] DateTime? endDate, 
            [FromQuery] string? status, [FromQuery] int? agentId, [FromQuery] int? dispositionId)
        {
            try
            {
                var report = await _dbService.GetTicketReportAsync(startDate, endDate, status, agentId, dispositionId);
                return Ok(report);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting ticket report");
                return StatusCode(500, "Error retrieving ticket report");
            }
        }
    }
}
