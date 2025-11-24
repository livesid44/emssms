# Blazor Email Management UI - IIS Deployment Guide

This guide provides step-by-step instructions for deploying the Blazor Email Management application to IIS.

## Prerequisites

1. **Windows Server** with IIS installed
2. **.NET 8.0 Runtime** (ASP.NET Core Runtime) - [Download](https://dotnet.microsoft.com/download/dotnet/8.0)
3. **ASP.NET Core Hosting Bundle** for IIS - [Download](https://dotnet.microsoft.com/download/dotnet/8.0)
4. **IIS with ASP.NET Core Module** installed

## Step 1: Install Prerequisites

### Install .NET 8.0 Hosting Bundle

1. Download the **ASP.NET Core 8.0 Runtime (Hosting Bundle)** from Microsoft
2. Run the installer
3. **Restart IIS** after installation:
   ```powershell
   net stop was /y
   net start w3svc
   ```

### Verify Installation

Check that the ASP.NET Core Module is installed:
```powershell
Get-WindowsFeature -Name Web-Server
Get-Module -ListAvailable -Name IISAdministration
```

## Step 2: Publish the Application

### Option A: Using Visual Studio

1. Right-click on the `BlazorEmailUI` project
2. Select **Publish**
3. Choose **Folder** as the target
4. Set publish location (e.g., `C:\Publish\BlazorEmailUI`)
5. Click **Publish**

### Option B: Using .NET CLI

```powershell
cd BlazorEmailUI
dotnet publish -c Release -o C:\Publish\BlazorEmailUI
```

## Step 3: Prepare IIS

### Create Application Pool

1. Open **IIS Manager**
2. Right-click **Application Pools** → **Add Application Pool**
3. Settings:
   - **Name**: `BlazorEmailUIPool`
   - **.NET CLR Version**: **No Managed Code** (important!)
   - **Managed Pipeline Mode**: Integrated
4. Click **OK**

### Configure Application Pool

1. Select `BlazorEmailUIPool`
2. Click **Advanced Settings**
3. Set:
   - **Start Mode**: AlwaysRunning (for better performance)
   - **Idle Time-out (minutes)**: 0 (or desired value)
   - **Identity**: ApplicationPoolIdentity (or custom account)

### Create Website

1. In IIS Manager, right-click **Sites** → **Add Website**
2. Settings:
   - **Site name**: BlazorEmailUI
   - **Application pool**: BlazorEmailUIPool
   - **Physical path**: `C:\Publish\BlazorEmailUI`
   - **Binding Type**: http
   - **Port**: 80 (or 5001, or any available port)
   - **Host name**: (optional, e.g., `email.yourdomain.com`)
3. Click **OK**

## Step 4: Configure Application

### Update appsettings.json

Create or update `C:\Publish\BlazorEmailUI\appsettings.json`:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*",
  "ApiBaseUrl": "http://localhost:5000",
  "ApiSettings": {
    "BaseUrl": "http://localhost:5000"
  }
}
```

**Important**: Update `ApiBaseUrl` to point to your actual Web API URL (e.g., `https://api.yourdomain.com`).

### Set Folder Permissions

1. Right-click the publish folder `C:\Publish\BlazorEmailUI`
2. Select **Properties** → **Security**
3. Click **Edit** → **Add**
4. Add `IIS_IUSRS` and `IIS AppPool\BlazorEmailUIPool`
5. Grant **Read & Execute** permissions

### Create Logs Folder

Create a logs folder for diagnostics:
```powershell
New-Item -ItemType Directory -Path "C:\Publish\BlazorEmailUI\logs" -Force
```

## Step 5: Configure web.config

The `web.config` file should be automatically created during publish. If not, create it manually:

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <location path="." inheritInChildApplications="false">
    <system.webServer>
      <handlers>
        <add name="aspNetCore" path="*" verb="*" modules="AspNetCoreModuleV2" resourceType="Unspecified" />
      </handlers>
      <aspNetCore processPath="dotnet" 
                  arguments=".\BlazorEmailUI.dll" 
                  stdoutLogEnabled="true" 
                  stdoutLogFile=".\logs\stdout" 
                  hostingModel="inprocess">
        <environmentVariables>
          <environmentVariable name="ASPNETCORE_ENVIRONMENT" value="Production" />
        </environmentVariables>
      </aspNetCore>
    </system.webServer>
  </location>
</configuration>
```

## Step 6: Test the Deployment

1. **Start the Website** in IIS Manager
2. Browse to `http://localhost:80` (or your configured port)
3. You should see the Blazor Email UI login page

## Troubleshooting

### HTTP Error 500.19 - Error Code 0x8007000d

**Cause**: Malformed or missing web.config, or ASP.NET Core Module not installed.

**Solutions**:
1. Install the **ASP.NET Core 8.0 Hosting Bundle**
2. Restart IIS: `net stop was /y && net start w3svc`
3. Verify web.config is present and valid
4. Check that Application Pool has **No Managed Code**

### HTTP Error 500.30 - In-Process Start Failure

**Cause**: Missing .NET runtime or application startup error.

**Solutions**:
1. Verify .NET 8.0 Runtime is installed
2. Check Event Viewer → Windows Logs → Application for detailed errors
3. Enable stdout logging in web.config (`stdoutLogEnabled="true"`)
4. Check logs folder: `C:\Publish\BlazorEmailUI\logs\`

### HTTP Error 502.5 - Process Failure

**Cause**: Application failed to start.

**Solutions**:
1. Check appsettings.json for configuration errors
2. Verify API endpoint is accessible
3. Check Application Pool identity has proper permissions
4. Review stdout logs in the logs folder

### Connection Issues to API

**Symptoms**: Login fails, no data loads.

**Solutions**:
1. Verify Web API is running and accessible
2. Update `ApiBaseUrl` in appsettings.json to correct API URL
3. Configure CORS in Web API to allow IIS hostname
4. Check firewall rules allow traffic between Blazor UI and API

### SignalR Connection Failures

**Symptoms**: Real-time features not working.

**Solutions**:
1. Ensure WebSocket protocol is enabled in IIS:
   ```powershell
   Install-WindowsFeature -Name Web-WebSockets
   ```
2. Enable WebSockets for the site in IIS Manager
3. Check that Application Request Routing (ARR) affinity is enabled if using load balancer

## Enable HTTPS (Recommended for Production)

### Option 1: Use IIS Certificate

1. In IIS Manager, select the server
2. Open **Server Certificates**
3. **Create Self-Signed Certificate** (for testing) or import a real certificate
4. Add HTTPS binding to the website:
   - **Type**: https
   - **Port**: 443
   - **SSL Certificate**: Select your certificate

### Option 2: Use Let's Encrypt

Consider using a tool like [win-acme](https://www.win-acme.com/) for free SSL certificates.

## Performance Optimization

### Enable Response Compression

Add to Program.cs (already included):
```csharp
builder.Services.AddResponseCompression();
app.UseResponseCompression();
```

### Enable Static File Caching

In web.config, add:
```xml
<system.webServer>
  <staticContent>
    <clientCache cacheControlMode="UseMaxAge" cacheControlMaxAge="7.00:00:00" />
  </staticContent>
</system.webServer>
```

### Configure Application Pool Recycling

1. Select Application Pool
2. **Recycling** → Set recycling schedule
3. **Rapid-Fail Protection** → Configure failure detection

## Monitoring and Maintenance

### Enable Application Insights (Optional)

Add to BlazorEmailUI.csproj:
```xml
<PackageReference Include="Microsoft.ApplicationInsights.AspNetCore" Version="2.21.0" />
```

### Monitor with Event Viewer

Check:
- **Windows Logs → Application** for ASP.NET Core errors
- **Windows Logs → System** for IIS errors

### Regular Maintenance

1. Monitor disk space (especially logs folder)
2. Review IIS logs: `C:\inetpub\logs\LogFiles`
3. Keep .NET Runtime updated
4. Restart Application Pool weekly (optional)

## Production Checklist

Before going live:

- [ ] Install ASP.NET Core 8.0 Hosting Bundle
- [ ] Configure Application Pool with No Managed Code
- [ ] Set proper folder permissions (IIS_IUSRS, AppPool identity)
- [ ] Update appsettings.json with production API URL
- [ ] Configure HTTPS with valid SSL certificate
- [ ] Enable CORS on API for production domain
- [ ] Configure Windows Firewall rules
- [ ] Set up monitoring (Event Viewer, Application Insights)
- [ ] Configure backup for web.config and appsettings.json
- [ ] Test all features (login, tickets, interactions, actions)
- [ ] Set up log rotation for stdout logs
- [ ] Document server configuration

## Additional Resources

- [ASP.NET Core Hosting on IIS](https://docs.microsoft.com/en-us/aspnet/core/host-and-deploy/iis/)
- [ASP.NET Core Module](https://docs.microsoft.com/en-us/aspnet/core/host-and-deploy/aspnet-core-module)
- [Troubleshoot ASP.NET Core on IIS](https://docs.microsoft.com/en-us/aspnet/core/test/troubleshoot-azure-iis)

## Support

For issues specific to this application, check:
1. Application logs in `C:\Publish\BlazorEmailUI\logs\`
2. Windows Event Viewer → Application logs
3. IIS logs in `C:\inetpub\logs\LogFiles\`
4. Verify Web API is running and accessible
