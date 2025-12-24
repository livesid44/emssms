using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Serilog;

namespace EmailDiagnosticTool
{
    class Program
    {
        static async Task<int> Main(string[] args)
        {
            // Build configuration
            var config = new ConfigurationBuilder()
                .SetBasePath(Directory.GetCurrentDirectory())
                .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
                .Build();

            // Configure Serilog
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Information()
                .WriteTo.Console()
                .WriteTo.File("Logs/EmailDiagnostic_.log", rollingInterval: RollingInterval.Day)
                .CreateLogger();

            try
            {
                Log.Information("=== Email Diagnostic Tool Started ===");
                Log.Information("Purpose: Fetch ALL emails from last 7 days (NO validations/duplicates check)");
                Log.Information("Target: EmailDumpNew table for comparison with EmailDump");
                
                var tool = new DiagnosticService(config);
                await tool.RunAsync();
                
                Log.Information("=== Email Diagnostic Tool Completed Successfully ===");
                return 0;
            }
            catch (Exception ex)
            {
                Log.Fatal(ex, "Email Diagnostic Tool failed");
                return 1;
            }
            finally
            {
                Log.CloseAndFlush();
            }
        }
    }
}
