# Campaign Manager - Security Features & Compliance Guide

## Executive Summary

Campaign Manager is designed with security-first principles, implementing industry-standard security controls suitable for enterprise deployment. This document details the security features, compliance capabilities, and best practices for secure deployment.

---

## Table of Contents

1. [Authentication & Authorization](#authentication--authorization)
2. [Multi-Tenant Security](#multi-tenant-security)
3. [Data Encryption](#data-encryption)
4. [Compliance Features](#compliance-features)
5. [API Security](#api-security)
6. [Audit & Logging](#audit--logging)
7. [Infrastructure Security](#infrastructure-security)
8. [Security Checklist](#security-checklist)

---

## Authentication & Authorization

### JWT Token-Based Authentication

Campaign Manager uses JSON Web Tokens (JWT) for stateless, secure authentication.

**Implementation Details:**
- **Token Generation**: Tokens are generated using HMAC-SHA256 algorithm
- **Token Expiration**: Configurable expiration (default: 24 hours)
- **Refresh Tokens**: Support for token refresh without re-authentication
- **Secure Storage**: Tokens stored in browser's secure storage (HttpOnly cookies recommended for production)

**Configuration (appsettings.json):**
```json
{
  "Jwt": {
    "Key": "YourSecureKeyHere-MinLength256Bits",
    "Issuer": "CampaignManager",
    "Audience": "CampaignManagerUsers",
    "ExpirationInHours": 24
  }
}
```

**Security Best Practices:**
- Use a minimum 256-bit key for HMAC-SHA256
- Rotate JWT keys periodically
- Implement token blacklisting for logout
- Use short-lived tokens with refresh mechanism

### Role-Based Access Control (RBAC)

Four hierarchical roles with granular permissions:

| Role | Permissions |
|------|-------------|
| **SuperAdmin** | Full system access, manage all projects/users, platform settings |
| **SubAdmin** | Project-level admin, manage users within assigned projects |
| **Supervisor** | Manage campaigns, view reports, monitor agents |
| **Agent** | Execute calls, update dispositions, limited data access |

**Implementation:**
- Role claims embedded in JWT tokens
- Server-side authorization on every API endpoint
- Client-side route guards for UI

### Two-Factor Authentication (2FA)

**Supported Methods:**
- Email-based OTP (One-Time Password)
- Time-based OTP (TOTP) - Google Authenticator compatible
- SMS OTP (requires integration)

**Configuration:**
```json
{
  "TwoFactorAuth": {
    "Enabled": true,
    "OtpExpirationMinutes": 5,
    "OtpLength": 6
  }
}
```

### Password Security

- **Hashing**: BCrypt with configurable work factor
- **Complexity Requirements**: Configurable minimum length, required character types
- **Password History**: Prevents reuse of recent passwords
- **Account Lockout**: After configurable failed attempts

---

## Multi-Tenant Security

### Tenant Isolation Architecture

Campaign Manager implements complete data isolation between tenants (projects):

```
┌─────────────────────────────────────────────────────────────┐
│                     Campaign Manager                         │
├─────────────────────────────────────────────────────────────┤
│  ┌─────────────┐  ┌─────────────┐  ┌─────────────┐         │
│  │  Project A  │  │  Project B  │  │  Project C  │         │
│  │  (Tenant)   │  │  (Tenant)   │  │  (Tenant)   │         │
│  ├─────────────┤  ├─────────────┤  ├─────────────┤         │
│  │ • Users     │  │ • Users     │  │ • Users     │         │
│  │ • Campaigns │  │ • Campaigns │  │ • Campaigns │         │
│  │ • Leads     │  │ • Leads     │  │ • Leads     │         │
│  │ • Reports   │  │ • Reports   │  │ • Reports   │         │
│  └─────────────┘  └─────────────┘  └─────────────┘         │
└─────────────────────────────────────────────────────────────┘
```

**Isolation Mechanisms:**

1. **Database-Level Isolation**
   - Every record tagged with `ProjectId`
   - Query filters automatically applied via EF Core global filters
   - Cross-tenant data access impossible at ORM level

2. **API-Level Isolation**
   - `X-Project-Id` header validated on every request
   - Project ID extracted from JWT claims
   - Mismatch between header and claim rejected

3. **UI-Level Isolation**
   - Project selector for authorized users
   - Context-aware data loading
   - No cross-tenant navigation possible

**Code Example (Repository Pattern):**
```csharp
public class Repository<T> : IRepository<T> where T : class, IProjectEntity
{
    public async Task<IEnumerable<T>> GetAllAsync(Guid projectId)
    {
        return await _context.Set<T>()
            .Where(x => x.ProjectId == projectId)
            .ToListAsync();
    }
}
```

---

## Data Encryption

### Encryption at Rest

**Project-Level Encryption Settings:**
- Enable/disable encryption per project
- Algorithm selection: AES-256, AES-128, RSA-2048
- Custom encryption key per project

**Database Column Encryption:**
- Sensitive fields encrypted before storage
- Encryption key stored securely (Azure Key Vault recommended)

### Encryption in Transit

- **TLS 1.2/1.3**: All API communications encrypted
- **HTTPS Enforcement**: HTTP requests redirected to HTTPS
- **HSTS Headers**: Strict Transport Security enabled

### Campaign Delivery Encryption

For outbound API calls (webhooks, integrations):

| Option | Description |
|--------|-------------|
| **Field-Level** | Encrypt specific fields (e.g., phone, email) |
| **Payload Encryption** | Encrypt entire JSON payload |
| **Custom Key** | Use project-specific encryption key |

**Configuration in Campaign API Settings:**
```json
{
  "EnableDeliveryEncryption": true,
  "EncryptEntirePayload": false,
  "EncryptedFields": "phone,email,ssn"
}
```

### Encryption Key Management

**Best Practices:**
1. Never store keys in source code
2. Use Azure Key Vault for production
3. Rotate keys periodically
4. Audit key access

---

## Compliance Features

### Supported Compliance Frameworks

#### HIPAA (Health Insurance Portability and Accountability Act)
- **Purpose**: Protection of health information
- **Features**:
  - Access controls and audit trails
  - Data encryption at rest and in transit
  - Minimum necessary access principle
  - Business Associate Agreement support

#### GDPR (General Data Protection Regulation)
- **Purpose**: EU data protection and privacy
- **Features**:
  - Right to access (data export)
  - Right to erasure (data deletion)
  - Data portability
  - Consent management
  - Privacy by design

#### DPDPA (Digital Personal Data Protection Act)
- **Purpose**: India's data protection law
- **Features**:
  - Consent-based processing
  - Data localization options
  - Grievance redressal
  - Data fiduciary obligations

### Compliance Configuration

Projects can enable multiple compliance frameworks:

```json
{
  "Compliance": {
    "HIPAA": true,
    "GDPR": true,
    "DPDPA": false
  },
  "ComplianceNotes": "PHI handling procedures documented in..."
}
```

### Compliance Reports

- Campaign-wise compliance status
- Data encryption state per campaign
- Record counts and audit status
- Export for compliance audits

---

## API Security

### CORS (Cross-Origin Resource Sharing)

Strict origin validation:

```json
{
  "Cors": {
    "AllowedOrigins": [
      "https://cm.testservice.in"
    ],
    "AllowedMethods": ["GET", "POST", "PUT", "DELETE"],
    "AllowCredentials": true
  }
}
```

### Rate Limiting

Protect against abuse and DDoS:

| Endpoint Type | Rate Limit |
|--------------|------------|
| Authentication | 5 requests/minute |
| API Endpoints | 100 requests/minute |
| Report Generation | 10 requests/minute |

### Input Validation

- Model validation on all endpoints
- SQL injection prevention via parameterized queries
- XSS prevention via output encoding
- File upload restrictions

### Security Headers

```
X-Content-Type-Options: nosniff
X-Frame-Options: DENY
X-XSS-Protection: 1; mode=block
Content-Security-Policy: default-src 'self'
Strict-Transport-Security: max-age=31536000; includeSubDomains
```

---

## Audit & Logging

### Audit Trail

All significant actions logged:

| Event Type | Details Captured |
|-----------|-----------------|
| Authentication | Login, logout, failed attempts |
| Data Access | Read operations on sensitive data |
| Data Modification | Create, update, delete operations |
| Configuration Changes | Settings modifications |
| Report Generation | Report access and exports |

### Log Format

```json
{
  "timestamp": "2024-01-15T10:30:00Z",
  "userId": "user-guid",
  "projectId": "project-guid",
  "action": "USER_LOGIN",
  "ipAddress": "192.168.1.1",
  "userAgent": "Mozilla/5.0...",
  "details": {
    "success": true,
    "mfaUsed": true
  }
}
```

### Log Retention

- Default: 90 days
- Configurable per compliance requirement
- Secure log storage recommended

---

## Infrastructure Security

### Network Security

```
┌──────────────────────────────────────────────────────────┐
│                    Internet                               │
└─────────────────────────┬────────────────────────────────┘
                          │
┌─────────────────────────▼────────────────────────────────┐
│              Azure Application Gateway                    │
│              (WAF, SSL Termination)                      │
└─────────────────────────┬────────────────────────────────┘
                          │
┌─────────────────────────▼────────────────────────────────┐
│                    Virtual Network                        │
│  ┌────────────────┐  ┌────────────────┐                  │
│  │   Web App      │  │   API App      │                  │
│  │   (Frontend)   │  │   (Backend)    │                  │
│  └───────┬────────┘  └───────┬────────┘                  │
│          │                   │                            │
│  ┌───────▼───────────────────▼────────┐                  │
│  │         Private Endpoint           │                  │
│  │         (SQL Database)             │                  │
│  └────────────────────────────────────┘                  │
└──────────────────────────────────────────────────────────┘
```

### Container Security (Docker)

If containerizing:

```dockerfile
# Use non-root user
RUN adduser --disabled-password --gecos '' appuser
USER appuser

# Minimal base image
FROM mcr.microsoft.com/dotnet/aspnet:8.0-alpine

# Health checks
HEALTHCHECK --interval=30s --timeout=3s \
  CMD wget --no-verbose --tries=1 --spider http://localhost/health || exit 1
```

---

## Security Checklist

### Pre-Deployment

- [ ] Change all default passwords
- [ ] Generate strong JWT secret key (256+ bits)
- [ ] Configure CORS with specific origins
- [ ] Enable HTTPS only
- [ ] Set up SSL/TLS certificates
- [ ] Configure rate limiting
- [ ] Review and enable required compliance frameworks
- [ ] Set up audit logging destination
- [ ] Configure encryption keys (use Key Vault)
- [ ] Review firewall rules

### Post-Deployment

- [ ] Verify authentication works correctly
- [ ] Test multi-tenant isolation
- [ ] Confirm encryption is working
- [ ] Check audit logs are being generated
- [ ] Perform security scan
- [ ] Set up monitoring and alerts
- [ ] Document incident response procedures
- [ ] Schedule regular security reviews

### Ongoing

- [ ] Rotate JWT keys quarterly
- [ ] Review access logs weekly
- [ ] Update dependencies monthly
- [ ] Conduct penetration testing annually
- [ ] Review compliance requirements annually

---

## Security Contacts

For security issues or vulnerabilities, contact:
- Security Team: security@yourcompany.com
- Emergency: [On-call security contact]

---

*Document Version: 1.0*
*Last Updated: December 2024*
