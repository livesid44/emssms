# Campaign Manager IIS Deployment Guide

## Prerequisites

1. **Windows Server with IIS** - Ensure IIS is installed with:
   - ASP.NET Core Hosting Bundle (.NET 8.0)
   - URL Rewrite Module 2.0 (download from https://www.iis.net/downloads/microsoft/url-rewrite)

2. **SQL Server** - SQL Server instance with a database for the application

## Database Migrations

**IMPORTANT**: After updating to a new version, run any pending migrations before starting the application.

### Running Migrations

Use SQL Server Management Studio (SSMS) or sqlcmd to execute migration scripts:

```powershell
# Using sqlcmd (replace connection details)
sqlcmd -S YOUR_SERVER\SQLEXPRESS -d CampaignManagerDB -U sa -P YOUR_PASSWORD -i deployment\migrations\002_add_encryption_compliance_columns.sql
```

Or open the migration file in SSMS and execute against your database.

### Available Migrations

| File | Description |
|------|-------------|
| `002_add_encryption_compliance_columns.sql` | Adds compliance (HIPAA, GDPR, DPDPA) and encryption fields to Projects and CampaignApiConfigs tables |

## Deployment Steps

### Option 1: Using the Batch Script (Recommended)

1. Open Command Prompt as Administrator
2. Navigate to the `deployment` folder
3. Run: `deploy-iis.bat`
4. Follow the on-screen instructions for IIS configuration

### Option 2: Manual Deployment

#### Step 1: Clean Publish Web Application
```powershell
cd src\CampaignManager.Web
Remove-Item -Recurse -Force obj, bin -ErrorAction SilentlyContinue
dotnet restore
dotnet clean -c Release
dotnet publish -c Release -o C:\inetpub\wwwroot\CampaignManagerWeb
```

#### Step 2: Clean Publish API Application
```powershell
cd src\CampaignManager.Api
Remove-Item -Recurse -Force obj, bin -ErrorAction SilentlyContinue
dotnet restore
dotnet clean -c Release
dotnet publish -c Release -o C:\inetpub\wwwroot\CampaignManagerApi
```

#### Step 3: Configure IIS

**For Web Application (/web):**
1. Open IIS Manager
2. Right-click on your site (e.g., "Default Web Site") → Add Application
3. Configure:
   - Alias: `web`
   - Physical path: `C:\inetpub\wwwroot\CampaignManagerWeb\wwwroot`
   - Application pool: Create new with "No Managed Code"

**For API Application (/api):**
1. Right-click on your site → Add Application
2. Configure:
   - Alias: `api`
   - Physical path: `C:\inetpub\wwwroot\CampaignManagerApi`
   - Application pool: Create new with "No Managed Code"

#### Step 4: Configure API Settings

Edit `C:\inetpub\wwwroot\CampaignManagerApi\appsettings.json`:
```json
{
  "PathBase": "/api",
  "ConnectionStrings": {
    "DefaultConnection": "Data Source=YOUR_SERVER;Database=CampaignManagerDB;User Id=YOUR_USER;Password=YOUR_PASSWORD;TrustServerCertificate=True"
  },
  "Cors": {
    "AllowedOrigins": ["https://your-domain.com"]
  }
}
```

#### Step 5: Set Folder Permissions

Grant `IIS_IUSRS` read permissions on both folders:
```powershell
icacls "C:\inetpub\wwwroot\CampaignManagerWeb" /grant "IIS_IUSRS:(OI)(CI)RX"
icacls "C:\inetpub\wwwroot\CampaignManagerApi" /grant "IIS_IUSRS:(OI)(CI)RX"
```

## Troubleshooting

### SRI Integrity Check Failures
If you see errors like "Failed to find a valid digest in the 'integrity' attribute":

1. **Always publish to a clean directory** - Delete the existing folder before publishing
2. **Clear browser cache** - Use Ctrl+Shift+Delete or open in incognito mode
3. **Verify all files are present**:
   ```powershell
   dir C:\inetpub\wwwroot\CampaignManagerWeb\wwwroot\_framework\blazor.boot.json
   dir C:\inetpub\wwwroot\CampaignManagerWeb\wwwroot\_framework\icudt_EFIGS.dat
   ```

### 404 Errors
1. Ensure the physical path points to the `wwwroot` subfolder for the Web app
2. Verify URL Rewrite Module is installed
3. Check the `web.config` exists in the wwwroot folder

### API Redirect Loop
If you see "Exceeded maxRedirects":
- Ensure HTTPS redirection is disabled in production (handled by reverse proxy)
- Verify `PathBase` is set correctly in appsettings.json

## URLs

After deployment, access:
- **Web Application**: `https://your-domain.com/web/`
- **API (Swagger)**: `https://your-domain.com/api/swagger`

## Default Login

- Email: `admin@campaignmanager.local`
- Password: `Admin@123`
