```markdown
# mail-graph-sqlserver

A .NET solution for reading emails from Microsoft Graph API and storing/viewing them with SQL Server.

## Projects

### mail-graph-sqlite (Console App)
C# Console app that reads a service mailbox via Microsoft Graph (app-only) and stores emails into Microsoft SQL Server (tested with SQL Server 2019).

### MailGraph.Api (Web API)
ASP.NET Core Web API for accessing stored emails. Provides RESTful endpoints for:
- `GET /api/emails` - List emails with pagination
- `GET /api/emails/{id}` - Get a specific email
- `GET /api/emails/search?q=term` - Search emails

### MailGraph.Web (Blazor UI)
Blazor Server web application for viewing and searching emails with a user-friendly interface.

### MailGraph.Shared (Class Library)
Shared models and data access layer used by both the API and Blazor Web projects.

## Features
- App-only (client credentials) OAuth 2.0 via MSAL
- Reads messages for a specified mailbox and stores:
  - unique DB id, Graph message id, internet message id, subject
  - body HTML and plain-text extracted body
  - sentTo, sentFrom, cc, bcc, sent/received timestamps
  - raw Graph JSON of the message for diagnostics
- Checkpointing with last_run_utc to process only new messages (safe for scheduled Task Scheduler runs)
- Structured logging (Serilog) to console and rolling file
- Retry/backoff for transient Graph errors
- Idempotent inserts (avoids duplicates on overlapping runs) based on MessageId UNIQUE constraint
- Web API for programmatic access to emails
- Blazor UI for browsing and searching emails

## Configuration

### Console App (mail-graph-sqlite)
Put your SQL Server connection string into ConnectionStrings:DefaultConnection in appsettings.json.
Example:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=your-server;Database=MailDb;User Id=dbuser;Password=DB_PASSWORD;TrustServerCertificate=True;Encrypt=True;"
  },
  "AppSettings": {
    "TenantId": "your-tenant-id",
    "ClientId": "your-client-id",
    "ClientSecret": "your-client-secret",
    "MailboxUserPrincipalName": "mailbox@yourdomain.com"
  }
}
```

### Web API (MailGraph.Api) and Blazor UI (MailGraph.Web)
Configure the SQL Server connection string in each project's appsettings.json:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=your-server;Database=MailDb;User Id=dbuser;Password=DB_PASSWORD;TrustServerCertificate=True;Encrypt=True;"
  }
}
```

## Security
- Do not check secrets (client secret, DB password) into source control.
- For production, consider storing secrets in Azure Key Vault or using managed identities.

## Build & Run

### Build all projects
```bash
dotnet build MailGraphSqlite.sln
```

### Run Console App (to sync emails)
```bash
dotnet run --project mail-graph-sqlite.csproj
```

### Run Web API
```bash
dotnet run --project MailGraph.Api/MailGraph.Api.csproj
```
The API will be available at `https://localhost:5001` (or the configured port).

### Run Blazor UI
```bash
dotnet run --project MailGraph.Web/MailGraph.Web.csproj
```
The web app will be available at `https://localhost:5002` (or the configured port).

### Publish for Windows Task Scheduler (Console App)
```bash
dotnet publish mail-graph-sqlite.csproj -c Release -r win-x64 --self-contained false -o publish
```

## Task Scheduler notes
- Use an absolute connection string and ensure the scheduled task runs as a service account that can read the publish folder.
- The app uses a metadata key "last_run_utc" stored in the Metadata table in the database. Each run:
  - Reads last_run_utc (defaults to UTC now - 7 days on first run),
  - Queries messages receivedDateTime >= last_run_utc and < nowUtc,
  - Inserts messages idempotently,
  - Updates last_run_utc to nowUtc on successful completion.
```