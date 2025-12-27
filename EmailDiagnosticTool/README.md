# Email Diagnostic Tool

## Purpose
This standalone diagnostic tool fetches **ALL** emails from the last 7 days for both email configurations and stores them in a new `EmailDumpNew` table **without any validation, duplicate checking, or business logic**.

This allows you to:
- Compare `EmailDumpNew` (all emails) vs `EmailDump` (emails processed by main service)
- Identify missing emails
- Analyze gaps in email collection

## Features
- ✅ Fetches from last 7 days for all active email configurations
- ✅ NO duplicate detection - inserts every email found
- ✅ NO delivery failure bypass logic
- ✅ NO checkpoint/metadata logic
- ✅ Creates `EmailDumpNew` table automatically
- ✅ Separate logging: `Logs/EmailDiagnostic_YYYYMMDD.log`

## Setup

1. **Copy appsettings.json from main console app:**
   ```bash
   copy ..\appsettings.json appsettings.json
   ```

2. **Or update ConnectionStrings in appsettings.json:**
   ```json
   {
     "ConnectionStrings": {
       "DefaultConnection": "Server=YOUR_SERVER;Database=YOUR_DATABASE;Integrated Security=true;TrustServerCertificate=true;"
     }
   }
   ```

## Build

```bash
dotnet build EmailDiagnosticTool.csproj
```

## Run

```bash
dotnet run --project EmailDiagnosticTool.csproj
```

Or after building:
```bash
cd bin\Debug\net8.0
EmailDiagnosticTool.exe
```

## Output

The tool will:
1. Create `EmailDumpNew` table if it doesn't exist
2. Fetch all emails from last 7 days for each active email configuration
3. Insert emails into `EmailDumpNew` (no validation)
4. Log progress to `Logs/EmailDiagnostic_YYYYMMDD.log`
5. Print summary of emails fetched

## Analysis Queries

After running the diagnostic tool, use these queries to identify missing emails:

```sql
-- 1. Count comparison
SELECT 'EmailDump' AS TableName, COUNT(*) AS EmailCount FROM dbo.EmailDump
UNION ALL
SELECT 'EmailDumpNew', COUNT(*) FROM dbo.EmailDumpNew;

-- 2. Find emails in EmailDumpNew but missing from EmailDump
SELECT 
    edn.InternetMessageId,
    edn.Subject,
    edn.FromEmailId,
    edn.ReceivedDateTimeUtc,
    edn.EmailConfigId
FROM dbo.EmailDumpNew edn
WHERE NOT EXISTS (
    SELECT 1 
    FROM dbo.EmailDump ed 
    WHERE ed.InternetMessageId = edn.InternetMessageId
      AND ed.FromEmailId = edn.FromEmailId
      AND ed.ReceivedDateTimeUtc = edn.ReceivedDateTimeUtc
)
ORDER BY edn.ReceivedDateTimeUtc DESC;

-- 3. Count missing emails by EmailConfigId
SELECT 
    edn.EmailConfigId,
    ec.EmailId,
    COUNT(*) AS MissingEmailCount
FROM dbo.EmailDumpNew edn
LEFT JOIN dbo.EmailConfiguration ec ON edn.EmailConfigId = ec.Id
WHERE NOT EXISTS (
    SELECT 1 
    FROM dbo.EmailDump ed 
    WHERE ed.InternetMessageId = edn.InternetMessageId
      AND ed.FromEmailId = edn.FromEmailId
      AND ed.ReceivedDateTimeUtc = edn.ReceivedDateTimeUtc
)
GROUP BY edn.EmailConfigId, ec.EmailId;

-- 4. Emails by date (last 7 days)
SELECT 
    CAST(ReceivedDateTimeUtc AS DATE) AS EmailDate,
    EmailConfigId,
    COUNT(*) AS EmailCount
FROM dbo.EmailDumpNew
GROUP BY CAST(ReceivedDateTimeUtc AS DATE), EmailConfigId
ORDER BY EmailDate DESC, EmailConfigId;

-- 5. Cleanup EmailDumpNew (run after analysis)
-- TRUNCATE TABLE dbo.EmailDumpNew;
-- DROP TABLE dbo.EmailDumpNew;
```

## Important Notes

- This tool is for **diagnostic purposes only**
- It does NOT replace the main email polling service
- EmailDumpNew table uses same schema as EmailDump but with extra flag `FetchedByDiagnosticTool = 1`
- Running multiple times will skip duplicates (primary key on Id)
- The tool fetches from Graph API - may take several minutes depending on email volume
- Recommended to run during off-peak hours to avoid API throttling

## Troubleshooting

**Issue:** "Connection string not found"
- **Fix:** Copy `appsettings.json` from parent directory or update ConnectionStrings

**Issue:** "Access token acquisition failed"
- **Fix:** Verify TenantId, ClientId, ClientSecret in EmailConfiguration table

**Issue:** "Too many requests"
- **Fix:** Graph API throttling - wait and retry, or fetch smaller date range

**Issue:** Taking too long
- **Fix:** Normal for large mailboxes - check log file for progress
