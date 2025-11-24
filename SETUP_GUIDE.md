# Email Management System - Enterprise Solution

A comprehensive email management solution using Microsoft Graph API with Windows Service, Web API, and Web Frontend for managing customer interactions.

## Features

### Windows Service
- ✅ Continuous email polling from Microsoft Graph API
- ✅ Support for multiple email configurations
- ✅ Automatic attachment download and storage
- ✅ IST timezone conversion
- ✅ Automatic interaction/ticket creation
- ✅ Configurable polling intervals

### Web API (ASP.NET Core)
- ✅ JWT-based authentication
- ✅ Role-based access control (Manager/Agent)
- ✅ RESTful API endpoints
- ✅ Swagger documentation
- ✅ CORS support for frontend integration

### Web Frontend
- ✅ Modern, responsive UI
- ✅ Login page with authentication
- ✅ Ticket list with filtering
- ✅ Assign tickets (Manager only)
- ✅ Email thread view
- ✅ Action recording with disposition/sub-disposition
- ✅ Reply email composer
- ✅ Export to CSV (Manager only)

### Database
- ✅ EmailConfiguration - Store multiple email account settings
- ✅ EmailDump - Store incoming and outgoing emails
- ✅ Attachments - Store attachment metadata
- ✅ Users - User authentication and roles
- ✅ Interactions - Ticket/interaction management
- ✅ Actions - Action history tracking
- ✅ Dispositions & SubDispositions - Master data

## Architecture

```
┌─────────────────────────────────────────────────────────────┐
│                     Microsoft Graph API                      │
└─────────────────────────────────────────────────────────────┘
                              ↓
┌─────────────────────────────────────────────────────────────┐
│              Windows Service (Background Workers)            │
│  ┌────────────────────┐     ┌───────────────────────────┐  │
│  │ Email Polling      │     │ Interaction Creation      │  │
│  │ Service            │     │ Service                   │  │
│  └────────────────────┘     └───────────────────────────┘  │
└─────────────────────────────────────────────────────────────┘
                              ↓
┌─────────────────────────────────────────────────────────────┐
│                   SQL Server Database                        │
└─────────────────────────────────────────────────────────────┘
                              ↑
┌─────────────────────────────────────────────────────────────┐
│                      Web API (REST)                          │
│  ┌──────────┐  ┌──────────────┐  ┌─────────────────────┐  │
│  │   Auth   │  │Interactions  │  │     Actions         │  │
│  └──────────┘  └──────────────┘  └─────────────────────┘  │
└─────────────────────────────────────────────────────────────┘
                              ↑
┌─────────────────────────────────────────────────────────────┐
│              Web Frontend (HTML/CSS/JavaScript)              │
│  ┌──────────┐  ┌─────────────┐  ┌──────────────────────┐  │
│  │  Login   │  │  Tickets    │  │  Interaction Detail  │  │
│  └──────────┘  └─────────────┘  └──────────────────────┘  │
└─────────────────────────────────────────────────────────────┘
```

## Prerequisites

- .NET 7.0 SDK or later
- SQL Server 2019 or later
- Microsoft Azure AD App Registration (for Graph API access)
- Windows Server 2016 or later (for Windows Service)

## Installation

### 1. Database Setup

1. Create a database in SQL Server:
```sql
CREATE DATABASE MailDb;
```

2. Copy the template configuration files and update if needed:
```bash
# Windows Service - copy appsettings.template.json to appsettings.json
copy appsettings.template.json appsettings.json

# Web API - copy EmailManagementAPI/appsettings.template.json to appsettings.json
copy EmailManagementAPI\appsettings.template.json EmailManagementAPI\appsettings.json
```

The template files include the connection string:
```json
"ConnectionStrings": {
  "DefaultConnection": "Data Source=LAPTOP-KCLULSF0\\SQLEXPRESS;Database=MailDb;Integrated Security=True;Persist Security Info=False;Pooling=False;MultipleActiveResultSets=False;Encrypt=False;TrustServerCertificate=False"
}
```

**Note:** Update the `Data Source` if your SQL Server instance name is different.

3. The database schema will be created automatically on first run.

### 2. Azure AD App Registration

1. Go to Azure Portal → Azure Active Directory → App registrations
2. Create a new registration
3. Note down:
   - Application (client) ID
   - Directory (tenant) ID
4. Create a client secret and note it down
5. Grant API permissions:
   - Microsoft Graph → Application permissions → Mail.Read
   - Click "Grant admin consent"

### 3. Email Configuration

Add email configurations to the database:
```sql
INSERT INTO EmailConfiguration (EmailId, TenantId, ClientId, ClientSecret, MailboxUserPrincipalName, IsActive, CreatedAt, CreatedBy)
VALUES ('mailbox@domain.com', 'your-tenant-id', 'your-client-id', 'your-client-secret', 'mailbox@domain.com', 1, GETUTCDATE(), 'System');
```

### 4. Windows Service Setup

1. Build the service:
```bash
cd /path/to/mail-graph-sqlite
dotnet publish -c Release -r win-x64 --self-contained false -o publish
```

