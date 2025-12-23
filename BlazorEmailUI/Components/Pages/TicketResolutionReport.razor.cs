using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using BlazorEmailUI.Models;
using BlazorEmailUI.Services;
using System.Text;

namespace BlazorEmailUI.Components.Pages
{
    public partial class TicketResolutionReport
    {
        [Inject]
        private ApiService ApiService { get; set; } = default!;
        
        [Inject]
        private AuthService AuthService { get; set; } = default!;
        
        [Inject]
        private IJSRuntime JS { get; set; } = default!;

        private TicketResolutionReportDto report = new();
        private List<EmailConfigFullDto> emailConfigs = new();
        private bool isLoading = true;
        private DateTime? startDate;
        private DateTime? endDate;
        private int selectedEmailConfigId = 0;

        protected override async Task OnInitializedAsync()
        {
            startDate = DateTime.Today.AddDays(-30);
            endDate = DateTime.Today;
            await LoadEmailConfigs();
            await LoadReport();
        }

        private async Task LoadEmailConfigs()
        {
            try
            {
                emailConfigs = await ApiService.GetAsync<List<EmailConfigFullDto>>("EmailConfig") ?? new();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading email configs: {ex.Message}");
            }
        }

        private async Task LoadReport()
        {
            isLoading = true;
            try
            {
                var query = new List<string>();
                if (startDate.HasValue) query.Add($"startDate={startDate.Value:yyyy-MM-dd}");
                if (endDate.HasValue) query.Add($"endDate={endDate.Value:yyyy-MM-dd}");
                if (selectedEmailConfigId > 0) query.Add($"emailConfigId={selectedEmailConfigId}");

                var url = "Reports/ticket-resolution" + (query.Count > 0 ? "?" + string.Join("&", query) : "");
                report = await ApiService.GetAsync<TicketResolutionReportDto>(url) ?? new();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading ticket resolution report: {ex.Message}");
                report = new();
            }
            finally
            {
                isLoading = false;
            }
        }

        private async Task ExportToCSV()
        {
            try
            {
                var csv = new StringBuilder();
                
                // Add headers
                csv.AppendLine("Ticket ID,Email Config ID,Email Configuration,Status,Customer Email,Customer Name,Mail Subject,Disposition,Sub-Disposition,Created At (IST),Assigned At (IST),Resolved At (IST),Agent Username,Agent Full Name");
                
                // Add data rows
                foreach (var ticket in report.Items)
                {
                    csv.AppendLine($"\"{ticket.TicketId}\"," +
                        $"{ticket.EmailConfigId?.ToString() ?? ""}," +
                        $"\"{ticket.EmailConfigName ?? ""}\"," +
                        $"\"{ticket.Status ?? ""}\"," +
                        $"\"{ticket.CustomerEmail ?? ""}\"," +
                        $"\"{ticket.CustomerName ?? ""}\"," +
                        $"\"{ticket.MailSubject?.Replace("\"", "\"\"") ?? ""}\"," +
                        $"\"{ticket.Disposition ?? ""}\"," +
                        $"\"{ticket.SubDisposition ?? ""}\"," +
                        $"\"{ticket.CreatedAt:dd-MMM-yyyy HH:mm:ss}\"," +
                        $"\"{ticket.AssignedAt?.ToString("dd-MMM-yyyy HH:mm:ss") ?? ""}\"," +
                        $"\"{ticket.ResolvedAt?.ToString("dd-MMM-yyyy HH:mm:ss") ?? ""}\"," +
                        $"\"{ticket.ResolvedByAgentUsername ?? ""}\"," +
                        $"\"{ticket.ResolvedByAgentName ?? ""}\"");
                }

                var fileName = $"TicketResolutionReport_{DateTime.Now:yyyyMMdd_HHmmss}.csv";
                var bytes = Encoding.UTF8.GetBytes(csv.ToString());
                var base64 = Convert.ToBase64String(bytes);
                
                await JS.InvokeVoidAsync("downloadFile", fileName, "text/csv", base64);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error exporting to CSV: {ex.Message}");
            }
        }
    }
}
