# Blazor Email Management UI

A modern .NET Blazor Server web application for the Email Management System, providing an end-to-end Microsoft technology stack.

## Features

- **.NET 8.0 Blazor Server** - Full server-side rendering with real-time updates
- **Enterprise UI** - Professional, responsive design with Bootstrap 5
- **JWT Authentication** - Secure login with token-based authentication  
- **Role-Based Access** - Manager and Agent roles with different permissions
- **Real-Time Updates** - Server-side Blazor provides automatic UI updates
- **LocalStorage** - Client-side state management using Blazored.LocalStorage

## Pages

### Login
- Secure authentication with username/password
- JWT token storage
- Automatic redirect to tickets on successful login
- Default credentials: admin / Admin@123

### Tickets List
- View all tickets (Manager) or assigned tickets (Agent)
- Filter by status (Open, Assigned, Resolved)
- Export to CSV (Manager only)
- Assign tickets to users (Manager only)
- View ticket details

### Interaction Detail
- View complete email thread
- Display attachments
- Record actions (Forward, Resolve)
- Reply to emails
- View ticket metadata

## Architecture

```
Blazor Server (Razor Components)
        ↓
Services Layer (AuthService, ApiService)
        ↓
HTTP Client (API calls to EmailManagementAPI)
        ↓
Web API (ASP.NET Core)
        ↓
Database (SQL Server)
```

## Configuration

Update `appsettings.json`:

```json
{
  "ApiSettings": {
    "BaseUrl": "http://localhost:5000"
  }
}
```

The `BaseUrl` should point to your EmailManagementAPI instance.

## Running the Application

### Development Mode

```bash
cd BlazorEmailUI
dotnet run
```

The application will be available at:
- HTTPS: https://localhost:7001
- HTTP: http://localhost:5001

### Production Deployment

#### Option 1: IIS

**IMPORTANT**: Before deploying to IIS, ensure you have:
1. Installed the [ASP.NET Core 8.0 Hosting Bundle](https://dotnet.microsoft.com/download/dotnet/8.0)
2. Restarted IIS after installation: `net stop was /y && net start w3svc`

Publish the application:
```bash
cd BlazorEmailUI
dotnet publish -c Release -o C:\Publish\BlazorEmailUI
```

**Complete IIS Deployment Guide**: See `IIS_DEPLOYMENT_GUIDE.md` in this folder for:
- Detailed step-by-step instructions
- Application Pool configuration
- Troubleshooting HTTP 500.19 and other errors
- SSL/HTTPS setup
- Performance optimization
- Production checklist

**Quick IIS Setup:**
1. Create Application Pool (No Managed Code)
2. Create Website pointing to publish folder
3. Set folder permissions for IIS_IUSRS
4. Update appsettings.json with production API URL
5. Browse to configured URL

#### Option 2: Self-Hosted Service

```bash
dotnet publish -c Release -o C:\BlazorEmailUI

# Run as a service using NSSM or similar
nssm install BlazorEmailUI "C:\BlazorEmailUI\BlazorEmailUI.exe"
nssm start BlazorEmailUI
```

#### Option 3: Azure App Service

Deploy directly to Azure:

```bash
az webapp up --name your-app-name --resource-group your-rg --runtime "DOTNET|8.0"
```

## Project Structure

```
BlazorEmailUI/
├── Components/
│   ├── Pages/
│   │   ├── Login.razor          - Login page
│   │   ├── Tickets.razor        - Ticket list
│   │   └── InteractionDetail.razor - Ticket details
│   ├── Layout/
│   │   ├── MainLayout.razor     - Main layout
│   │   └── NavMenu.razor        - Navigation menu
│   └── _Imports.razor           - Global using statements
├── Services/
│   ├── ApiService.cs            - HTTP client wrapper
│   └── AuthService.cs           - Authentication service
├── Models/
│   └── Dtos.cs                  - Data transfer objects
├── wwwroot/
│   └── css/
│       └── custom.css           - Custom styles
└── Program.cs                   - Application entry point
```

## Advantages Over Static HTML/JS Frontend

### 1. **Full .NET Stack**
- Single language (C#) across entire solution
- Shared models and logic between backend and frontend
- Type safety and IntelliSense support

### 2. **Better Development Experience**
- Component-based architecture
- Strong typing prevents runtime errors
- Built-in dependency injection
- Integrated with Visual Studio

### 3. **Enterprise Features**
- Server-side rendering for better security
- Real-time capabilities with SignalR
- Better state management
- Integrated authentication/authorization

### 4. **Performance**
- Only differential updates sent to client
- Smaller initial payload
- No need to parse/execute large JavaScript bundles

### 5. **Maintainability**
- Single codebase in C#
- Easier refactoring
- Better code organization
- Reusable components

## Comparison with Static Frontend

| Feature | Blazor Server | Static HTML/JS |
|---------|--------------|----------------|
| **Stack** | Full .NET | Mixed (C# backend + JS frontend) |
| **Type Safety** | ✅ Full | ❌ Runtime only |
| **Real-time** | ✅ Built-in | ⚠️ Requires additional libraries |
| **SEO** | ✅ Server-rendered | ⚠️ Client-rendered |
| **Security** | ✅ Server-side logic | ⚠️ Client-side exposure |
| **Development** | C# only | C# + JavaScript |
| **Learning Curve** | C# developers | Need JS knowledge |

## Dependencies

- **Blazored.LocalStorage** - Client-side storage for JWT tokens
- **Bootstrap 5** - UI framework (included)
- **Microsoft.AspNetCore.Components.WebAssembly.Authentication** - Auth helpers

## Security

- JWT tokens stored in LocalStorage
- Automatic token injection in API calls
- Role-based page access control
- Secure server-side rendering

## Future Enhancements

- Real-time notifications using SignalR
- Advanced filtering and search
- Bulk operations on tickets
- User management interface
- Dashboard with statistics
- File upload for attachments

## Support

For issues or questions, refer to the main project README.md.

## License

Same as main project.
