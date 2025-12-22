namespace EmailManagementAPI.DTOs
{
    public class TicketResolutionReportDto
    {
        public List<TicketResolutionItemDto> Items { get; set; } = new();
        public int TotalCount { get; set; }
    }

    public class TicketResolutionItemDto
    {
        public string TicketId { get; set; } = "";
        public int? EmailConfigId { get; set; }
        public string? EmailConfigName { get; set; }
        public string? Status { get; set; }
        public DateTime CreatedAt { get; set; }  // In IST
        public DateTime? AssignedAt { get; set; }  // In IST
        public DateTime? ResolvedAt { get; set; }  // In IST
        public string? ResolvedByAgentUsername { get; set; }
        public string? ResolvedByAgentName { get; set; }
    }
}
