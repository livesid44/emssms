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

## Important Notes

1. **Security**: The `appsettings.json` files are in `.gitignore` to prevent committing sensitive credentials.
2. **Templates**: Always use the template files as a starting point and copy them to `appsettings.json`.
3. **Database**: Ensure the MailDb database exists before running the application.
4. **Permissions**: Ensure the application has appropriate permissions to connect to SQL Server.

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
