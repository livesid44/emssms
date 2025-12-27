using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Events;

namespace EmailRecoveryTool
{
    class Program
    {
        static async Task<int> Main(string[] args)
        {
            // Setup Serilog
            var logDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Logs");
            Directory.CreateDirectory(logDirectory);
            
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Information()
                .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
                .Enrich.FromLogContext()
                .WriteTo.Console()
                .WriteTo.File(
                    Path.Combine(logDirectory, $"EmailRecovery_{DateTime.Now:yyyyMMdd}.log"),
                    rollingInterval: RollingInterval.Day,
                    outputTemplate: "[{Timestamp:yyyy-MM-dd HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
                .CreateLogger();

            try
            {
                Log.Information("===========================================");
                Log.Information("Email Recovery Tool - Started");
                Log.Information("Purpose: Recover emails marked as duplicate since Dec 22, 2024");
                Log.Information("===========================================");
                Log.Information("");

                // Load configuration
                var configuration = new ConfigurationBuilder()
                    .SetBasePath(Directory.GetCurrentDirectory())
                    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
                    .Build();

                var connectionString = configuration.GetConnectionString("DefaultConnection");
                if (string.IsNullOrEmpty(connectionString))
                {
                    Log.Error("Connection string 'DefaultConnection' not found in appsettings.json");
                    return 1;
                }

                // Create logger factory
                using var loggerFactory = LoggerFactory.Create(builder =>
                {
                    builder.AddSerilog();
                });

                // Run recovery
                var recoveryService = new RecoveryService(connectionString, configuration, loggerFactory);
                await recoveryService.RecoverEmailsAsync();

                Log.Information("");
                Log.Information("===========================================");
                Log.Information("Email Recovery Tool - Completed Successfully");
                Log.Information("===========================================");
                return 0;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Fatal error in Email Recovery Tool");
                return 1;
            }
            finally
            {
                Log.CloseAndFlush();
            }
        }
    }
}
