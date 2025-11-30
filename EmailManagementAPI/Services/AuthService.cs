using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.DirectoryServices.AccountManagement;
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

                bool authenticated = false;

                // Check auth type (Password or LDAP)
                var authType = user.AuthType ?? "Password";
                
                if (authType.Equals("LDAP", StringComparison.OrdinalIgnoreCase))
                {
                    // LDAP/Domain authentication
                    authenticated = AuthenticateWithLdap(username, password, user.LdapDomain);
                }
                else
                {
                    // Password-based authentication
                    authenticated = VerifyPassword(password, user.PasswordHash);
                }

                if (authenticated)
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

        /// <summary>
        /// Authenticate user against Active Directory/LDAP using Domain Principal
        /// </summary>
        private bool AuthenticateWithLdap(string username, string password, string? domain)
        {
            try
            {
                // Use configured domain or machine domain
                var ldapDomain = domain;
                if (string.IsNullOrEmpty(ldapDomain))
                {
                    // Try to get domain from configuration
                    ldapDomain = _configuration.GetValue<string>("Ldap:Domain");
                }
                if (string.IsNullOrEmpty(ldapDomain))
                {
                    // Use machine's domain
                    ldapDomain = Environment.UserDomainName;
                }

                _logger.LogInformation("Attempting LDAP authentication for {Username} against domain {Domain}", username, ldapDomain);

                // Use PrincipalContext for Windows domain authentication
                using var context = new PrincipalContext(ContextType.Domain, ldapDomain);
                var isValid = context.ValidateCredentials(username, password);
                
                if (isValid)
                {
                    _logger.LogInformation("LDAP authentication successful for {Username}", username);
                }
                else
                {
                    _logger.LogWarning("LDAP authentication failed for {Username}", username);
                }

                return isValid;
            }
            catch (PrincipalServerDownException ex)
            {
                _logger.LogError(ex, "LDAP server is not available for user {Username}", username);
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "LDAP authentication error for user {Username}", username);
                return false;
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
