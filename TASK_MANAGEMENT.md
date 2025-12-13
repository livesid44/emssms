# Task Management System

This application has been extended with comprehensive task management capabilities, including server inventory, application inventory, developer management, and task tracking.

## Features

### 1. Server Inventory Management
- Track server details including IP address, operating system, environment (Dev/Test/Prod)
- Store server credentials securely (encrypted password field)
- Manage access details and server status
- Link servers to applications

### 2. Application Inventory Management
- Maintain application catalog with version information
- Track technology stack and status
- Store repository and documentation URLs
- Map applications to servers and developers

### 3. Developer Management
- Store developer profiles with employee ID, contact info
- Track skills, roles, and team assignments
- Manage developer status (Active/Inactive/On Leave)
- Associate developers with applications

### 4. Task Management
- Create tasks manually or from emails
- Assign tasks to developers
- Track task status (Open, In Progress, On Hold, Completed, Closed)
- Set priority levels (Low, Medium, High, Critical)
- Categorize tasks by type (Task, Bug, Enhancement, Support)
- Link tasks to servers, applications, and emails
- Track estimated and actual hours
- Record due dates and completion dates

### 5. Email to Task Conversion
- Automatically convert helpdesk emails to tasks
- Extract priority from email subject keywords
- Link tasks to original emails for reference
- Auto-generate task numbers (TASK-00001, TASK-00002, etc.)

### 6. Document Management
- Upload and store BRD (Business Requirements Document) files
- Associate documents with tasks, applications, or servers
- Support for multiple file types (PDF, Word, Excel, etc.)
- Track file metadata (size, type, upload date)

### 7. Relationship Mapping
- Server-to-Application mapping (Primary, Secondary, Backup)
- Application-to-Developer mapping (Owner, Contributor, Reviewer)
- Task-to-Entity mapping (Application, Server, Email)

## Database Schema

The following tables are created automatically:

- **ServerInventory**: Server details and credentials
- **ApplicationInventory**: Application catalog
- **Developers**: Developer profiles and information
- **Tasks**: Task records with assignments and tracking
- **DocumentAttachments**: File uploads and associations
- **ServerApplicationMapping**: Server-Application relationships
- **ApplicationDeveloperMapping**: Developer-Application assignments

## Usage Examples

### Fetch Emails (Default Mode)
```bash
dotnet run
# or explicitly
dotnet run fetch-emails
```

### Setup Demo Data
Creates sample servers, applications, and developers with mappings:
```bash
dotnet run setup-demo-data
```

### Create Task from Email Demo
Demonstrates creating a task from an email with priority detection:
```bash
dotnet run create-task-demo
```

### Show Help
```bash
dotnet run help
```

## Configuration

Add the following to your `appsettings.json`:

```json
{
  "AppSettings": {
    "TenantId": "your-tenant-id",
    "ClientId": "your-client-id",
    "ClientSecret": "your-client-secret",
    "MailboxUserPrincipalName": "helpdesk@yourdomain.com",
    "PageSize": 50,
    "LogFilePath": "logs/app.log",
    "LogLevel": "Information",
    "DocumentUploadDirectory": "uploads"
  },
  "ConnectionStrings": {
    "DefaultConnection": "Server=your-server;Database=MailDb;User Id=dbuser;Password=your-password;TrustServerCertificate=True;Encrypt=True;"
  }
}
```

## Programmatic Usage

### Create a Server
```csharp
var server = new ServerInventory
{
    ServerName = "PROD-WEB-01",
    IpAddress = "192.168.1.10",
    OperatingSystem = "Windows Server 2019",
    Environment = "Production",
    Status = "Active",
    Username = "admin",
    CreatedBy = "Admin"
};
taskHelper.CreateServer(server);
```

### Create an Application
```csharp
var app = new ApplicationInventory
{
    ApplicationName = "Email System",
    ApplicationCode = "EMS",
    Version = "1.0.0",
    Technology = ".NET 7.0",
    Status = "Active",
    CreatedBy = "Admin"
};
taskHelper.CreateApplication(app);
```

### Create a Developer
```csharp
var developer = new Developer
{
    EmployeeId = "EMP001",
    FullName = "John Doe",
    Email = "john.doe@example.com",
    Role = "Senior Developer",
    Skills = "C#, SQL Server",
    Team = "Backend Team",
    Status = "Active",
    CreatedBy = "Admin"
};
taskHelper.CreateDeveloper(developer);
```

### Create Task from Email
```csharp
var task = taskHelper.CreateTaskFromEmail(emailRecord, developerId, developerName);
```

### Upload Document
```csharp
var docManager = new DocumentManager(db, "uploads", logger);
var document = docManager.UploadBRD("path/to/document.pdf", taskId, "Admin");
```

### Map Entities
```csharp
// Map server to application
taskHelper.MapServerToApplication(serverId, applicationId, "Primary");

// Map developer to application
taskHelper.MapDeveloperToApplication(developerId, applicationId, "Owner");
```

## Priority Detection

The system automatically detects task priority from email subjects:
- **Critical**: Contains "urgent", "critical", or "emergency"
- **High**: Contains "high priority" or "important"
- **Low**: Contains "low priority" or "minor"
- **Medium**: Default for all other cases

## Security Considerations

1. **Credential Storage**: The `EncryptedPassword` field in ServerInventory should store encrypted passwords. Implement encryption before storing sensitive data in production.

2. **Document Storage**: Files are stored in the `DocumentUploadDirectory`. Ensure this directory has appropriate permissions and is backed up regularly.

3. **SQL Injection**: All database operations use parameterized queries to prevent SQL injection.

4. **Access Control**: Consider implementing role-based access control for production deployments.

## Integration Workflow

1. Emails are fetched from Microsoft Graph
2. Emails are stored in the Emails table
3. Helpdesk emails can be automatically converted to tasks
4. Tasks are assigned to developers
5. Developers work on tasks related to applications
6. Applications are deployed on servers
7. Documents (BRDs, designs) are uploaded and linked to tasks
8. Task status is tracked through completion

## Future Enhancements

- Web UI for task management
- Email notifications for task assignments
- Task comments and activity log
- Task dependencies and workflows
- Reporting and analytics
- Real-time dashboard
- Integration with DevOps tools
- Mobile application support
