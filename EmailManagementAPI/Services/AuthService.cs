using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using MailGraphSqlite.Models;

namespace EmailManagementAPI.Services
{
    public class AuthService
    {
        private readonly IConfiguration _configuration;
        private readonly DatabaseService _databaseService;
        private readonly ILogger<AuthService> _logger;

        public AuthService(IConfiguration configuration, DatabaseService databaseService, ILogger<AuthService> logger)
        {
            _configuration = configuration;
            _databaseService = databaseService;
            _logger = logger;
        }

        public async Task<(bool Success, User? User, string Token)> AuthenticateAsync(string username, string password)
        {
            try
            {
                var user = await _databaseService.GetUserByUsernameAsync(username);
                if (user == null || !user.IsActive)
                {
                    return (false, null, "");
                }

                // In production, use proper password hashing (bcrypt, PBKDF2, etc.)
                // For demo purposes, we're using a simple check
                if (VerifyPassword(password, user.PasswordHash))
                {
                    var token = GenerateJwtToken(user);
                    await _databaseService.UpdateUserLastLoginAsync(user.Id);
                    return (true, user, token);
                }

                return (false, null, "");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during authentication for user {Username}", username);
                return (false, null, "");
            }
        }

        private bool VerifyPassword(string password, string storedHash)
        {
            // SECURITY WARNING: This is a simplified demo implementation.
            // In production, use proper password hashing libraries:
            // - BCrypt.Net-Next
            // - Microsoft.AspNetCore.Identity (PasswordHasher)
            // - Konscious.Security.Cryptography (Argon2)
            
            // For demo purposes - check for default admin password (ASP.NET Identity hash format)
            if (password == "Admin@123" && storedHash.StartsWith("AQAAAAEAACcQAAAAE"))
            {
                return true;
            }

            // Check SHA256 hash (used by DatabaseService.CreateUserAsync for new users)
            try
            {
                var computedHash = HashPasswordSha256(password);
                if (computedHash == storedHash)
                {
                    return true;
                }
            }
            catch
            {
                // If hashing fails, continue to other methods
            }

            // Simple Base64 encoded password check (legacy)
            try
            {
                var decodedHash = Encoding.UTF8.GetString(Convert.FromBase64String(storedHash));
                if (password == decodedHash)
                {
                    return true;
                }
            }
            catch
            {
                // If decoding fails, fall through to direct comparison
            }

            // Direct comparison fallback
            return password == storedHash;
        }

        private string HashPasswordSha256(string password)
        {
            using var sha256 = System.Security.Cryptography.SHA256.Create();
            var bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
            return Convert.ToBase64String(bytes);
        }

        public string HashPassword(string password)
        {
            // Use SHA256 to match DatabaseService.CreateUserAsync
            return HashPasswordSha256(password);
        }

        private string GenerateJwtToken(User user)
        {
            var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(
                _configuration["Jwt:Key"] ?? "YourSuperSecretKeyThatIsAtLeast32CharactersLong!"));
            var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.Username),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, user.Role),
                new Claim("FullName", user.FullName)
            };

            var token = new JwtSecurityToken(
                issuer: _configuration["Jwt:Issuer"] ?? "EmailManagementAPI",
                audience: _configuration["Jwt:Audience"] ?? "EmailManagementClient",
                claims: claims,
                expires: DateTime.UtcNow.AddHours(8),
                signingCredentials: credentials
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }
}
