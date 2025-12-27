using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using EmailManagementAPI.Services;
using EmailManagementAPI.DTOs;

namespace EmailManagementAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class ForwardEmailsController : ControllerBase
    {
        private readonly DatabaseService _dbService;
        private readonly ILogger<ForwardEmailsController> _logger;

        public ForwardEmailsController(DatabaseService dbService, ILogger<ForwardEmailsController> logger)
        {
            _dbService = dbService;
            _logger = logger;
        }

        // GET: api/ForwardEmails
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            try
            {
                var forwardEmails = await _dbService.GetAllForwardEmailsAsync();
                return Ok(forwardEmails);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting forward emails");
                return StatusCode(500, "Error getting forward emails");
            }
        }

        // GET: api/ForwardEmails/active
        [HttpGet("active")]
        public async Task<IActionResult> GetActive()
        {
            try
            {
                var forwardEmails = await _dbService.GetActiveForwardEmailsAsync();
                return Ok(forwardEmails);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting active forward emails");
                return StatusCode(500, "Error getting active forward emails");
            }
        }

        // GET: api/ForwardEmails/{id}
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            try
            {
                var forwardEmail = await _dbService.GetForwardEmailByIdAsync(id);
                if (forwardEmail == null)
                    return NotFound();
                return Ok(forwardEmail);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting forward email {Id}", id);
                return StatusCode(500, "Error getting forward email");
            }
        }

        // POST: api/ForwardEmails
        [HttpPost]
        [Authorize(Roles = "Manager")]
        public async Task<IActionResult> Create([FromBody] CreateForwardEmailRequest request)
        {
            try
            {
                var username = User.Identity?.Name ?? "System";
                var id = await _dbService.CreateForwardEmailAsync(request, username);
                return Ok(new { id, message = "Forward email created successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating forward email");
                return StatusCode(500, "Error creating forward email");
            }
        }

        // PUT: api/ForwardEmails/{id}
        [HttpPut("{id}")]
        [Authorize(Roles = "Manager")]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateForwardEmailRequest request)
        {
            try
            {
                var username = User.Identity?.Name ?? "System";
                await _dbService.UpdateForwardEmailAsync(id, request, username);
                return Ok(new { message = "Forward email updated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating forward email {Id}", id);
                return StatusCode(500, "Error updating forward email");
            }
        }

        // DELETE: api/ForwardEmails/{id}
        [HttpDelete("{id}")]
        [Authorize(Roles = "Manager")]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                await _dbService.DeleteForwardEmailAsync(id);
                return Ok(new { message = "Forward email deleted successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting forward email {Id}", id);
                return StatusCode(500, "Error deleting forward email");
            }
        }
    }
}
