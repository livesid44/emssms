using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using MailGraphSqlite.Services;

class Program
{
    static async Task<int> Main(string[] args)
    {
        // Build configuration
        var config = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .AddEnvironmentVariables()
            .Build();

        // Configure Serilog
        var logFile = config.GetValue<string>("AppSettings:LogFilePath") ?? "logs/app.log";
        var level = Serilog.Events.LogEventLevel.Information;
        var logLevel = config.GetValue<string>("AppSettings:LogLevel");
        if (!string.IsNullOrWhiteSpace(logLevel) &&
            Enum.TryParse<Serilog.Events.LogEventLevel>(logLevel, true, out var parsed))
        {
            level = parsed;
        }

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Is(level)
            .Enrich.FromLogContext()
            .WriteTo.Console()
            .WriteTo.File(logFile, rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14)
            .CreateLogger();

        try
        {
            Log.Information("Email Management Service starting");

            await CreateHostBuilder(args, config).Build().RunAsync();

            Log.Information("Email Management Service stopped");
            return 0;
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Email Management Service terminated unexpectedly");
            return 1;
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }

    static IHostBuilder CreateHostBuilder(string[] args, IConfiguration config) =>
        Host.CreateDefaultBuilder(args)
            .UseWindowsService(options =>
            {
                options.ServiceName = "EmailManagementService";
            })
            .ConfigureServices((hostContext, services) =>
            {
                // Register configuration
                services.AddSingleton(config);
                
                // Register background services
                services.AddHostedService<EmailPollingService>();
                services.AddHostedService<InteractionCreationService>();
                services.AddHostedService<EmailSendingHostedService>();
            })
            .UseSerilog();
}

// App settings POCO
public class AppSettings
{
    public string TenantId { get; set; } = "";
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
    public string MailboxUserPrincipalName { get; set; } = "";
    public string DatabaseFilePath { get; set; } = "emails.db"; // kept for backward compatibility
    public string[] Scopes { get; set; } = new[] { "https://graph.microsoft.com/.default" };
    public int PageSize { get; set; } = 50;
    public int PollingIntervalSeconds { get; set; } = 60;
    public int InteractionPollingIntervalSeconds { get; set; } = 120;
    public string AttachmentStoragePath { get; set; } = "Attachments";
    // Logging
    public string LogFilePath { get; set; } = "logs/app.log";
    public string LogLevel { get; set; } = "Information";
    // Email Polling Log
    public bool EnableEmailPollingLog { get; set; } = false;
    public string EmailPollingLogPath { get; set; } = "logs/EmailPolling";
}
