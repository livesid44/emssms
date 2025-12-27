using Microsoft.Data.SqlClient;
using System.Data;

namespace EmailManagementAPI.Services
{
    public class AutoAssignmentBackgroundService : BackgroundService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<AutoAssignmentBackgroundService> _logger;
        private bool _isEnabled = false;
        private int _intervalSeconds = 300; // 5 minutes default
        private int _maxTicketsPerAgent = 50;
        private string _excludedAgentIds = "";
        private string _assignmentLogic = "ROUND_ROBIN"; // FIFO, LIFO, ROUND_ROBIN
        private int _lastAssignedAgentIndex = 0;
        private DateTime? _lastRunAt;
        private string? _lastRunStatus;

        public bool IsEnabled => _isEnabled;
        public int IntervalSeconds => _intervalSeconds;
        public DateTime? LastRunAt => _lastRunAt;
        public string? LastRunStatus => _lastRunStatus;
        public int MaxTicketsPerAgent => _maxTicketsPerAgent;
        public string ExcludedAgentIds => _excludedAgentIds;
        public string AssignmentLogic => _assignmentLogic;

        public AutoAssignmentBackgroundService(IConfiguration configuration, ILogger<AutoAssignmentBackgroundService> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Auto-Assignment Background Service starting...");

            // Load settings on startup
            await LoadSettingsFromDatabase();

            while (!stoppingToken.IsCancellationRequested)
            {
                if (_isEnabled)
                {
                    try
                    {
                        _logger.LogInformation("Starting auto-assignment cycle at {Time}", GetIstTime());
                        await DoAutoAssignment();
                        _lastRunAt = GetIstTime();
                        _lastRunStatus = "Success";
                        await SaveLastRunStatus();
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error during auto-assignment");
                        _lastRunStatus = $"Error: {ex.Message}";
                        await SaveLastRunStatus();
                    }
                }

                await Task.Delay(TimeSpan.FromSeconds(_intervalSeconds), stoppingToken);
            }
        }

        private DateTime GetIstTime()
        {
            return DateTime.UtcNow.AddHours(5).AddMinutes(30);
        }

