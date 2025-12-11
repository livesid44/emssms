using System.ComponentModel.DataAnnotations;

namespace CampaignManager.Shared.Models;

/// <summary>
/// Authentication type for a tenant
/// </summary>
public enum AuthenticationType
{
    Password = 0,
    SAML = 1,
    LDAP = 2
}

/// <summary>
/// Represents a tenant/project in the multi-tenant system
/// </summary>
public class Project
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    // Timezone setting
    [MaxLength(100)]
    public string TimeZoneId { get; set; } = "UTC";

    // Authentication settings
    public AuthenticationType AuthenticationType { get; set; } = AuthenticationType.Password;
    
    // Two-Factor Authentication
    public bool Enable2FA { get; set; } = false;
    
    // LDAP Configuration
    [MaxLength(500)]
    public string? LdapServer { get; set; }
    
    public int? LdapPort { get; set; }
    
    [MaxLength(500)]
    public string? LdapBaseDn { get; set; }
    
    [MaxLength(200)]
    public string? LdapBindUser { get; set; }
    
    [MaxLength(500)]
    public string? LdapBindPassword { get; set; }
    
    public bool LdapUseSsl { get; set; } = true;
    
    // SAML Configuration
    [MaxLength(1000)]
    public string? SamlEntityId { get; set; }
    
    [MaxLength(1000)]
    public string? SamlMetadataUrl { get; set; }
    
    [MaxLength(1000)]
    public string? SamlSsoUrl { get; set; }
    
    [MaxLength(5000)]
    public string? SamlCertificate { get; set; }
    
    // Compliance Requirements
    public bool ComplianceHipaa { get; set; } = false;
    public bool ComplianceGdpr { get; set; } = false;
    public bool ComplianceDpdpa { get; set; } = false;
    
    [MaxLength(2000)]
    public string? ComplianceNotes { get; set; }
    
    // Encryption Configuration
    public bool EnableDataEncryption { get; set; } = false;
    
    [MaxLength(500)]
    public string? EncryptionKey { get; set; }
    
    [MaxLength(100)]
    public string? EncryptionAlgorithm { get; set; } = "AES-256";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    // Navigation properties
    public virtual License? License { get; set; }
    public virtual ICollection<User> Users { get; set; } = new List<User>();
    public virtual ICollection<Campaign> Campaigns { get; set; } = new List<Campaign>();
}