2. Install as Windows Service:
```powershell
sc create EmailManagementService binPath="C:\path\to\publish\mail-graph-sqlite.exe" start=auto
sc start EmailManagementService
```

3. Configure service settings in `appsettings.json`:
```json
{
  "AppSettings": {
    "PollingIntervalSeconds": 60,
    "InteractionPollingIntervalSeconds": 120,
    "AttachmentStoragePath": "C:\\EmailAttachments"
  }
}
```

### 5. Web API Setup

1. Navigate to the API project:
```bash
cd EmailManagementAPI
```

2. Update `appsettings.json`:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=your-server;Database=MailDb;..."
  },
  "Jwt": {
    "Key": "YourSuperSecretKeyThatIsAtLeast32CharactersLong!",
    "Issuer": "EmailManagementAPI",
    "Audience": "EmailManagementClient"
  }
}
```

3. Run the API:
```bash
dotnet run
```

Or publish for production:
```bash
dotnet publish -c Release -o publish
```

The API will be available at `http://localhost:5000` (or configured port).

### 6. Web Frontend Setup

1. Update API URL in `WebFrontend/js/config.js`:
```javascript
const CONFIG = {
    API_BASE_URL: 'http://your-api-server:5000/api'
};
```

2. Host the frontend using any web server:
   - IIS
   - Apache
   - Nginx
   - Or use a simple HTTP server: `python -m http.server 8080`

3. Access the application at `http://localhost:8080`

## Default Login Credentials

- **Username**: `admin`
- **Password**: `Admin@123`

**Important**: Change this password in production!

## Configuration

### Email Polling Intervals

In `appsettings.json`:
```json
"AppSettings": {
  "PollingIntervalSeconds": 60,           // Email polling interval
  "InteractionPollingIntervalSeconds": 120 // Interaction creation interval
}
```

### Attachment Storage

Configure where attachments are stored:
```json
"AppSettings": {
  "AttachmentStoragePath": "C:\\EmailAttachments"
}
```

### JWT Configuration

For Web API authentication:
```json
"Jwt": {
  "Key": "YourSuperSecretKeyAtLeast32CharactersLong!",
  "Issuer": "EmailManagementAPI",
  "Audience": "EmailManagementClient"
}
```

## Usage

### Workflow

1. **Email Ingestion**:
   - Windows Service polls emails every configured interval
   - Emails are stored in EmailDump table
   - Attachments are downloaded and stored
   - Email addresses are extracted without names

2. **Interaction Creation**:
   - Background service automatically creates interactions from emails
   - Generates unique ticket IDs (format: TKT-YYYYMMDD-XXXXX)
   - Groups emails by sender

3. **Ticket Management**:
   - Managers can view all tickets
   - Agents can only view assigned tickets
   - Managers can assign tickets to agents
   - Users can view email threads and record actions

4. **Actions**:
   - Forward emails
   - Resolve tickets with disposition/sub-disposition
   - Reply to emails (saved as outgoing in EmailDump)

### API Endpoints

#### Authentication
- `POST /api/Auth/login` - User login

#### Interactions
- `GET /api/Interactions` - Get all interactions (filtered by role)
- `GET /api/Interactions/{id}` - Get interaction details
- `POST /api/Interactions/{id}/assign` - Assign ticket (Manager only)
- `GET /api/Interactions/{id}/emails` - Get email thread
- `POST /api/Interactions/export` - Export to CSV (Manager only)

#### Actions
- `POST /api/Actions` - Record an action
- `POST /api/Actions/reply` - Reply to email
- `GET /api/Actions/dispositions` - Get dispositions and sub-dispositions

Full API documentation available at `/swagger` when API is running.

## Security Considerations

1. **Change Default Credentials**: Update the admin password immediately
2. **Use Strong JWT Secret**: Use a cryptographically secure random key
3. **Enable HTTPS**: Configure SSL certificates for production
4. **Secure Connection Strings**: Use Azure Key Vault or encrypted config
5. **Network Security**: Restrict database access to specific IPs
6. **Regular Updates**: Keep all dependencies up to date

## Troubleshooting

### Windows Service Won't Start

Check event logs:
```powershell
Get-EventLog -LogName Application -Source EmailManagementService -Newest 10
```

### Email Not Being Retrieved

1. Check database for email configurations
2. Verify Azure AD permissions
3. Check service logs in `logs/email-service.log`
4. Verify mailbox credentials

### API Connection Issues

1. Check CORS settings in API
2. Verify JWT configuration
3. Check firewall rules
4. Review API logs

### Frontend Can't Connect

1. Update `API_BASE_URL` in `config.js`
2. Check browser console for errors
3. Verify API is running
4. Check CORS headers

## Development

### Building

```bash
# Build Windows Service
dotnet build

# Build Web API
cd EmailManagementAPI
dotnet build

# Frontend (no build required - static files)
```

### Running Tests

```bash
dotnet test
```

### Database Migrations

The application automatically creates and updates the database schema on startup.

## License

Copyright (c) 2024. All rights reserved.

## Support

For issues and questions, please create an issue in the repository.
