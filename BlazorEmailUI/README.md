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
    "BaseUrl": "http://localhost:5000/api"
  }
}
```

**IMPORTANT**: The `BaseUrl` should point to your EmailManagementAPI instance.

### Common Configuration Issues

#### Web API URL Mismatch
**Symptom**: HTTP 404 errors when trying to login
**Cause**: The Blazor app's `ApiSettings:BaseUrl` doesn't match the Web API's actual URL
**Solution**: 
1. Check where your Web API is running (look at the console output when you start it)
2. Update `appsettings.json` to match:
   ```json
   {
     "ApiSettings": {
       "BaseUrl": "http://localhost:5000/api"  // Match your API port
     }
   }
   ```
3. **Restart the Blazor application** after changing appsettings.json

#### API Not Running
**Symptom**: Connection errors or 404 when accessing the app
**Cause**: The EmailManagementAPI is not running
**Solution**:
1. Open a separate terminal/command prompt
2. Navigate to EmailManagementAPI folder
3. Run: `dotnet run`
4. Wait for "Now listening on: http://localhost:5000"
5. Then start the Blazor app in another terminal

#### Port Already in Use
**Symptom**: "Address already in use" error
**Cause**: Another application is using the port
**Solution**: 
- Change the port in `Properties/launchSettings.json`
- Or stop the other application using that port

## Running the Application

**PREREQUISITE**: The EmailManagementAPI must be running before you start the Blazor app!

### Step-by-Step Startup

1. **Start the Web API first**:
   ```bash
   # Terminal 1
   cd EmailManagementAPI
   dotnet run
   # Wait for: "Now listening on: http://localhost:5000"
   ```

2. **Then start the Blazor app**:
   ```bash
   # Terminal 2
   cd BlazorEmailUI
   dotnet run
   # Navigate to: https://localhost:7001
   ```

3. **Verify API is accessible**:
   - Open browser to: http://localhost:5000/swagger
   - You should see the API documentation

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
