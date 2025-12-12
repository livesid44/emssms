# Troubleshooting Guide

This guide helps you resolve common issues when running the Email Management System.

## Table of Contents

- [Web Application Issues](#web-application-issues)
- [Web API Issues](#web-api-issues)
- [Database Issues](#database-issues)
- [Windows Service Issues](#windows-service-issues)

## Web Application Issues

### Blank Page or No Tickets Showing

**Symptom**: The Blazor web application loads but shows a blank page or "No Tickets Found" even though interactions exist in the database.

**Root Causes**:
1. Missing `appsettings.json` configuration file
2. API connection issues
3. Authentication problems
4. No interactions created from emails

**Solution**:

1. **Verify `appsettings.json` exists** in `BlazorEmailUI/`:
   ```json
   {
     "Logging": {
       "LogLevel": {
         "Default": "Information",
         "Microsoft.AspNetCore": "Warning"
       }
     },
     "AllowedHosts": "*",
     "ApiSettings": {
       "BaseUrl": "http://localhost:5000"
     }
   }
   ```
   
   If this file is missing, create it with the above content.

2. **Ensure Web API is running**:
   ```bash
   cd EmailManagementAPI
   dotnet run
   # Should show: Now listening on: http://localhost:5000
   ```

3. **Check browser console** (F12) for errors. Common errors:
   - `Failed to fetch` = API not running
   - `401 Unauthorized` = Login again
   - `404 Not Found` = Wrong API URL

4. **Verify interactions exist in database**:
   ```sql
   SELECT COUNT(*) FROM Interactions;
   ```
   
   If count is 0, run `SQL/ManualInteractionCreation.sql` to create tickets from existing emails.

5. **Try logging out and back in**:
   - Clear browser storage (F12 → Application → Local Storage → Clear)
   - Login again with: admin / Admin@123

6. **Check the page shows error messages** - The updated Tickets page will now display specific error messages instead of a blank page.

### Login Fails with Error Message

**Symptom**: Login page shows an error when using admin / Admin@123 credentials.

**Root Causes**:
1. Admin user not created in database
2. Admin user exists but is inactive
3. Database connection issue
4. API authentication service error

**Solution**:

1. **Verify admin user exists and is active**:
   ```sql
   -- Run this in SQL Server Management Studio
   SELECT Id, Username, Email, Role, IsActive 
   FROM dbo.Users 
   WHERE Username = 'admin';
   ```
   
   Or run the verification script: `SQL/VerifyAdminUser.sql`

2. **If user doesn't exist, create it**:
   ```sql
   INSERT INTO dbo.Users (Username, PasswordHash, Email, FullName, Role, IsActive, CreatedAt, CreatedBy)
   VALUES ('admin', 'AQAAAAEAACcQAAAAEJZ8L7qJ9K3xHhB+mHGLrN9dY3K/zP8L9Q5X2J4M6N7R8S9T0U1V2W3X4Y5Z6A7B8C9D0==', 
           'admin@example.com', 'System Administrator', 'Manager', 1, GETUTCDATE(), 'System');
   ```

3. **If user exists but IsActive = 0, activate it**:
   ```sql
   UPDATE dbo.Users SET IsActive = 1 WHERE Username = 'admin';
   ```

4. **Check Web API logs** for authentication errors:
   - Look at console output where `dotnet run` is running
   - Check for errors in the logs folder

5. **Verify database connection**:
   ```sql
   -- Test basic connectivity
   SELECT GETDATE() AS CurrentTime;
   ```

6. **Try logging in with exact credentials**:
   - Username: `admin` (lowercase)
   - Password: `Admin@123` (case-sensitive!)

7. **Check browser console (F12)** for detailed error messages:
   - Look for API response errors
   - Check network tab for failed requests

### HTTP 404 Error on Login

**Symptom**: When trying to login, you see:
```
Cannot connect to API. Error: Response status code does not indicate success: 404 (Not Found).
```
OR in the Web API logs:
```
Request finished HTTP/1.1 POST http://localhost:5000/api/Auth/login - 404 0 - 0.3354ms
Request reached the end of the middleware pipeline without being handled
```

**Root Causes**:
1. Web API is not running
2. Incorrect API URL configuration
3. API endpoint path misconfiguration (FIXED in latest commit)

**Solution**:

1. **Check what URL is being called** - The login page now shows the actual API URL being called at the bottom:
   - Look for the message starting with "**Debug:** Calling API at:"
   - Verify it shows: `http://localhost:5000/api/Auth/login`
   - If it shows a different URL, check your appsettings.json

2. **Verify Web API is running**:
   ```bash
   # Open a separate terminal
   cd EmailManagementAPI
   dotnet run
   ```
   
   You should see:
   ```
   Now listening on: http://localhost:5000
   ```

2. **Test API directly with Swagger**:
   - Open http://localhost:5000/swagger in your browser
   - Expand POST /api/Auth/login
   - Click "Try it out"
   - Enter: `{"username":"admin","password":"Admin@123"}`
   - Click "Execute"
   - You should get a 200 response with a token

3. **Verify the API URL in Blazor app**:
   
   Check `BlazorEmailUI/appsettings.json`:
   ```json
   {
     "ApiSettings": {
       "BaseUrl": "http://localhost:5000"
     }
   }
   ```
   
   **IMPORTANT**: The BaseUrl should be `http://localhost:5000` WITHOUT `/api` at the end.
   The `/api` prefix is automatically added by the Program.cs configuration.

4. **Restart Blazor application** after making any configuration changes:
   ```bash
   # Stop the app (Ctrl+C) then restart
   cd BlazorEmailUI
   dotnet run
   ```

5. **Check browser console (F12)** to see the actual URL being called:
   - Network tab should show: `POST http://localhost:5000/api/Auth/login`
   - If you see a different URL, the configuration is incorrect

6. **Verify both applications are running on correct ports**:
   - Web API: http://localhost:5000 (or https://localhost:7000)
   - Blazor UI: http://localhost:5001 (or https://localhost:7001)

**Note**: The latest commit (f72cec9) fixed an issue where API endpoint paths had double slashes or incorrect `/api` prefixes. If you're still seeing 404 errors after pulling the latest changes, make sure to restart both the Web API and Blazor UI applications.
       "BaseUrl": "http://localhost:5000/api"
     }
   }
   ```
   
   The port (5000) must match where your API is actually running!

3. **Test API directly**:
   
   Open browser to: http://localhost:5000/swagger
   
   If this doesn't work, your API isn't running properly.

4. **Restart both applications**:
   ```bash
   # Terminal 1 - Web API
   cd EmailManagementAPI
   dotnet run
   
   # Terminal 2 - Blazor UI (wait for API to start first!)
   cd BlazorEmailUI
   dotnet run
   ```

### Port Mismatch

**Symptom**: Connection errors or timeouts

**Cause**: The Blazor app is configured for the wrong API port.

**Solution**:

1. Check what port the API is using:
   ```bash
   cd EmailManagementAPI
   dotnet run
   # Look for "Now listening on: http://localhost:XXXXX"
   ```

2. Update `BlazorEmailUI/appsettings.json`:
   ```json
   {
     "ApiSettings": {
       "BaseUrl": "http://localhost:XXXXX/api"  // Use the actual port
     }
   }
   ```

3. Restart the Blazor app

### Ticket Report Shows 404 Error

**Symptom**: When accessing the Ticket Report page (`/reports/tickets`), the browser console shows:
```
Error loading report: Response status code does not indicate success: 404 (Not Found).
```

**Root Causes**:
1. EmailManagementAPI server is not running
2. API is running on a different port than configured
3. Incorrect API base URL in configuration

**Solution**:

1. **Verify API is running**:
   ```bash
   cd EmailManagementAPI
   dotnet run
   # Check the output for: "Now listening on: http://localhost:XXXX"
   ```

2. **Update Blazor configuration** with the correct API URL:
   Edit `BlazorEmailUI/appsettings.json`:
   ```json
   {
     "ApiSettings": {
       "BaseUrl": "http://localhost:XXXX"  // Replace XXXX with actual API port
     }
   }
   ```

3. **Test the API endpoint directly**:
   - Open browser to `http://localhost:XXXX/api/Reports/tickets`
   - You should see JSON data (if authenticated) or 401 Unauthorized
   - If you get 404, the API server isn't running correctly

4. **Restart both applications**:
   - Stop and restart EmailManagementAPI
   - Stop and restart BlazorEmailUI
   - Both must be running simultaneously

### Attachment Download Connection Refused

**Symptom**: When trying to download attachments, the browser console shows:
```
GET http://localhost:5000/api/Attachments/.../download net::ERR_CONNECTION_REFUSED
```

**Root Cause**: Same as above - the EmailManagementAPI server is not running or is on a different port.

**Solution**: Follow the same steps as "Ticket Report Shows 404 Error" above.

**Additional Checks**:
1. **Verify attachments exist in database**:
   ```sql
   SELECT TOP 10 Id, FileName, FilePath FROM dbo.Attachments;
   ```

2. **Verify attachment files exist on disk**:
   - Check the FilePath column from the query above
   - Ensure the files actually exist at those locations
   - Default location is usually `C:\EmailAttachments\` on Windows

3. **Check attachment storage path** in API configuration:
   Edit `EmailManagementAPI/appsettings.json`:
   ```json
   {
     "AppSettings": {
       "AttachmentStoragePath": "C:\\EmailAttachments"  // Verify this path
     }
   }
   ```

### CORS Errors

**Symptom**: Browser console shows CORS policy errors

**Solution**: The Web API already has CORS enabled with `AllowAll` policy. This shouldn't be an issue unless you modified the API configuration.

Check `EmailManagementAPI/Program.cs` has:
```csharp
app.UseCors("AllowAll");
```

## Web API Issues

### HTTP 500 Internal Server Error - "Connection string not found"

**Symptom**: Login or any API request fails with HTTP 500 error. The API logs show:
```
System.InvalidOperationException: Connection string not found
   at EmailManagementAPI.Services.DatabaseService..ctor(IConfiguration configuration, ILogger`1 logger)
```

**Root Cause**: The `appsettings.json` file is missing or doesn't contain the `ConnectionStrings` section.

**Solution**:

1. **Ensure `appsettings.json` exists** in the `EmailManagementAPI` folder:
   ```bash
   # If running from source
   cd EmailManagementAPI
   
   # Check if file exists
   dir appsettings.json
   
   # If not, copy from template
   copy appsettings.template.json appsettings.json
   ```

2. **If running from Release/Publish folder**, make sure the `appsettings.json` is copied:
   ```bash
   # From your Release folder (e.g., bin\Release\net7.0)
   copy ..\..\..\appsettings.json .
   
   # Or re-build/publish to copy automatically
   cd EmailManagementAPI
   dotnet build
   dotnet run
   ```

3. **Verify the `appsettings.json` content**:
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
       "DefaultConnection": "Data Source=LAPTOP-KCLULSF0\\SQLEXPRESS;Database=MailDb;Integrated Security=True;Persist Security Info=False;Pooling=False;MultipleActiveResultSets=False;Encrypt=False;TrustServerCertificate=False"
     },
     "Jwt": {
       "Key": "YourSuperSecretKeyThatIsAtLeast32CharactersLong!",
       "Issuer": "EmailManagementAPI",
       "Audience": "EmailManagementClient"
     }
   }
   ```

4. **Run from the project directory** (recommended for development):
   ```bash
   cd EmailManagementAPI
   dotnet run
   ```
   
   This will automatically find the `appsettings.json` file in the project root.

### API Won't Start

**Symptom**: Error when running `dotnet run` in EmailManagementAPI

**Common Causes**:

1. **Port already in use**:
   ```
   Error: Failed to bind to address http://localhost:5000: address already in use.
   ```
   
   Solution: Kill the process using the port or change the port in `Properties/launchSettings.json`

2. **Missing appsettings.json**:
   ```
   Could not find connection string 'DefaultConnection'
   ```
   
   Solution: Copy the template:
   ```bash
   copy appsettings.template.json appsettings.json
   ```

3. **Database connection error**:
   ```
   A network-related or instance-specific error occurred
   ```
   
   Solution: Verify SQL Server is running and connection string is correct in `appsettings.json`

### Swagger Not Showing

**Symptom**: http://localhost:5000/swagger shows 404

**Cause**: Swagger is only enabled in Development mode

**Solution**: Set environment variable:
```bash
# Windows Command Prompt
set ASPNETCORE_ENVIRONMENT=Development
dotnet run

# Windows PowerShell
$env:ASPNETCORE_ENVIRONMENT="Development"
dotnet run

# Linux/Mac
export ASPNETCORE_ENVIRONMENT=Development
dotnet run
```

## Database Issues

### Cannot Connect to Database

**Symptom**: 
```
A network-related or instance-specific error occurred while establishing a connection to SQL Server.
The server was not found or was not accessible.
```

**Solutions**:

1. **Verify SQL Server is running**:
   ```powershell
   # Check SQL Server service status
   Get-Service -Name "MSSQL*"
   
   # Start if stopped
   Start-Service -Name "MSSQL$SQLEXPRESS"
   ```

2. **Verify instance name**:
   
   Your connection string should match your actual SQL Server instance:
   ```
   Data Source=LAPTOP-KCLULSF0\SQLEXPRESS;Database=MailDb;...
   ```
   
   To find your instance name, run:
   ```sql
   SELECT @@SERVERNAME
   ```

3. **Test connection with SQL Server Management Studio (SSMS)**:
   - Open SSMS
   - Connect using: `LAPTOP-KCLULSF0\SQLEXPRESS`
   - If this fails, your SQL Server isn't accessible

4. **Enable TCP/IP protocol**:
   - Open SQL Server Configuration Manager
   - Navigate to SQL Server Network Configuration
   - Enable TCP/IP protocol
   - Restart SQL Server service

### Database Schema Not Created

**Symptom**: Errors about missing tables when running the application

**Solution**: The Windows Service or API should create tables automatically on first run.

If tables aren't created:

1. **Run the Windows Service once**:
   ```bash
   cd mail-graph-sqlite
   dotnet run
   # Let it run for 10 seconds, then stop with Ctrl+C
   ```

2. **Verify tables were created**:
   ```sql
   USE MailDb;
   SELECT * FROM INFORMATION_SCHEMA.TABLES;
   ```

3. **If database doesn't exist, create it**:
   ```sql
   CREATE DATABASE MailDb;
   ```

## Windows Service Issues

### Service Won't Start

**Symptom**: Error when running the service

**Solutions**:

1. **Check connection string**:
   
   Verify `appsettings.json` exists and has correct connection string:
   ```bash
   copy appsettings.template.json appsettings.json
   ```

2. **Verify Microsoft.Graph credentials**:
   
   The service needs valid Azure AD credentials to access Microsoft Graph API.
   
   Check `EmailConfiguration` table has valid entries:
   ```sql
   SELECT * FROM EmailConfiguration;
   ```

3. **Check logs**:
   
   Look in the `logs` folder for error details.

## IIS Deployment Issues

### HTTP Error 500.19 (Error Code 0x8007000d)

**Symptom**: Internal Server Error when accessing IIS-hosted site

**Cause**: ASP.NET Core Module not installed

**Solution**:
1. Download and install [ASP.NET Core 8.0 Hosting Bundle](https://dotnet.microsoft.com/download/dotnet/8.0)
2. Restart IIS: `net stop was /y && net start w3svc`
3. Verify AspNetCoreModuleV2 is installed in IIS modules

**Complete IIS troubleshooting**: See `BlazorEmailUI/IIS_DEPLOYMENT_GUIDE.md`

### HTTP Error 500.30

**Symptom**: In-Process Start Failure

**Solutions**:
1. Enable stdout logging in web.config
2. Check Event Viewer → Windows Logs → Application
3. Verify appsettings.json exists in published folder
4. Verify Web API URL is correct in appsettings.json

### HTTP Error 502.5

**Symptom**: Process Failure

**Solutions**:
1. Verify .NET 8.0 runtime is installed
2. Check Application Pool is set to "No Managed Code"
3. Verify folder permissions for IIS_IUSRS
4. Check if Web API is accessible from IIS server

## General Debugging Tips

### Enable Detailed Logging

Update `appsettings.json`:
```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Debug",
      "Microsoft.AspNetCore": "Information"
    }
  }
}
```

### Test Components Independently

1. **Test Database Connection**:
   ```sql
   -- Run in SSMS
   SELECT @@VERSION;
   USE MailDb;
   SELECT * FROM Users;
   ```

2. **Test Web API**:
   ```bash
   cd EmailManagementAPI
   dotnet run
   # Open browser to http://localhost:5000/swagger
   ```

3. **Test Blazor UI**:
   ```bash
   cd BlazorEmailUI
   dotnet run
   # Open browser to https://localhost:7001
   ```

### Verify Prerequisites

Ensure you have installed:
- [ ] .NET 7.0 SDK (for Windows Service and Web API)
- [ ] .NET 8.0 SDK (for Blazor UI)
- [ ] SQL Server 2019 or later
- [ ] SQL Server Management Studio (optional but recommended)
- [ ] ASP.NET Core 8.0 Hosting Bundle (for IIS deployment)

Check versions:
```bash
dotnet --list-sdks
dotnet --list-runtimes
```

## Getting Help

If you're still experiencing issues:

1. Check the logs in the `logs` folder
2. Review the documentation:
   - QUICKSTART.md - Quick setup guide
   - SETUP_GUIDE.md - Comprehensive guide
   - BlazorEmailUI/README.md - Blazor-specific docs
   - BlazorEmailUI/IIS_DEPLOYMENT_GUIDE.md - IIS deployment
3. Verify all prerequisites are installed
4. Test each component independently
5. Enable debug logging for more details

## Data Issues

### No Tickets Showing in Web Application

**Symptom**: Emails are stored in database (EmailDump table) but no tickets appear in the web application.

**Root Cause**: Interactions (tickets) haven't been created from the emails. Emails need to be linked to Interaction records to appear in the web UI.

**Solution**:

**Option 1: Using SQL Script (Quickest)**

1. Open SQL Server Management Studio
2. Open the file: `SQL/ManualInteractionCreation.sql`
3. Execute the entire script
4. Verify interactions were created

**Option 2: Using SQL Server Agent Job (Automated)**

1. Create the stored procedure:
   - Open and run `SQL/CreateInteractionsFromEmails.sql`

2. Create the SQL Agent Job:
   - Open and run `SQL/CreateSQLAgentJob.sql`
   - This will create a job that runs every 2 minutes

3. Manually trigger the job (or wait 2 minutes):
   ```sql
   EXEC msdb.dbo.sp_start_job @job_name = N'CreateInteractionsFromEmails';
   ```

4. Check job history:
   ```sql
   SELECT TOP 10
       job.name,
       history.run_date,
       history.run_time,
       CASE history.run_status
           WHEN 1 THEN 'Succeeded'
           WHEN 0 THEN 'Failed'
       END AS Status,
       history.message
   FROM msdb.dbo.sysjobs job
   INNER JOIN msdb.dbo.sysjobhistory history ON job.job_id = history.job_id
   WHERE job.name = 'CreateInteractionsFromEmails'
   ORDER BY history.run_date DESC, history.run_time DESC;
   ```

**Option 3: Using Windows Service (Production Recommended)**

The Windows Service (`InteractionCreationService`) should automatically create interactions every 2 minutes. If it's not working:

1. Verify the service is running:
   - Check Windows Services
   - Or run the console application directly for testing

2. Check the logs at `logs/email-service.log`:
   ```
   Look for: "Interaction creation cycle started"
   ```

3. Verify configuration in `appsettings.json`:
   ```json
   {
     "AppSettings": {
       "InteractionPollingIntervalSeconds": 120
     }
   }
   ```

**Verification**:

After running any option, verify with SQL:

```sql
-- Check if interactions were created
SELECT COUNT(*) AS TotalInteractions FROM dbo.Interactions;

