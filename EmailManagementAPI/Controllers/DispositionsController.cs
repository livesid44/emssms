using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using EmailManagementAPI.Services;
using EmailManagementAPI.DTOs;

namespace EmailManagementAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class DispositionsController : ControllerBase
    {
        private readonly DatabaseService _db;
        private readonly ILogger<DispositionsController> _logger;

        public DispositionsController(DatabaseService db, ILogger<DispositionsController> logger)
        {
            _db = db;
            _logger = logger;
        }

        // GET: api/Dispositions
        [HttpGet]
        public async Task<IActionResult> GetDispositions([FromQuery] bool activeOnly = false)
        {
            try
            {
                var dispositions = await _db.GetDispositionsAsync(activeOnly);
                return Ok(dispositions);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting dispositions");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        // GET: api/Dispositions/5
        [HttpGet("{id}")]
        public async Task<IActionResult> GetDisposition(int id)
        {
            try
            {
                var disposition = await _db.GetDispositionByIdAsync(id);
                if (disposition == null)
                    return NotFound();
                return Ok(disposition);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting disposition {Id}", id);
                return StatusCode(500, new { error = ex.Message });
            }
        }

        // POST: api/Dispositions
        [HttpPost]
        [Authorize(Roles = "Manager")]
        public async Task<IActionResult> CreateDisposition([FromBody] DispositionDto dto)
        {
            try
            {
                var id = await _db.CreateDispositionAsync(dto);
                return Ok(new { id });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating disposition");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        // PUT: api/Dispositions/5
        [HttpPut("{id}")]
        [Authorize(Roles = "Manager")]
        public async Task<IActionResult> UpdateDisposition(int id, [FromBody] DispositionDto dto)
        {
            try
            {
                dto.Id = id;
                await _db.UpdateDispositionAsync(dto);
                return Ok(new { success = true });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating disposition {Id}", id);
                return StatusCode(500, new { error = ex.Message });
            }
        }

        // DELETE: api/Dispositions/5
        [HttpDelete("{id}")]
        [Authorize(Roles = "Manager")]
        public async Task<IActionResult> DeleteDisposition(int id)
        {
            try
            {
                await _db.DeleteDispositionAsync(id);
                return Ok(new { success = true });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting disposition {Id}", id);
                return StatusCode(500, new { error = ex.Message });
            }
        }

        // GET: api/Dispositions/5/subdispositions
        [HttpGet("{dispositionId}/subdispositions")]
        public async Task<IActionResult> GetSubDispositions(int dispositionId, [FromQuery] bool activeOnly = false)
        {
            try
            {
                var subDispositions = await _db.GetSubDispositionsAsync(dispositionId, activeOnly);
                return Ok(subDispositions);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting sub-dispositions for {DispositionId}", dispositionId);
                return StatusCode(500, new { error = ex.Message });
            }
        }

        // POST: api/Dispositions/subdispositions
        [HttpPost("subdispositions")]
        [Authorize(Roles = "Manager")]
        public async Task<IActionResult> CreateSubDisposition([FromBody] SubDispositionDto dto)
        {
            try
            {
                var id = await _db.CreateSubDispositionAsync(dto);
                return Ok(new { id });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating sub-disposition");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        // PUT: api/Dispositions/subdispositions/5
        [HttpPut("subdispositions/{id}")]
        [Authorize(Roles = "Manager")]
        public async Task<IActionResult> UpdateSubDisposition(int id, [FromBody] SubDispositionDto dto)
        {
            try
            {
                dto.Id = id;
                await _db.UpdateSubDispositionAsync(dto);
                return Ok(new { success = true });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating sub-disposition {Id}", id);
                return StatusCode(500, new { error = ex.Message });
            }
        }

        // DELETE: api/Dispositions/subdispositions/5
        [HttpDelete("subdispositions/{id}")]
        [Authorize(Roles = "Manager")]
        public async Task<IActionResult> DeleteSubDisposition(int id)
        {
            try
            {
                await _db.DeleteSubDispositionAsync(id);
                return Ok(new { success = true });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting sub-disposition {Id}", id);
                return StatusCode(500, new { error = ex.Message });
            }
        }
    }
}
