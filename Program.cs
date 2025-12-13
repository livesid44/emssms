using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Serilog;

class Program
{
    static async Task<int> Main(string[] args)
    {
        // Check for help command first (doesn't require config or database)
        var mode = args.Length > 0 ? args[0].ToLowerInvariant() : "fetch-emails";
        if (mode == "help" || mode == "--help" || mode == "-h")
        {
            ShowHelp();
            return 0;
        }

        // Load configuration
        var config = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
            .AddEnvironmentVariables()
            .Build();

        var settings = config.GetSection("AppSettings").Get<AppSettings>();
        if (settings == null)
        {
            Console.Error.WriteLine("Missing AppSettings in configuration.");
            return 1;
        }

        // Read connection string (required for SQL Server)
        var connString = config.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connString))
        {
            Console.Error.WriteLine("Missing ConnectionStrings:DefaultConnection in configuration. Please set your SQL Server connection string.");
            return 1;
        }

        // Configure Serilog
        var logFile = string.IsNullOrWhiteSpace(settings.LogFilePath) ? "logs/app.log" : settings.LogFilePath;
        var level = Serilog.Events.LogEventLevel.Information;
        if (!string.IsNullOrWhiteSpace(settings.LogLevel) &&
            Enum.TryParse<Serilog.Events.LogEventLevel>(settings.LogLevel, true, out var parsed))
        {
            level = parsed;
        }

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Is(level)
            .Enrich.FromLogContext()
            .WriteTo.Console()
            .WriteTo.File(logFile, rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14)
            .CreateLogger();

        using var loggerFactory = LoggerFactory.Create(builder =>
        {
            builder.AddSerilog(dispose: true);
        });

        var logger = loggerFactory.CreateLogger<Program>();
        try
        {
            logger.LogInformation("Application starting");

            // Ensure database connection to SQL Server
            using var db = new Database(connString, loggerFactory.CreateLogger<Database>());
            db.EnsureSchema();

            switch (mode)
            {
                case "fetch-emails":
                    await FetchEmailsAsync(settings, db, loggerFactory, logger);
                    break;

                case "create-task-demo":
                    CreateTaskDemo(db, loggerFactory, logger);
                    break;

                case "setup-demo-data":
                    SetupDemoData(db, loggerFactory, logger);
                    break;

                case "help":
                case "--help":
                case "-h":
                    ShowHelp();
                    break;

                default:
                    logger.LogWarning("Unknown mode: {Mode}. Use 'help' to see available commands.", mode);
                    ShowHelp();
                    break;
            }

            Log.CloseAndFlush();
            return 0;
        }
        catch (Exception ex)
        {
            logger.LogCritical(ex, "Fatal error");
            Log.CloseAndFlush();
            return 2;
        }
    }

    static async Task FetchEmailsAsync(AppSettings settings, Database db, ILoggerFactory loggerFactory, Microsoft.Extensions.Logging.ILogger logger)
    {
        // Graph auth provider
        var authProvider = new GraphAuthProvider(settings.TenantId, settings.ClientId, settings.ClientSecret, settings.Scopes);

        // Create Graph client
        var graphClient = GraphHelper.CreateGraphClient(authProvider);

        // Graph helper with logging
        var helper = new GraphHelper(graphClient, db, settings, loggerFactory.CreateLogger<GraphHelper>());

        logger.LogInformation("Starting email fetch for {Mailbox}", settings.MailboxUserPrincipalName);
        await helper.FetchAndStoreEmailsAsync();
        logger.LogInformation("Email fetch finished");
    }

    static void CreateTaskDemo(Database db, ILoggerFactory loggerFactory, Microsoft.Extensions.Logging.ILogger logger)
    {
        logger.LogInformation("Running task creation demo");

        var taskHelper = new TaskManagementHelper(db, loggerFactory.CreateLogger<TaskManagementHelper>());

        // Create a sample email record
        var sampleEmail = new EmailRecord
        {
            Id = Guid.NewGuid().ToString(),
            MessageId = "demo-msg-001",
            Subject = "Urgent: Application Server Down",
            BodyText = "The production application server is not responding. Please investigate immediately.",
            SentFrom = "user@example.com",
            ReceivedDateTimeUtc = DateTime.UtcNow
        };

        // Create task from email
        var task = taskHelper.CreateTaskFromEmail(sampleEmail, null, null);
        logger.LogInformation("Created task: {TaskNumber} - {Title}", task.TaskNumber, task.Title);

        // Update task status
        taskHelper.UpdateTaskStatus(task.Id, "In Progress");
        logger.LogInformation("Updated task status to 'In Progress'");
    }

    static void SetupDemoData(Database db, ILoggerFactory loggerFactory, Microsoft.Extensions.Logging.ILogger logger)
    {
        logger.LogInformation("Setting up demo data for task management system");

        var taskHelper = new TaskManagementHelper(db, loggerFactory.CreateLogger<TaskManagementHelper>());

        // Create servers
        var server1 = new ServerInventory
        {
            ServerName = "PROD-WEB-01",
            IpAddress = "192.168.1.10",
            OperatingSystem = "Windows Server 2019",
            Environment = "Production",
            Location = "Data Center A",
            Status = "Active",
            Username = "admin",
            Description = "Primary production web server",
            CreatedBy = "System"
        };
        taskHelper.CreateServer(server1);
        logger.LogInformation("Created server: {ServerName}", server1.ServerName);

        var server2 = new ServerInventory
        {
            ServerName = "PROD-DB-01",
            IpAddress = "192.168.1.20",
            OperatingSystem = "Windows Server 2019",
            Environment = "Production",
            Location = "Data Center A",
            Status = "Active",
            Username = "sa",
            Description = "Primary database server",
            CreatedBy = "System"
        };
        taskHelper.CreateServer(server2);
        logger.LogInformation("Created server: {ServerName}", server2.ServerName);

        // Create applications
        var app1 = new ApplicationInventory
        {
            ApplicationName = "Email Management System",
            ApplicationCode = "EMS",
            Version = "1.0.0",
            Description = "System for managing emails and creating tasks from helpdesk tickets",
            Technology = ".NET 7.0",
            Status = "Active",
            RepositoryUrl = "https://github.com/example/email-management",
            CreatedBy = "System"
        };
        taskHelper.CreateApplication(app1);
        logger.LogInformation("Created application: {ApplicationName}", app1.ApplicationName);

        // Create developers
        var dev1 = new Developer
        {
            EmployeeId = "EMP001",
            FullName = "John Developer",
            Email = "john.dev@example.com",
            Phone = "+1-555-0001",
            Role = "Senior Developer",
            Skills = "C#, SQL Server, Azure",
            Team = "Backend Team",
            Status = "Active",
            CreatedBy = "System"
        };
        taskHelper.CreateDeveloper(dev1);
        logger.LogInformation("Created developer: {FullName}", dev1.FullName);

        var dev2 = new Developer
        {
            EmployeeId = "EMP002",
            FullName = "Jane Developer",
            Email = "jane.dev@example.com",
            Phone = "+1-555-0002",
            Role = "Lead Developer",
            Skills = "C#, .NET, SQL Server, DevOps",
            Team = "Backend Team",
            Status = "Active",
            CreatedBy = "System"
        };
        taskHelper.CreateDeveloper(dev2);
        logger.LogInformation("Created developer: {FullName}", dev2.FullName);

        // Map server to application
        taskHelper.MapServerToApplication(server1.Id, app1.Id, "Primary");
        taskHelper.MapServerToApplication(server2.Id, app1.Id, "Database");
        logger.LogInformation("Mapped servers to application");

        // Map developers to application
        taskHelper.MapDeveloperToApplication(dev1.Id, app1.Id, "Contributor");
        taskHelper.MapDeveloperToApplication(dev2.Id, app1.Id, "Owner");
        logger.LogInformation("Mapped developers to application");

        logger.LogInformation("Demo data setup completed successfully");
    }

    static void ShowHelp()
    {
        Console.WriteLine(@"
Task Management System - Usage

Available commands:
  fetch-emails        - Fetch emails from Microsoft Graph and store in database (default)
  create-task-demo    - Run a demo of creating tasks from emails
  setup-demo-data     - Create sample server, application, and developer records
  help                - Show this help message

Examples:
  dotnet run
  dotnet run fetch-emails
  dotnet run create-task-demo
  dotnet run setup-demo-data

Features:
  - Server Inventory Management: Track servers with credentials and access details
  - Application Inventory: Manage applications with version and technology info
  - Developer Management: Maintain developer profiles with skills and assignments
  - Task Management: Create, assign, and track tasks
  - Email to Task Conversion: Automatically convert helpdesk emails to tasks
  - Document Management: Upload and associate BRDs and other documents with tasks
  - Relationship Mapping: Map servers to applications and developers to applications
");
    }
}

// App settings POCO
public class AppSettings
{
    public string TenantId { get; set; } = "";
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
    public string MailboxUserPrincipalName { get; set; } = "";
    public string DatabaseFilePath { get; set; } = "emails.db"; // kept for backward compatibility, not used when using SQL Server via ConnectionStrings
    public string[] Scopes { get; set; } = new[] { "https://graph.microsoft.com/.default" };
    public int PageSize { get; set; } = 50;
    // Logging
    public string LogFilePath { get; set; } = "logs/app.log";
    public string LogLevel { get; set; } = "Information";
    // Document Management
    public string DocumentUploadDirectory { get; set; } = "uploads";
}