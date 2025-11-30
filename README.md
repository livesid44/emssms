# Helpdesk Management System

A comprehensive enterprise-class helpdesk ticket management system built with Microsoft technologies.

> **Note**: This is a standalone Helpdesk Management System. The Campaign Manager module is in a separate branch.

## Technology Stack

- **Framework**: ASP.NET Core 8.0 Blazor Web App (Server-side)
- **UI Library**: MudBlazor (Material Design components)
- **Database**: Microsoft SQL Server with Entity Framework Core
- **Authentication**: ASP.NET Core Identity with LDAP/Active Directory support
- **Email**: SMTP integration for notifications

## Features

### User-Facing Portal
- **Create Ticket**: Submit support tickets with file attachments
- **Check Status**: Look up ticket status by ticket number or email
- **Respond to Requests**: Provide additional information when requested
- **CAPTCHA Verification**: Simple text-based captcha for bot prevention

### Agent Portal
- **Dashboard**: Real-time statistics and metrics
- **Ticket Management**: View, assign, update, and resolve tickets
- **Comment System**: Internal notes and external communications
- **Email Notifications**: Template-based and custom email sending
- **SLA Tracking**: Visual indicators for SLA compliance

### Administration
- **User Management**: Create and manage agents with role-based access
- **LDAP Integration**: Authenticate users against Active Directory
- **Email Templates**: Customizable templates with placeholders
- **SMTP Configuration**: Configure email server settings
- **SLA Configuration**: Define response and resolution times by priority
- **Auto-Assignment Rules**: Automatically assign tickets based on criteria
- **Categories & Applications**: Organize tickets by application and category
- **Audit Logging**: Complete activity tracking
- **Reports**: Analytics and statistics

## Prerequisites

- **.NET 8.0 SDK** or later
- **Microsoft SQL Server** (2019 or later, or SQL Server Express/LocalDB)
- **Visual Studio 2022** or **VS Code** with C# extension

## Quick Start

### Option 1: Using Visual Studio

1. Open the solution file: `HelpdeskSystem.sln`
2. Set `HelpdeskSystem` as the startup project
3. Press F5 to build and run

### Option 2: Using Command Line

```bash
# Restore packages
dotnet restore

# Build the solution
dotnet build

# Run the application
cd HelpdeskSystem
dotnet run
```

### Configure the Database Connection

Edit `HelpdeskSystem/appsettings.json` and update the connection string:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=YOUR_SERVER;Database=HelpdeskDb;User Id=YOUR_USER;Password=YOUR_PASSWORD;TrustServerCertificate=True;Encrypt=True;"
  }
}
```

**For LocalDB (development):**
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=HelpdeskDb;Trusted_Connection=True;MultipleActiveResultSets=true"
  }
}
```

### Access the Application

Open your browser and navigate to:
- **HTTP**: http://localhost:5000
- **HTTPS**: https://localhost:5001

### Default Admin Credentials

On first run, the system creates a default administrator account:

- **Email**: admin@helpdesk.local
- **Password**: Admin@123

**⚠️ Important**: Change the default password immediately after first login!

## Database Initialization

The application automatically:
1. Creates the database if it doesn't exist
2. Creates all required tables
3. Seeds default data including:
   - Admin user
   - User roles (Admin, Agent, User)
   - Sample applications
   - Sample categories and sub-categories
   - Default email templates
   - Default SLA configurations

## Configuration

### appsettings.json

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Your SQL Server connection string"
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning",
      "Microsoft.EntityFrameworkCore": "Warning"
    }
  },
  "AllowedHosts": "*"
}
```

### SMTP Configuration

Configure SMTP settings through the admin portal at `/admin/smtp`:

| Setting | Description |
|---------|-------------|
| Host | SMTP server address (e.g., smtp.office365.com) |
| Port | SMTP port (587 for TLS, 465 for SSL) |
| Username | SMTP authentication username |
| Password | SMTP authentication password |
| From Email | Sender email address |
| From Name | Sender display name |
| Enable SSL | Enable SSL/TLS encryption |

### LDAP Configuration

Configure LDAP/Active Directory authentication at `/admin/ldap`:

| Setting | Description |
|---------|-------------|
| Server | LDAP server address |
| Port | LDAP port (389 or 636 for LDAPS) |
| Base DN | Base distinguished name (e.g., DC=company,DC=local) |
| Bind DN | Service account DN for binding |
| Bind Password | Service account password |
| User Search Filter | Filter for user lookup (e.g., `(sAMAccountName={0})`) |
| Use SSL | Enable LDAPS |

## User Roles

| Role | Permissions |
|------|-------------|
| Admin | Full system access including configuration |
| Agent | View and manage assigned tickets |
| User | View own tickets only |

## API Endpoints

The application uses Blazor Server (SignalR) for real-time communication. All data operations are performed through server-side services.

## Security Considerations

1. **Change Default Credentials**: Update the admin password immediately
2. **Use HTTPS**: Enable HTTPS in production
3. **Secure Connection Strings**: Store sensitive data in environment variables or Azure Key Vault
4. **Regular Updates**: Keep dependencies updated
5. **Audit Logs**: Review audit logs regularly

## Project Structure

```
.
├── HelpdeskSystem.sln        # Solution file (open this in Visual Studio)
├── README.md
└── HelpdeskSystem/           # Main project folder
    ├── Components/
    │   ├── Layout/           # Main layout and navigation
    │   ├── Pages/
    │   │   ├── Admin/       # Admin portal pages
    │   │   └── User/        # User-facing pages
    │   └── Shared/          # Shared components
    ├── Data/
    │   └── ApplicationDbContext.cs
    ├── Models/               # Entity models
    ├── Services/             # Business logic services
    ├── wwwroot/             # Static files
    ├── Program.cs           # Application entry point
    └── appsettings.json     # Configuration
```

## Development

### Building for Development

```bash
cd HelpdeskSystem
dotnet run --environment Development
```

### Publishing for Production

```bash
dotnet publish -c Release -o ./publish
```

### Running in Production

```bash
cd publish
dotnet HelpdeskSystem.dll
```

## Troubleshooting

### Database Connection Issues

1. Verify SQL Server is running
2. Check connection string format
3. Ensure the SQL user has appropriate permissions
4. For LocalDB, ensure it's installed with Visual Studio

### LDAP Connection Issues

1. Verify LDAP server is accessible
2. Check firewall rules for ports 389/636
3. Verify service account credentials
4. Test with simple bind first

### Email Issues

1. Verify SMTP settings are correct
2. Check firewall rules for SMTP port
3. For Office 365, ensure SMTP AUTH is enabled
4. Check spam/junk folders for test emails

## Support

For issues and feature requests, please create an issue in the repository.

## License

This project is licensed under the MIT License.
