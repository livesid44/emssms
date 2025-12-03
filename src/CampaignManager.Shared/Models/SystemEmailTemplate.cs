using System.ComponentModel.DataAnnotations;

namespace CampaignManager.Shared.Models;

/// <summary>
/// System-level email templates for platform operations (forgot password, welcome, 2FA, etc.)
/// </summary>
public class SystemEmailTemplate
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    [MaxLength(100)]
    public string TemplateKey { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    public string Subject { get; set; } = string.Empty;

    /// <summary>
    /// HTML body with placeholders like {{UserName}}, {{OTP}}, {{ResetLink}}, etc.
    /// </summary>
    [Required]
    public string Body { get; set; } = string.Empty;

    /// <summary>
    /// Available placeholders for this template (comma-separated)
    /// </summary>
    [MaxLength(1000)]
    public string AvailablePlaceholders { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }
}

/// <summary>
/// Standard template keys for system emails
/// </summary>
public static class SystemTemplateKeys
{
    public const string ForgotPassword = "forgot_password";
    public const string WelcomeUser = "welcome_user";
    public const string ProjectOnboarding = "project_onboarding";
    public const string TwoFactorOtp = "two_factor_otp";
    public const string PasswordChanged = "password_changed";
    public const string AccountLocked = "account_locked";
    public const string NewUserInvite = "new_user_invite";
    public const string LicenseExpiring = "license_expiring";
}
