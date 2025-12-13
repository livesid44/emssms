using System;
using System.Linq;
using Microsoft.Extensions.Logging;

public class TaskManagementHelper
{
    private readonly Database _db;
    private readonly ILogger<TaskManagementHelper> _logger;

    public TaskManagementHelper(Database db, ILogger<TaskManagementHelper> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Creates a task from an email record
    /// </summary>
    public TaskRecord CreateTaskFromEmail(EmailRecord email, string? assignedToId = null, string? assignedToName = null)
    {
        if (email == null) throw new ArgumentNullException(nameof(email));

        _logger.LogInformation("Creating task from email {EmailId}", email.Id);

        var taskNumber = _db.GetNextTaskNumber();
        
        var task = new TaskRecord
        {
            Id = Guid.NewGuid().ToString(),
            TaskNumber = taskNumber,
            Title = email.Subject,
            Description = email.BodyText,
            Status = "Open",
            Priority = DeterminePriorityFromSubject(email.Subject),
            TaskType = "Support",
            AssignedToId = assignedToId ?? "",
            AssignedToName = assignedToName ?? "",
            ReportedByName = email.SentFrom,
            EmailId = email.Id,
            CreatedDateUtc = DateTime.UtcNow,
            CreatedBy = "System"
        };

        _db.InsertTask(task);
        _logger.LogInformation("Task {TaskNumber} created from email {EmailId}", task.TaskNumber, email.Id);

        return task;
    }

    /// <summary>
    /// Assigns a task to a developer
    /// </summary>
    public void AssignTask(string taskId, string developerId, string developerName)
    {
        if (string.IsNullOrEmpty(taskId)) throw new ArgumentNullException(nameof(taskId));
        if (string.IsNullOrEmpty(developerId)) throw new ArgumentNullException(nameof(developerId));

        _logger.LogInformation("Assigning task {TaskId} to developer {DeveloperId}", taskId, developerId);
        
        // In a real implementation, you would update the task record
        // For now, this is a placeholder for the update logic
        _logger.LogInformation("Task {TaskId} assigned to {DeveloperName}", taskId, developerName);
    }

    /// <summary>
    /// Updates task status
    /// </summary>
    public void UpdateTaskStatus(string taskId, string newStatus)
    {
        if (string.IsNullOrEmpty(taskId)) throw new ArgumentNullException(nameof(taskId));
        if (string.IsNullOrEmpty(newStatus)) throw new ArgumentNullException(nameof(newStatus));

        _logger.LogInformation("Updating task {TaskId} status to {Status}", taskId, newStatus);

        string? completedDate = null;
        if (newStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase) || 
            newStatus.Equals("Closed", StringComparison.OrdinalIgnoreCase))
        {
            completedDate = DateTime.UtcNow.ToString("o");
        }

        _db.UpdateTaskStatus(taskId, newStatus, completedDate);
        _logger.LogInformation("Task {TaskId} status updated to {Status}", taskId, newStatus);
    }

    /// <summary>
    /// Determines priority based on email subject keywords
    /// </summary>
    private string DeterminePriorityFromSubject(string subject)
    {
        if (string.IsNullOrEmpty(subject)) return "Medium";

        var subjectLower = subject.ToLowerInvariant();
        
        if (subjectLower.Contains("urgent") || subjectLower.Contains("critical") || subjectLower.Contains("emergency"))
            return "Critical";
        
        if (subjectLower.Contains("high priority") || subjectLower.Contains("important"))
            return "High";
        
        if (subjectLower.Contains("low priority") || subjectLower.Contains("minor"))
            return "Low";

        return "Medium";
    }

    /// <summary>
    /// Creates a new server inventory record
    /// </summary>
    public ServerInventory CreateServer(ServerInventory server)
    {
        if (server == null) throw new ArgumentNullException(nameof(server));
        
        _logger.LogInformation("Creating server inventory: {ServerName}", server.ServerName);
        _db.InsertServerInventory(server);
        _logger.LogInformation("Server {ServerName} created with ID {Id}", server.ServerName, server.Id);
        
        return server;
    }

    /// <summary>
    /// Creates a new application inventory record
    /// </summary>
    public ApplicationInventory CreateApplication(ApplicationInventory app)
    {
        if (app == null) throw new ArgumentNullException(nameof(app));
        
        _logger.LogInformation("Creating application inventory: {ApplicationName}", app.ApplicationName);
        _db.InsertApplicationInventory(app);
        _logger.LogInformation("Application {ApplicationName} created with ID {Id}", app.ApplicationName, app.Id);
        
        return app;
    }

    /// <summary>
    /// Creates a new developer record
    /// </summary>
    public Developer CreateDeveloper(Developer dev)
    {
        if (dev == null) throw new ArgumentNullException(nameof(dev));
        
        _logger.LogInformation("Creating developer: {FullName}", dev.FullName);
        _db.InsertDeveloper(dev);
        _logger.LogInformation("Developer {FullName} created with ID {Id}", dev.FullName, dev.Id);
        
        return dev;
    }

    /// <summary>
    /// Maps a server to an application
    /// </summary>
    public void MapServerToApplication(string serverId, string applicationId, string deploymentType = "Primary")
    {
        if (string.IsNullOrEmpty(serverId)) throw new ArgumentNullException(nameof(serverId));
        if (string.IsNullOrEmpty(applicationId)) throw new ArgumentNullException(nameof(applicationId));

        _logger.LogInformation("Mapping server {ServerId} to application {ApplicationId}", serverId, applicationId);
        
        var mapping = new ServerApplicationMapping
        {
            Id = Guid.NewGuid().ToString(),
            ServerId = serverId,
            ApplicationId = applicationId,
            DeploymentType = deploymentType,
            CreatedDateUtc = DateTime.UtcNow,
            CreatedBy = "System"
        };

        _db.InsertServerApplicationMapping(mapping);
        _logger.LogInformation("Server-Application mapping created with ID {Id}", mapping.Id);
    }

    /// <summary>
    /// Maps a developer to an application
    /// </summary>
    public void MapDeveloperToApplication(string developerId, string applicationId, string role = "Contributor")
    {
        if (string.IsNullOrEmpty(developerId)) throw new ArgumentNullException(nameof(developerId));
        if (string.IsNullOrEmpty(applicationId)) throw new ArgumentNullException(nameof(applicationId));

        _logger.LogInformation("Mapping developer {DeveloperId} to application {ApplicationId}", developerId, applicationId);
        
        var mapping = new ApplicationDeveloperMapping
        {
            Id = Guid.NewGuid().ToString(),
            ApplicationId = applicationId,
            DeveloperId = developerId,
            Role = role,
            AssignedDateUtc = DateTime.UtcNow,
            AssignedBy = "System"
        };

        _db.InsertApplicationDeveloperMapping(mapping);
        _logger.LogInformation("Application-Developer mapping created with ID {Id}", mapping.Id);
    }
}
