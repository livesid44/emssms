# Configuration Files

This directory contains template configuration files for the Email Management System.

## Files

### appsettings.template.json
Template configuration file for the Windows Service (mail-graph-sqlite).

**Usage:**
```bash
copy appsettings.template.json appsettings.json
```

### EmailManagementAPI/appsettings.template.json
Template configuration file for the Web API.

**Usage:**
```bash
copy EmailManagementAPI\appsettings.template.json EmailManagementAPI\appsettings.json
```

## Connection String

Both template files are pre-configured with the following connection string:

```
Data Source=LAPTOP-KCLULSF0\SQLEXPRESS;Database=MailDb;Integrated Security=True;Persist Security Info=False;Pooling=False;MultipleActiveResultSets=False;Encrypt=False;TrustServerCertificate=False
```

### Customizing the Connection String

If your SQL Server instance name is different, update the `Data Source` value in your copied `appsettings.json` files.

**Examples:**

**Local SQL Server (default instance):**
```
Data Source=localhost;Database=MailDb;Integrated Security=True;TrustServerCertificate=True
```

**Named Instance:**
```
Data Source=YOUR-COMPUTER\SQLEXPRESS;Database=MailDb;Integrated Security=True;TrustServerCertificate=True
```

**SQL Server Authentication:**
```
Data Source=localhost;Database=MailDb;User Id=YourUsername;Password=YourPassword;TrustServerCertificate=True
```

## Email Polling Log Configuration

The console application supports detailed logging of all emails processed during polling runs. This feature is **disabled by default**.

### Enable Email Polling Log

Add these settings to the `AppSettings` section of your `appsettings.json`:

```json
"AppSettings": {
  "EnableEmailPollingLog": true,
  "EmailPollingLogPath": "logs/EmailPolling"
}
```

### Log Details

When enabled, the system creates a timestamped log file for each polling run:
- **File Format**: `EmailPolling_yyyyMMdd_HHmmss.txt`
- **Location**: Configured by `EmailPollingLogPath` (default: `logs/EmailPolling`)
- **Content**: Tab-delimited file with columns:
  - MessageID
  - InternetMessageID
  - ReceivedOn (UTC timestamp)
  - FromMailID
  - Subject
  - Status (Inserted or Duplicate)

### Example Configuration

Complete example of `appsettings.json` with email polling log enabled:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Data Source=localhost;Database=MailDb;Integrated Security=True;TrustServerCertificate=True"
  },
  "AppSettings": {
    "PollingIntervalSeconds": 60,
    "InteractionPollingIntervalSeconds": 120,
    "AttachmentStoragePath": "C:\\EmailAttachments",
    "PageSize": 50,
    "LogFilePath": "logs/email-service.log",
    "LogLevel": "Information",
    "EnableEmailPollingLog": true,
    "EmailPollingLogPath": "logs/EmailPolling",
    "ProcessHistoricalVideoLeads": false
  }
}
```

## Video Call Lead Processing

The console application automatically processes emails with subject "Lead Captured from Video Call":
- Extracts customer name, email ID, and phone number from HTML body
- Calls stored procedure `usp_pushvideolead` with extracted data
- **Does NOT insert** these emails into EmailDump table
- Logs processing status to email polling log (if enabled)

### Historical Processing (One-Time)

To process historical video call lead emails from December 1, 2025 onwards:

1. Set `ProcessHistoricalVideoLeads` to `true` in your `appsettings.json`:
   ```json
   "AppSettings": {
     "ProcessHistoricalVideoLeads": true
   }
   ```

2. Restart the console application

3. The service will process all historical emails once at startup

4. **Important**: Set `ProcessHistoricalVideoLeads` back to `false` after processing completes

**Note**: Historical processing extracts data from already-inserted emails and pushes to the stored procedure.

## Important Notes

1. **Security**: The `appsettings.json` files are in `.gitignore` to prevent committing sensitive credentials.
2. **Templates**: Always use the template files as a starting point and copy them to `appsettings.json`.
3. **Database**: Ensure the MailDb database exists before running the application.
4. **Permissions**: Ensure the application has appropriate permissions to connect to SQL Server.
5. **Email Polling Log**: This feature must be enabled in `appsettings.json` by setting `EnableEmailPollingLog` to `true`.
6. **Video Lead Processing**: Emails with subject "Lead Captured from Video Call" are automatically processed and NOT inserted into EmailDump.

## Quick Start

1. Copy template files:
   ```bash
   copy appsettings.template.json appsettings.json
   copy EmailManagementAPI\appsettings.template.json EmailManagementAPI\appsettings.json
   ```

2. Update connection strings if needed

3. Create the database:
   ```sql
   CREATE DATABASE MailDb;
   ```

4. Run the application - the schema will be created automatically

For detailed setup instructions, see:
- [QUICKSTART.md](QUICKSTART.md) - Quick setup guide
- [SETUP_GUIDE.md](SETUP_GUIDE.md) - Comprehensive documentation
