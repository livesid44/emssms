```markdown
# mail-graph-sqlserver

C# Console app that reads a service mailbox via Microsoft Graph (app-only) and stores emails into Microsoft SQL Server (tested with SQL Server 2019).

Now includes comprehensive **Task Management System** for tracking servers, applications, developers, and tasks!

## Email Management Features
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

## Task Management Features
- **Server Inventory Management**: Track servers with credentials and access details
- **Application Inventory**: Manage applications with version and technology information
- **Developer Management**: Maintain developer profiles with skills and team assignments
- **Task Creation & Tracking**: Create, assign, and track tasks with status and priority
- **Email to Task Conversion**: Automatically convert helpdesk emails to tasks
- **Document Management**: Upload and associate BRDs and other documents
- **Relationship Mapping**: Map servers to applications and developers to applications

For detailed task management documentation, see [TASK_MANAGEMENT.md](TASK_MANAGEMENT.md)

Important configuration
- Put your SQL Server connection string into ConnectionStrings:DefaultConnection in appsettings.json.
  Example:
  "ConnectionStrings": {
    "DefaultConnection": "Server=your-server;Database=MailDb;User Id=dbuser;Password=DB_PASSWORD;TrustServerCertificate=True;Encrypt=True;"
  }

- Make sure the DB exists (create the database MailDb) and the SQL user has CREATE TABLE or appropriate schema permissions for the first run, or create the tables manually.

Security
- Do not check secrets (client secret, DB password) into source control.
- For production, consider storing secrets in Azure Key Vault or using managed identities.

Build & Run
- Build:
  dotnet build
- Run (fetch emails - default):
  dotnet run
  dotnet run fetch-emails
- Run (setup demo data):
  dotnet run setup-demo-data
- Run (create task demo):
  dotnet run create-task-demo
- Show help:
  dotnet run help
- Publish for Windows Task Scheduler:
  dotnet publish -c Release -r win-x64 --self-contained false -o publish

Task Scheduler notes
- Use an absolute connection string and ensure the scheduled task runs as a service account that can read the publish folder.
- The app uses a metadata key "last_run_utc" stored in the Metadata table in the database. Each run:
  - Reads last_run_utc (defaults to UTC now - 7 days on first run),
  - Queries messages receivedDateTime >= last_run_utc and < nowUtc,
  - Inserts messages idempotently,
  - Updates last_run_utc to nowUtc on successful completion.
```