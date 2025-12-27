using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using EmailManagementAPI.Services;
using EmailManagementAPI.DTOs;

namespace EmailManagementAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Manager")]
    public class UsersController : ControllerBase
    {
        private readonly DatabaseService _databaseService;
        private readonly ILogger<UsersController> _logger;

        public UsersController(DatabaseService databaseService, ILogger<UsersController> logger)
        {
            _databaseService = databaseService;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> GetAllUsers([FromQuery] string? search = null)
        {
            try
            {
                var users = await _databaseService.GetAllUsersAsync(search);
                return Ok(users);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting users");
                return StatusCode(500, new { message = "Error retrieving users" });
            }
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetUser(int id)
        {
            try
            {
                var user = await _databaseService.GetUserByIdAsync(id);
                if (user == null)
                    return NotFound(new { message = "User not found" });
                return Ok(user);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting user {UserId}", id);
                return StatusCode(500, new { message = "Error retrieving user" });
            }
        }

        [HttpPost]
        public async Task<IActionResult> CreateUser([FromBody] CreateUserRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request.Username) || string.IsNullOrEmpty(request.Password))
                    return BadRequest(new { message = "Username and password are required" });

                var existingUser = await _databaseService.GetUserByUsernameAsync(request.Username);
                if (existingUser != null)
                    return BadRequest(new { message = "Username already exists" });

                var userId = await _databaseService.CreateUserAsync(request);
                return Ok(new { id = userId, message = "User created successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating user");
                return StatusCode(500, new { message = "Error creating user" });
            }
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateUser(int id, [FromBody] UpdateUserRequest request)
        {
            try
            {
                var user = await _databaseService.GetUserByIdAsync(id);
                if (user == null)
                    return NotFound(new { message = "User not found" });

                await _databaseService.UpdateUserAsync(id, request);
                return Ok(new { message = "User updated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating user {UserId}", id);
                return StatusCode(500, new { message = "Error updating user" });
            }
        }

        [HttpPost("{id}/reset-password")]
        public async Task<IActionResult> ResetPassword(int id, [FromBody] ResetPasswordRequest request)
        {
            try
            {
                var user = await _databaseService.GetUserByIdAsync(id);
                if (user == null)
                    return NotFound(new { message = "User not found" });

                await _databaseService.ResetUserPasswordAsync(id, request.NewPassword);
                return Ok(new { message = "Password reset successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error resetting password for user {UserId}", id);
                return StatusCode(500, new { message = "Error resetting password" });
            }
        }

        [HttpPost("{id}/unlock")]
        public async Task<IActionResult> UnlockUser(int id)
        {
            try
            {
                var user = await _databaseService.GetUserByIdAsync(id);
                if (user == null)
                    return NotFound(new { message = "User not found" });

                await _databaseService.UnlockUserAsync(id);
                return Ok(new { message = "User unlocked successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error unlocking user {UserId}", id);
                return StatusCode(500, new { message = "Error unlocking user" });
            }
        }

        [HttpPost("{id}/toggle-active")]
        public async Task<IActionResult> ToggleActive(int id)
        {
            try
            {
                var user = await _databaseService.GetUserByIdAsync(id);
                if (user == null)
                    return NotFound(new { message = "User not found" });

                await _databaseService.ToggleUserActiveAsync(id);
                return Ok(new { message = "User status updated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error toggling active status for user {UserId}", id);
                return StatusCode(500, new { message = "Error updating user status" });
            }
        }

        /// <summary>
        /// Get all active agents for ticket transfer - available to all authenticated users
        /// </summary>
        [HttpGet("agents")]
        [Authorize] // Override class-level Manager restriction - any authenticated user can access
        public async Task<IActionResult> GetAgents()
        {
            try
            {
                var users = await _databaseService.GetAllUsersAsync(null);
                // Filter to only active users
                var agents = users.Where(u => u.IsActive).Select(u => new UserDto
                {
                    Id = u.Id,
                    Username = u.Username,
                    FullName = u.FullName,
                    Email = u.Email,
                    Role = u.Role,
                    IsActive = u.IsActive
                }).ToList();
                return Ok(agents);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting agents");
                return StatusCode(500, new { message = "Error retrieving agents" });
            }
        }
    }
}
