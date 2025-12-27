# Quick Start Guide - Email Management System

This guide will help you get the Email Management System up and running in under 30 minutes.

## Table of Contents

1. [Quick Start (30 minutes)](#quick-start)
2. [Detailed Setup Instructions](#detailed-setup-instructions)
3. [Configuration Examples](#configuration-examples)
4. [Testing the System](#testing-the-system)
5. [Common Issues & Solutions](#common-issues--solutions)

---

## Quick Start

### Prerequisites Checklist

- [ ] .NET 7.0 SDK installed ([Download](https://dotnet.microsoft.com/download/dotnet/7.0))
- [ ] SQL Server 2019+ running
- [ ] SQL Server Management Studio (SSMS) or Azure Data Studio
- [ ] Azure account with admin access
- [ ] Windows Server 2016+ (for Windows Service) OR any OS for testing

### 5-Minute Setup (Testing Mode)

**Step 1: Create Database (2 minutes)**
```sql
-- Open SSMS and run this:
CREATE DATABASE MailDb;
GO

-- Verify database was created
USE MailDb;
SELECT DB_NAME() AS CurrentDatabase;
```

**Step 2: Clone and Build (3 minutes)**
```bash
# Clone repository (if not already done)
git clone https://github.com/livesid44/mail-graph-sqlite.git
cd mail-graph-sqlite

# Build Windows Service
dotnet build mail-graph-sqlite.csproj

# Build Web API
cd EmailManagementAPI
dotnet build
```

**Step 3: Update Connection String (1 minute)**

Copy the template configuration files:
```bash
# Windows Service configuration
copy appsettings.template.json appsettings.json

# Web API configuration
cd EmailManagementAPI
copy appsettings.template.json appsettings.json
cd ..
```

The template files are pre-configured with the connection string:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Data Source=LAPTOP-KCLULSF0\\SQLEXPRESS;Database=MailDb;Integrated Security=True;Persist Security Info=False;Pooling=False;MultipleActiveResultSets=False;Encrypt=False;TrustServerCertificate=False"
  },
  "AppSettings": {
    "PollingIntervalSeconds": 60,
    "InteractionPollingIntervalSeconds": 120,
    "AttachmentStoragePath": "C:\\EmailAttachments",
    "PageSize": 50,
    "LogFilePath": "logs/email-service.log",
    "LogLevel": "Information"
  }
}
```

**Note:** Update the connection string if your SQL Server instance name is different.

**Step 4: Initialize Database (1 minute)**
```bash
# Run the service once to create schema
dotnet run --project mail-graph-sqlite.csproj
# Press Ctrl+C after you see "Database schema ensured"
```

**Step 5: Access Web Interface (1 minute)**
```bash
# Start Web API
cd EmailManagementAPI
dotnet run

# In another terminal, serve the frontend
cd ../WebFrontend
python -m http.server 8080
# Or use: npx http-server -p 8080
```

Navigate to `http://localhost:8080` and login with:
- **Username**: `admin`
- **Password**: `Admin@123`

---

## Detailed Setup Instructions

### Part 1: Azure AD Setup (15 minutes)

#### 1.1 Create Azure AD App Registration

1. **Login to Azure Portal**: https://portal.azure.com
2. **Navigate to Azure Active Directory**:
   - Search for "Azure Active Directory" in the top search bar
   - Click on "Azure Active Directory"

3. **Create App Registration**:
   - Click "App registrations" in the left menu
   - Click "+ New registration"
   - Fill in:
     - **Name**: `Email-Management-Service`
     - **Supported account types**: "Accounts in this organizational directory only"
     - **Redirect URI**: Leave blank
   - Click "Register"

4. **Note Important Values**:
   ```
   Application (client) ID: xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx
   Directory (tenant) ID:   yyyyyyyy-yyyy-yyyy-yyyy-yyyyyyyyyyyy
   ```
   Copy these values to a text file!

#### 1.2 Create Client Secret

1. In your app registration, click "Certificates & secrets"
2. Click "+ New client secret"
3. Description: `EmailServiceSecret`
4. Expires: `24 months` (or per your policy)
5. Click "Add"
6. **IMPORTANT**: Copy the secret VALUE immediately (you can't see it again!)
   ```
   Client Secret: abcdefgh123456789~_EXAMPLE_SECRET_VALUE
   ```

#### 1.3 Grant API Permissions

1. Click "API permissions" in the left menu
2. Click "+ Add a permission"
3. Select "Microsoft Graph"
4. Select "Application permissions"
5. Search for and add these permissions:
   - `Mail.Read` - Read mail in all mailboxes
   - `Mail.ReadWrite` (optional - for sending replies via Graph)
6. Click "Add permissions"
7. **IMPORTANT**: Click "Grant admin consent for [YourOrg]"
8. Confirm the consent

### Part 2: SQL Server Setup (10 minutes)

#### 2.1 Create Database

**Option A: Using SSMS**
1. Open SQL Server Management Studio
2. Connect to your SQL Server instance
3. Right-click "Databases" → "New Database"
4. Database name: `MailDb`
5. Click OK

**Option B: Using T-SQL**
```sql
CREATE DATABASE MailDb;
GO

-- Verify
SELECT name, database_id, create_date 
FROM sys.databases 
WHERE name = 'MailDb';
```

#### 2.2 Create SQL User (if not using Windows Auth)

```sql
USE [master];
GO

-- Create login
CREATE LOGIN [MailAppUser] WITH PASSWORD = 'YourSecurePassword123!';
GO

-- Grant database access
USE [MailDb];
GO

CREATE USER [MailAppUser] FOR LOGIN [MailAppUser];
GO

-- Grant permissions
ALTER ROLE [db_owner] ADD MEMBER [MailAppUser];
GO

-- Verify
SELECT 
    dp.name AS UserName,
    dp.type_desc AS UserType,
    r.name AS RoleName
FROM sys.database_principals dp
LEFT JOIN sys.database_role_members drm ON dp.principal_id = drm.member_principal_id
LEFT JOIN sys.database_principals r ON drm.role_principal_id = r.principal_id
WHERE dp.name = 'MailAppUser';
```

#### 2.3 Connection String Examples

**Windows Authentication with Named Instance (Current Configuration)**:
```json
"Data Source=LAPTOP-KCLULSF0\\SQLEXPRESS;Database=MailDb;Integrated Security=True;Persist Security Info=False;Pooling=False;MultipleActiveResultSets=False;Encrypt=False;TrustServerCertificate=False"
```

**Windows Authentication (Simplified)**:
```json
"Server=localhost;Database=MailDb;Integrated Security=True;TrustServerCertificate=True;"
```

**SQL Server Authentication**:
```json
"Server=localhost;Database=MailDb;User Id=MailAppUser;Password=YourSecurePassword123!;TrustServerCertificate=True;Encrypt=True;"
```

**Azure SQL Database**:
```json
"Server=tcp:yourserver.database.windows.net,1433;Database=MailDb;User ID=youradmin;Password=YourPassword!;Encrypt=True;TrustServerCertificate=False;"
```

**Named Instance (Generic)**:
```json
"Server=localhost\\SQLEXPRESS;Database=MailDb;Integrated Security=True;TrustServerCertificate=True;"
```

### Part 3: Windows Service Installation (20 minutes)

#### 3.1 Publish the Service

```powershell
# Open PowerShell as Administrator
cd C:\path\to\mail-graph-sqlite

# Publish for Windows x64
dotnet publish -c Release -r win-x64 --self-contained false -o C:\EmailService

# Verify files were created
dir C:\EmailService
```

#### 3.2 Create appsettings.json

Create `C:\EmailService\appsettings.json`:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=MailDb;Integrated Security=True;TrustServerCertificate=True;"
  },
  "AppSettings": {
    "PollingIntervalSeconds": 60,
    "InteractionPollingIntervalSeconds": 120,
    "AttachmentStoragePath": "C:\\EmailAttachments",
    "PageSize": 50,
    "LogFilePath": "C:\\EmailService\\logs\\email-service.log",
    "LogLevel": "Information"
  }
}
```

#### 3.3 Create Attachment Folder

```powershell
# Create attachment storage directory
New-Item -ItemType Directory -Path "C:\EmailAttachments" -Force

# Grant permissions
icacls "C:\EmailAttachments" /grant "NT AUTHORITY\LOCAL SERVICE:(OI)(CI)F" /T
```

#### 3.4 Install Windows Service

```powershell
# Install service
sc.exe create EmailManagementService `
  binPath= "C:\EmailService\mail-graph-sqlite.exe" `
  start= auto `
  DisplayName= "Email Management Service"

# Set service to run as Local System (or use a service account)
sc.exe config EmailManagementService obj= "LocalSystem"

# Set recovery options
sc.exe failure EmailManagementService reset= 86400 actions= restart/60000/restart/60000/restart/60000

# Start the service
sc.exe start EmailManagementService

# Check status
sc.exe query EmailManagementService
```

#### 3.5 Verify Service is Running

```powershell
# Check service status
Get-Service EmailManagementService

# Check logs
Get-Content "C:\EmailService\logs\email-service.log" -Tail 20
```

### Part 4: Add Email Configuration (5 minutes)

#### 4.1 Insert Email Account Details

```sql
USE MailDb;
GO

-- Insert your email configuration
INSERT INTO EmailConfiguration 
    (EmailId, TenantId, ClientId, ClientSecret, MailboxUserPrincipalName, IsActive, CreatedAt, CreatedBy)
VALUES 
    (
        'support@yourdomain.com',                    -- EmailId
        'yyyyyyyy-yyyy-yyyy-yyyy-yyyyyyyyyyyy',      -- TenantId from Azure AD
        'xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx',      -- ClientId from Azure AD
        'your-client-secret-value',                   -- ClientSecret from Azure AD
        'support@yourdomain.com',                     -- MailboxUserPrincipalName
        1,                                            -- IsActive
        GETUTCDATE(),                                 -- CreatedAt
        'Admin'                                       -- CreatedBy
    );
GO

-- Verify
SELECT * FROM EmailConfiguration;
```

#### 4.2 Test Email Retrieval

```sql
-- Wait 2-3 minutes, then check if emails are being fetched
SELECT TOP 10 * 
FROM EmailDump 
ORDER BY CreatedAt DESC;

-- Check for any errors in metadata
SELECT * FROM Metadata WHERE [Key] = 'last_run_utc';
```

### Part 5: Web API Setup (10 minutes)

#### 5.1 Configure Web API

Create `EmailManagementAPI/appsettings.json`:
```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*",
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=MailDb;Integrated Security=True;TrustServerCertificate=True;"
  },
  "Jwt": {
    "Key": "ThisIsAVerySecureSecretKeyWithAtLeast32Characters!",
    "Issuer": "EmailManagementAPI",
    "Audience": "EmailManagementClient"
  }
}
```

#### 5.2 Run Web API

**Development Mode**:
```bash
cd EmailManagementAPI
dotnet run

# API will be available at:
# https://localhost:7000
# http://localhost:5000
# Swagger UI at: http://localhost:5000/swagger
```

**Production Mode (IIS)**:
```bash
# Publish
dotnet publish -c Release -o C:\inetpub\EmailManagementAPI

# Create IIS Application Pool and Site
# Use IIS Manager or PowerShell
```

**Production Mode (Self-Hosted)**:
```bash
# Publish
dotnet publish -c Release -o C:\EmailManagementAPI

# Run as a service or with nssm
nssm install EmailManagementAPI "C:\EmailManagementAPI\EmailManagementAPI.exe"
nssm start EmailManagementAPI
```

#### 5.3 Test API Endpoints

```bash
# Test health (no auth required)
curl http://localhost:5000/swagger

# Test login
curl -X POST http://localhost:5000/api/Auth/login `
  -H "Content-Type: application/json" `
  -d '{"username":"admin","password":"Admin@123"}'

# You should get a response with a token
```

### Part 6: Web Frontend Setup (5 minutes)

**RECOMMENDED: Use Blazor Server Frontend (.NET 8.0)**

The recommended frontend is the Blazor Server application for a complete Microsoft stack.

#### 6.1 Configure Blazor Frontend

Edit `BlazorEmailUI/appsettings.json` (or create from template):
```json
{
  "ApiBaseUrl": "http://localhost:5000",
  "ApiSettings": {
    "BaseUrl": "http://localhost:5000"
  }
}
```

#### 6.2 Run Blazor Frontend

**Development Mode:**
```bash
cd BlazorEmailUI
dotnet run

# Access at: https://localhost:7001 or http://localhost:5001
```

**IIS Production Deployment:**

⚠️ **Important**: If deploying to IIS, install prerequisites first:
1. Download and install [ASP.NET Core 8.0 Hosting Bundle](https://dotnet.microsoft.com/download/dotnet/8.0)
2. Restart IIS: `net stop was /y && net start w3svc`

Then publish:
```bash
cd BlazorEmailUI
dotnet publish -c Release -o C:\Publish\BlazorEmailUI
```

**Complete IIS setup guide**: See `BlazorEmailUI/IIS_DEPLOYMENT_GUIDE.md` for detailed instructions.

---

**ALTERNATIVE: Static HTML Frontend (Legacy)**

If you prefer the static HTML/JavaScript frontend:

Edit `WebFrontend/js/config.js`:
```javascript
const CONFIG = {
    API_BASE_URL: 'http://localhost:5000/api'  // Update with your API URL
};
```

**Quick Testing:**
```bash
cd WebFrontend
python -m http.server 8080
# Access at: http://localhost:8080
```

**IIS Deployment:**
1. Copy `WebFrontend` folder to `C:\inetpub\wwwroot\EmailManagement`
2. Create IIS website pointing to that folder

---

## Configuration Examples

### Complete appsettings.json for Windows Service

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=PROD-SQL-01;Database=MailDb;User Id=MailAppUser;Password=SecurePass123!;TrustServerCertificate=True;Encrypt=True;"
  },
  "AppSettings": {
    "PollingIntervalSeconds": 60,
    "InteractionPollingIntervalSeconds": 120,
    "AttachmentStoragePath": "\\\\FileServer\\EmailAttachments",
    "PageSize": 100,
    "LogFilePath": "C:\\Logs\\EmailService\\email-service.log",
    "LogLevel": "Information"
  }
}
```

### Complete appsettings.json for Web API

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning",
      "Microsoft.EntityFrameworkCore": "Warning"
    }
  },
  "AllowedHosts": "*",
  "ConnectionStrings": {
    "DefaultConnection": "Server=PROD-SQL-01;Database=MailDb;User Id=MailAppUser;Password=SecurePass123!;TrustServerCertificate=True;Encrypt=True;"
  },
  "Jwt": {
    "Key": "Production_JWT_Secret_Key_At_Least_32_Characters_Long_12345678!",
    "Issuer": "EmailManagementAPI",
    "Audience": "EmailManagementClient"
  }
}
```

---

## Testing the System

### Test 1: Database Schema

```sql
-- Verify all tables exist
USE MailDb;
GO

SELECT TABLE_NAME 
FROM INFORMATION_SCHEMA.TABLES 
WHERE TABLE_TYPE = 'BASE TABLE'
ORDER BY TABLE_NAME;

-- Expected tables:
-- Actions, Attachments, Dispositions, EmailConfiguration, 
-- EmailDump, Interactions, Metadata, SubDispositions, Users

-- Check default data
SELECT * FROM Users WHERE Username = 'admin';
SELECT * FROM Dispositions;
SELECT * FROM SubDispositions;
```

### Test 2: Windows Service

```powershell
# Check service is running
Get-Service EmailManagementService | Select-Object Name, Status, StartType

# Check logs
Get-Content "C:\EmailService\logs\email-service.log" -Tail 50

# Look for these messages:
# "Email Polling Service is starting"
# "Interaction Creation Service is starting"
# "Database schema ensured"
```

### Test 3: Web API

```bash
# Test Swagger UI
Start-Process "http://localhost:5000/swagger"

# Test login endpoint
$body = @{
    username = "admin"
    password = "Admin@123"
} | ConvertTo-Json

$response = Invoke-RestMethod -Uri "http://localhost:5000/api/Auth/login" `
    -Method Post `
    -Body $body `
    -ContentType "application/json"

Write-Host "Token: $($response.token)"
Write-Host "Role: $($response.role)"
```

### Test 4: Web Frontend

1. Navigate to `http://localhost:8080`
2. Login with `admin` / `Admin@123`
3. You should see the Tickets page
4. Check browser console for any errors (F12)

### Test 5: End-to-End Email Flow

```sql
-- 1. Verify email configuration
SELECT * FROM EmailConfiguration WHERE IsActive = 1;

-- 2. Wait 2-3 minutes for polling

-- 3. Check if emails are being retrieved
SELECT TOP 5 
    MessageId, 
    FromEmailId, 
    Subject, 
    Direction,
    CreatedAt
FROM EmailDump
ORDER BY CreatedAt DESC;

-- 4. Check if interactions are being created
SELECT TOP 5
    TicketId,
    Name,
    EmailId,
    Status,
    Subject
FROM Interactions
ORDER BY CreatedAt DESC;

-- 5. Check attachments (if any emails had attachments)
SELECT 
    a.FileName,
    a.FilePath,
    a.FileSize,
    ed.FromEmailId
FROM Attachments a
JOIN EmailDump ed ON a.EmailDumpId = ed.Id
ORDER BY a.CreatedAt DESC;
```

---

## Common Issues & Solutions

### Issue 1: Windows Service Won't Start

**Symptoms**: Service status shows "Stopped" or "Error"

**Solutions**:
```powershell
# Check event logs
Get-EventLog -LogName Application -Source EmailManagementService -Newest 10

# Common fixes:

# 1. Check connection string
Get-Content "C:\EmailService\appsettings.json"

# 2. Test database connection manually
# Open PowerShell in service directory
cd C:\EmailService
.\mail-graph-sqlite.exe
# Watch for errors

# 3. Check file permissions
icacls "C:\EmailService" /grant "NT AUTHORITY\LOCAL SERVICE:(OI)(CI)F" /T

# 4. Reinstall service
sc.exe stop EmailManagementService
sc.exe delete EmailManagementService
sc.exe create EmailManagementService binPath= "C:\EmailService\mail-graph-sqlite.exe" start= auto
sc.exe start EmailManagementService
```

### Issue 2: No Tickets Showing in Web Application

**Symptoms**: Emails are in EmailDump table but no tickets appear in the web UI

**Root Cause**: Interactions (tickets) haven't been created from the emails

**Quick Fix**:
```sql
-- Option 1: Run manual SQL script (quickest)
-- Open SQL Server Management Studio
-- Run the file: SQL/ManualInteractionCreation.sql

-- Option 2: Execute stored procedure directly
-- First create it by running: SQL/CreateInteractionsFromEmails.sql
-- Then execute:
EXEC dbo.CreateInteractionsFromEmails @BatchSize = 100;

-- Verify:
SELECT COUNT(*) AS TotalInteractions FROM dbo.Interactions;
SELECT TOP 10 TicketId, Subject, Status FROM dbo.Interactions ORDER BY CreatedAt DESC;
```

**Permanent Solution**: Set up automatic interaction creation:
- **Option A**: Ensure Windows Service is running (InteractionCreationService runs every 2 minutes)
- **Option B**: Set up SQL Server Agent Job (see `SQL/CreateSQLAgentJob.sql`)

See `SQL/README.md` for complete documentation.

### Issue 3: No Emails Being Retrieved

**Symptoms**: EmailDump table is empty after several minutes

**Checklist**:
```sql
-- 1. Verify email configuration exists and is active
SELECT * FROM EmailConfiguration WHERE IsActive = 1;

-- 2. Check if service can connect to Graph API
-- Look in logs for Graph API errors

-- 3. Verify Azure AD permissions
-- In Azure Portal, check app permissions and admin consent

-- 4. Check mailbox has emails
-- Verify the mailbox actually has emails in the time range

-- 5. Check last run time
SELECT * FROM Metadata WHERE [Key] = 'last_run_utc';
-- If this is recent, service is running but may not be finding new emails

-- 6. Manually update last run time to fetch older emails
UPDATE Metadata 
SET [Value] = '2024-01-01T00:00:00Z'  -- Set to past date
WHERE [Key] = 'last_run_utc';
-- Restart service to fetch older emails
```

### Issue 3: Web API Returns 401 Unauthorized

**Symptoms**: Login returns 401 or token doesn't work

**Solutions**:
```bash
# 1. Verify JWT configuration matches between login and validation
# Check appsettings.json Jwt:Key is at least 32 characters

# 2. Check if user exists in database
sqlcmd -S localhost -d MailDb -Q "SELECT * FROM Users WHERE Username = 'admin'"

# 3. Verify token is being sent correctly
# In browser console:
# Check if Authorization header is present: Bearer <token>

# 4. Check CORS settings if calling from different origin
# In Web API Program.cs, verify CORS policy allows your frontend origin
```

### Issue 4: Frontend Can't Connect to API

**Symptoms**: Network errors in browser console

**Solutions**:
```javascript
// 1. Check API URL in config.js
// Should match where API is running
const CONFIG = {
    API_BASE_URL: 'http://localhost:5000/api'  // Update this
};

// 2. Check if API is running
// In PowerShell:
curl http://localhost:5000/swagger

// 3. Check browser console for CORS errors
// If CORS error, update API CORS policy

// 4. Check if using HTTPS vs HTTP
// Browsers may block HTTP API calls from HTTPS pages
```

### Issue 5: Attachments Not Downloading

**Symptoms**: Emails show in database but no attachments

**Checklist**:
```powershell
# 1. Verify attachment folder exists and is writable
Test-Path "C:\EmailAttachments"
New-Item -ItemType Directory -Path "C:\EmailAttachments" -Force

# 2. Grant permissions to service account
icacls "C:\EmailAttachments" /grant "NT AUTHORITY\LOCAL SERVICE:(OI)(CI)F" /T

# 3. Check logs for attachment download errors
Get-Content "C:\EmailService\logs\email-service.log" | Select-String "attachment"

# 4. Verify attachment path in appsettings.json
Get-Content "C:\EmailService\appsettings.json" | Select-String "AttachmentStoragePath"
```

### Issue 6: Database Connection Fails

**Symptoms**: "Cannot connect to database" errors

**Solutions**:
```sql
-- 1. Test connection string with sqlcmd
sqlcmd -S localhost -d MailDb -E  # For Windows Auth
sqlcmd -S localhost -d MailDb -U MailAppUser -P YourPassword  # For SQL Auth

-- 2. Check SQL Server is running
Get-Service MSSQLSERVER  # Or your instance name

-- 3. Enable TCP/IP protocol
# Open SQL Server Configuration Manager
# SQL Server Network Configuration → Protocols for MSSQLSERVER
# Enable TCP/IP and restart SQL Server

-- 4. Check firewall
New-NetFirewallRule -DisplayName "SQL Server" -Direction Inbound -Protocol TCP -LocalPort 1433 -Action Allow

-- 5. Verify trust server certificate setting
# Add to connection string: TrustServerCertificate=True
```

### Issue 7: Service Crashes or Stops Unexpectedly

**Investigation Steps**:
```powershell
# 1. Check Windows Event Logs
Get-EventLog -LogName Application -EntryType Error -Newest 20 | Where-Object { $_.Source -like "*Email*" }

# 2. Enable detailed logging
# Edit appsettings.json:
# "LogLevel": "Debug"

# 3. Check if running out of memory
Get-Counter '\Memory\Available MBytes' -SampleInterval 5 -MaxSamples 12

# 4. Check disk space for logs and attachments
Get-PSDrive C | Select-Object Used, Free

# 5. Review service recovery settings
sc.exe qfailure EmailManagementService
```

---

## Production Deployment Checklist

### Security
- [ ] Change default admin password
- [ ] Implement proper password hashing (BCrypt/Argon2)
- [ ] Use strong JWT secret key (32+ characters, random)
- [ ] Store secrets in Azure Key Vault or similar
- [ ] Enable HTTPS with valid SSL certificate
- [ ] Restrict database access by IP
- [ ] Enable SQL Server encryption
- [ ] Implement rate limiting on API
- [ ] Regular security updates for all dependencies

### Performance
- [ ] Configure appropriate polling intervals
- [ ] Set up database indexes (auto-created on first run)
- [ ] Configure connection pooling
- [ ] Enable database query optimization
- [ ] Set up CDN for frontend static files
- [ ] Configure caching where appropriate

### Monitoring
- [ ] Set up application logging (already configured)
- [ ] Configure Windows Service auto-restart on failure
- [ ] Set up email alerts for service failures
- [ ] Monitor database size and growth
- [ ] Set up performance counters
- [ ] Configure Azure Application Insights (optional)

### Backup
- [ ] Configure SQL Server automated backups
- [ ] Back up attachment storage location
- [ ] Document backup restoration procedure
- [ ] Test backup restoration process
- [ ] Set up off-site backup storage

### Documentation
- [ ] Document your specific configuration
- [ ] Create user training materials
- [ ] Document emergency procedures
- [ ] Create runbook for common operations
- [ ] Maintain change log

---

## Additional Resources

### Useful SQL Queries

```sql
-- Get ticket statistics
SELECT 
    Status,
    COUNT(*) as Count,
    MIN(CreatedAt) as OldestTicket,
    MAX(CreatedAt) as NewestTicket
FROM Interactions
GROUP BY Status;

-- Find tickets without email threads
SELECT i.*
FROM Interactions i
LEFT JOIN EmailDump ed ON i.Id = ed.InteractionId
WHERE ed.Id IS NULL;

-- Get user activity
SELECT 
    PerformedByName,
    ActionType,
    COUNT(*) as ActionCount
FROM Actions
WHERE ActionDateTime >= DATEADD(DAY, -7, GETUTCDATE())
GROUP BY PerformedByName, ActionType
ORDER BY ActionCount DESC;

-- Check email volume by day
SELECT 
    CAST(CreatedAt AS DATE) as Date,
    Direction,
    COUNT(*) as EmailCount
FROM EmailDump
WHERE CreatedAt >= DATEADD(DAY, -30, GETUTCDATE())
GROUP BY CAST(CreatedAt AS DATE), Direction
ORDER BY Date DESC, Direction;
```

### PowerShell Management Scripts

```powershell
# Restart Email Service
Restart-Service EmailManagementService

# Check service health
$service = Get-Service EmailManagementService
Write-Host "Service: $($service.Name)"
Write-Host "Status: $($service.Status)"
Write-Host "Start Type: $($service.StartType)"

# View recent logs
Get-Content "C:\EmailService\logs\email-service.log" -Tail 100 -Wait

# Clear old logs (keep last 30 days)
Get-ChildItem "C:\EmailService\logs" -Filter "*.log" | 
    Where-Object { $_.LastWriteTime -lt (Get-Date).AddDays(-30) } | 
    Remove-Item
```

---

## Getting Help

If you encounter issues not covered in this guide:

1. **Check Logs**: Always start by checking the application logs
2. **Review Configuration**: Verify all configuration values are correct
3. **Test Components**: Test each component (database, service, API, frontend) individually
4. **Create Issue**: Open an issue on GitHub with:
   - Description of the problem
   - Steps to reproduce
   - Error messages and logs
   - Configuration (sanitized - no secrets!)
   - Environment details (OS, .NET version, SQL Server version)

---

**Last Updated**: 2024-11-24
**Version**: 1.0
