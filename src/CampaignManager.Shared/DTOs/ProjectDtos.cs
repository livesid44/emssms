using CampaignManager.Shared.Models;

namespace CampaignManager.Shared.DTOs;

public class ProjectDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public string? TimeZoneId { get; set; }
    public AuthenticationType AuthenticationType { get; set; }
    public bool Enable2FA { get; set; }
    
    // LDAP settings
    public string? LdapServer { get; set; }
    public int? LdapPort { get; set; }
    public string? LdapBaseDn { get; set; }
    public string? LdapBindUser { get; set; }
    public string? LdapBindPassword { get; set; }
    public bool LdapUseSsl { get; set; }
    
    // SAML settings
    public string? SamlEntityId { get; set; }
    public string? SamlMetadataUrl { get; set; }
    public string? SamlSsoUrl { get; set; }
    public string? SamlCertificate { get; set; }
    
    public DateTime CreatedAt { get; set; }
    public LicenseDto? License { get; set; }
    public int UserCount { get; set; }
    public int CampaignCount { get; set; }
}

public class CreateProjectRequest
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? TimeZoneId { get; set; } = "UTC";
    public int AuthenticationType { get; set; } = 0;
    public bool Enable2FA { get; set; } = false;
    public int MaxUsers { get; set; }
    public int MaxCampaigns { get; set; }
    public DateTime LicenseExpiryDate { get; set; }
}

public class UpdateProjectRequest
{
    public string? Name { get; set; }
    public string? Description { get; set; }
    public string? TimeZoneId { get; set; }
    public int? AuthenticationType { get; set; }
    public bool? Enable2FA { get; set; }
    public bool? IsActive { get; set; }
}

public class LicenseDto
{
    public Guid Id { get; set; }
    public string LicenseKey { get; set; } = string.Empty;
    public int MaxUsers { get; set; }
    public int MaxCampaigns { get; set; }
    public DateTime ExpiryDate { get; set; }
    public bool IsActivated { get; set; }
    public DateTime? ActivatedAt { get; set; }
}
