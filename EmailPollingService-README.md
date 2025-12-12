# Email Polling Service - Standalone Console Application

This directory contains the standalone console application for polling emails from Microsoft Graph API.

## Solution Files

The repository now has **two separate solution files**:

### 1. EmailPollingService.sln (This Console Application)
- **Project**: `mail-graph-sqlite.csproj`
- **Purpose**: Console/Worker service that polls emails from Microsoft Graph API and stores them in the database
- **Can be run independently**: Yes
- **Dependencies**: None (standalone)

### 2. EmailManagementSystem.sln (Web Applications)
- **Projects**: 
  - `EmailManagementAPI.csproj` - REST API backend
  - `BlazorEmailUI.csproj` - Blazor frontend UI
  - `mail-graph-sqlite.csproj` - Also included for convenience
- **Purpose**: Web-based email management system
- **Can be run independently**: Yes, but requires API and UI to work together

## Why Two Solutions?

Having separate solutions provides several benefits:

1. **Independent Development**: You can work on the console application without loading the entire web application
2. **Easier Branching**: Console app changes don't conflict with web app changes during merges
3. **Cleaner Builds**: Build only what you need
4. **Deployment Flexibility**: Deploy console service separately from web services

## How to Use

### Building the Console Application Only

```bash
# Using the standalone solution
dotnet build EmailPollingService.sln

# Or directly build the project
dotnet build mail-graph-sqlite.csproj
```

### Building the Entire System

```bash
# Using the main solution (includes all projects)
dotnet build EmailManagementSystem.sln
```

### Running the Console Application

```bash
# Run directly
dotnet run --project mail-graph-sqlite.csproj

# Or after building
dotnet run --project mail-graph-sqlite.csproj
```

## Files Included in This Console Application

- `Program.cs` - Entry point and service configuration
- `Database.cs` - Database operations
- `GraphHelper.cs` - Microsoft Graph API integration
- `GraphAuthProvider.cs` - Authentication for Graph API
- `Services/` - Background services for email polling
- `Models/` - Data models
- `Helpers/` - Utility classes
- `appsettings.json` - Configuration file

## Configuration

The console application uses `appsettings.json` for configuration. Key settings:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=...;Database=MailDb;..."
  },
  "AppSettings": {
    "PollingIntervalSeconds": 60,
    "PageSize": 50,
    "AttachmentStoragePath": "Attachments",
    "LogFilePath": "Logs"
  }
}
```

## Notes

- The console application can run as a Windows Service (uses `Microsoft.Extensions.Hosting.WindowsServices`)
- Email configurations are stored in the database (`EmailConfiguration` table)
- The application automatically excludes web project files via `.csproj` settings
- All datetime values are stored in UTC but converted to IST for display/logging