        public async Task LoadSettingsFromDatabase()
        {
            var connectionString = _configuration.GetConnectionString("DefaultConnection");
            if (string.IsNullOrEmpty(connectionString)) return;

            try
            {
                using var connection = new SqlConnection(connectionString);
                await connection.OpenAsync();

                var command = new SqlCommand(@"
                    SELECT MaxTicketsPerAgent, ExcludedAgentIds, AssignmentLogic, 
                           IsEnabled, LastRunAt, LastRunStatus, IntervalSeconds
                    FROM AutoAssignmentSettings WHERE Id = 1", connection);

                using var reader = await command.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    _maxTicketsPerAgent = reader.GetInt32(0);
                    _excludedAgentIds = reader.IsDBNull(1) ? "" : reader.GetString(1);
                    _assignmentLogic = reader.GetString(2);
                    _isEnabled = reader.GetBoolean(3);
                    _lastRunAt = reader.IsDBNull(4) ? null : reader.GetDateTime(4);
                    _lastRunStatus = reader.IsDBNull(5) ? null : reader.GetString(5);
                    _intervalSeconds = reader.GetInt32(6);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not load auto-assignment settings, using defaults");
            }
        }

        private async Task SaveLastRunStatus()
        {
            var connectionString = _configuration.GetConnectionString("DefaultConnection");
            if (string.IsNullOrEmpty(connectionString)) return;

            try
            {
                using var connection = new SqlConnection(connectionString);
                await connection.OpenAsync();

                var command = new SqlCommand(@"
                    UPDATE AutoAssignmentSettings 
                    SET LastRunAt = @LastRunAt, LastRunStatus = @LastRunStatus
                    WHERE Id = 1", connection);
                command.Parameters.AddWithValue("@LastRunAt", (object?)_lastRunAt ?? DBNull.Value);
                command.Parameters.AddWithValue("@LastRunStatus", (object?)_lastRunStatus ?? DBNull.Value);
                await command.ExecuteNonQueryAsync();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not save last run status");
            }
        }

        public void Enable()
        {
            _isEnabled = true;
            _logger.LogInformation("Auto-assignment enabled");
        }

        public void Disable()
        {
            _isEnabled = false;
            _logger.LogInformation("Auto-assignment disabled");
        }

        public async Task UpdateSettings(int? maxTickets, string? excludedIds, string? logic, int? interval)
        {
            if (maxTickets.HasValue) _maxTicketsPerAgent = maxTickets.Value;
            if (!string.IsNullOrEmpty(excludedIds)) _excludedAgentIds = excludedIds;
            else if (excludedIds == "") _excludedAgentIds = "";
            if (!string.IsNullOrEmpty(logic)) _assignmentLogic = logic;
            if (interval.HasValue) _intervalSeconds = interval.Value;

            var connectionString = _configuration.GetConnectionString("DefaultConnection");
            if (string.IsNullOrEmpty(connectionString)) return;

            try
            {
                using var connection = new SqlConnection(connectionString);
                await connection.OpenAsync();

                var command = new SqlCommand(@"
                    UPDATE AutoAssignmentSettings 
                    SET MaxTicketsPerAgent = @Max, ExcludedAgentIds = @Excluded, 
                        AssignmentLogic = @Logic, IntervalSeconds = @Interval,
                        IsEnabled = @Enabled, UpdatedAt = @UpdatedAt
                    WHERE Id = 1", connection);
                command.Parameters.AddWithValue("@Max", _maxTicketsPerAgent);
                command.Parameters.AddWithValue("@Excluded", (object?)_excludedAgentIds ?? DBNull.Value);
                command.Parameters.AddWithValue("@Logic", _assignmentLogic);
                command.Parameters.AddWithValue("@Interval", _intervalSeconds);
                command.Parameters.AddWithValue("@Enabled", _isEnabled);
                command.Parameters.AddWithValue("@UpdatedAt", GetIstTime());
                await command.ExecuteNonQueryAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Could not save auto-assignment settings");
            }
        }

        public async Task<string> RunNow()
        {
            try
            {
                var result = await DoAutoAssignment();
                _lastRunAt = GetIstTime();
                _lastRunStatus = result;
                await SaveLastRunStatus();
                return result;
            }
            catch (Exception ex)
            {
                _lastRunStatus = $"Error: {ex.Message}";
                await SaveLastRunStatus();
                return _lastRunStatus;
            }
        }

        private async Task<string> DoAutoAssignment()
        {
            var connectionString = _configuration.GetConnectionString("DefaultConnection");
            if (string.IsNullOrEmpty(connectionString))
            {
                return "No connection string configured";
            }

            int assignedCount = 0;

            using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();

            // Get all open unassigned tickets
            var openTicketsCommand = new SqlCommand(@"
                SELECT Id, TicketId, EmailId 
                FROM Interactions 
                WHERE Status = 'Open' AND (AssignedToUserId IS NULL OR AssignedToUserId = 0)
                ORDER BY " + (_assignmentLogic == "LIFO" ? "CreatedAt DESC" : "CreatedAt ASC"), connection);

            var openTickets = new List<(string Id, string TicketId, string EmailId)>();
            using (var reader = await openTicketsCommand.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    openTickets.Add((
                        reader.GetString(0),
                        reader.GetString(1),
                        reader.IsDBNull(2) ? "" : reader.GetString(2)
                    ));
                }
            }

            if (openTickets.Count == 0)
            {
                return "No open unassigned tickets found";
            }

            // Parse excluded agent IDs
            var excludedIds = new HashSet<int>();
            if (!string.IsNullOrEmpty(_excludedAgentIds))
            {
                foreach (var idStr in _excludedAgentIds.Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (int.TryParse(idStr.Trim(), out int id))
                    {
                        excludedIds.Add(id);
                    }
                }
            }

            // Get available agents with their current ticket counts
            var agentsCommand = new SqlCommand(@"
                SELECT u.Id, u.FullName,
                       (SELECT COUNT(*) FROM Interactions WHERE AssignedToUserId = u.Id AND Status IN ('Open', 'Assigned')) as OpenCount
                FROM Users u
                WHERE u.IsActive = 1 AND u.Role = 'Agent'
                ORDER BY u.Id", connection);

            var agents = new List<(int Id, string Name, int OpenCount)>();
            using (var reader = await agentsCommand.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    var agentId = reader.GetInt32(0);
                    if (!excludedIds.Contains(agentId))
                    {
                        agents.Add((agentId, reader.GetString(1), reader.GetInt32(2)));
                    }
                }
            }

            if (agents.Count == 0)
            {
                return "No available agents found";
            }

            // Filter agents by max tickets
            var availableAgents = agents.Where(a => a.OpenCount < _maxTicketsPerAgent).ToList();
            if (availableAgents.Count == 0)
            {
                return "All agents have reached max ticket limit";
            }

            // Assign tickets based on logic
            foreach (var ticket in openTickets)
            {
                // Re-filter for current capacity
                availableAgents = agents.Where(a => a.OpenCount < _maxTicketsPerAgent).ToList();
                if (availableAgents.Count == 0) break;

                int selectedAgentId;
                string selectedAgentName;

                if (_assignmentLogic == "ROUND_ROBIN")
                {
                    _lastAssignedAgentIndex = (_lastAssignedAgentIndex + 1) % availableAgents.Count;
                    var selected = availableAgents[_lastAssignedAgentIndex];
                    selectedAgentId = selected.Id;
                    selectedAgentName = selected.Name;
                }
                else
                {
                    // FIFO/LIFO: assign to agent with least tickets
                    var selected = availableAgents.OrderBy(a => a.OpenCount).First();
                    selectedAgentId = selected.Id;
                    selectedAgentName = selected.Name;
                }

                // Assign the ticket
                var assignCommand = new SqlCommand(@"
                    UPDATE Interactions 
                    SET AssignedToUserId = @AgentId, Status = 'Assigned', 
                        AssignedAt = @Now, UpdatedAt = @Now
                    WHERE Id = @InteractionId", connection);
                assignCommand.Parameters.AddWithValue("@AgentId", selectedAgentId);
                assignCommand.Parameters.AddWithValue("@Now", GetIstTime());
                assignCommand.Parameters.AddWithValue("@InteractionId", ticket.Id);
                await assignCommand.ExecuteNonQueryAsync();

                // Log the assignment
                var logCommand = new SqlCommand(@"
                    INSERT INTO InteractionLogs (InteractionId, Action, NewValue, PerformedAt, Remarks)
                    VALUES (@InteractionId, 'Auto-Assigned', @AgentName, @Now, 'System auto-assignment')", connection);
                logCommand.Parameters.AddWithValue("@InteractionId", ticket.Id);
                logCommand.Parameters.AddWithValue("@AgentName", selectedAgentName);
                logCommand.Parameters.AddWithValue("@Now", GetIstTime());
                try { await logCommand.ExecuteNonQueryAsync(); } catch { }

                // Update agent's count in our list
                var agentIndex = agents.FindIndex(a => a.Id == selectedAgentId);
                if (agentIndex >= 0)
                {
                    var a = agents[agentIndex];
                    agents[agentIndex] = (a.Id, a.Name, a.OpenCount + 1);
                }

                assignedCount++;
                _logger.LogInformation("Auto-assigned ticket {TicketId} to agent {AgentName}", ticket.TicketId, selectedAgentName);
            }

            return $"Assigned {assignedCount} tickets to {availableAgents.Count} agents";
        }
    }
}