-- View recent interactions
SELECT TOP 10 TicketId, Name, EmailId, Subject, Status, CreatedAt
FROM dbo.Interactions
ORDER BY CreatedAt DESC;

-- Check emails still without interactions
SELECT COUNT(*) AS EmailsWithoutInteractions
FROM dbo.EmailDump
WHERE InteractionId IS NULL AND Direction = 'Incoming';
```

**See Also**: Check the `SQL/README.md` file for complete documentation on all three methods.

## Common Error Messages and Solutions

| Error | Cause | Solution |
|-------|-------|----------|
| "404 Not Found" on /api/Auth/login | API not running or wrong URL | Start Web API, verify URL in appsettings.json |
| "Connection refused" | Service not accessible | Check firewall, verify service is running |
| "Login failed for user" | Database credentials wrong | Update connection string |
| "Cannot open database" | Database doesn't exist | Create MailDb database |
| "500.19 Error Code 0x8007000d" | ASP.NET Core Module missing | Install Hosting Bundle, restart IIS |
| "Port already in use" | Another app using the port | Change port or stop other app |
| "Token validation failed" | JWT configuration mismatch | Ensure API and Blazor use same JWT settings |
| "No tickets in web app" | Interactions not created | Run SQL scripts or start Windows Service |

## Quick Checklist

Before reporting an issue, verify:

- [ ] SQL Server is running
- [ ] MailDb database exists
- [ ] Connection strings are correct in all appsettings.json files
- [ ] Web API is running on http://localhost:5000
- [ ] Blazor UI appsettings.json points to http://localhost:5000/api
- [ ] You can access http://localhost:5000/swagger
- [ ] Both terminals (API and Blazor) are running
- [ ] No firewall blocking the ports
- [ ] All .NET SDKs are installed
