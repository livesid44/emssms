# SQL Scripts for Interaction Management

This folder contains SQL scripts to manage the creation of interactions (tickets) from emails.

## Overview

The Email Management System stores emails in the `EmailDump` table. To make these emails visible in the web application as tickets, they need to be associated with records in the `Interactions` table. This can be done in three ways:

1. **Automatically via Windows Service** (Recommended for production)
2. **Automatically via SQL Server Agent Job** (Alternative if service isn't running)
3. **Manually via SQL Script** (For one-time processing or testing)

## Files

### 1. VerifyAdminUser.sql (NEW)

**Purpose**: Verifies the admin user exists and is properly configured in the database.

**Features**:
- Checks if admin user exists
- Displays user status (Active/Inactive)
- Shows role and email
- Automatically creates admin user if missing
- Lists all users in the system

**Usage**:
```sql
-- Run this script in SQL Server Management Studio
-- It will check the admin user and create it if needed
-- Use file: SQL/VerifyAdminUser.sql
```

**When to use**:
- Login fails with admin credentials
- After fresh database setup
- To verify user configuration
- To troubleshoot authentication issues

### 2. CreateInteractionsFromEmails.sql

**Purpose**: Creates a stored procedure that processes emails and creates interactions.

**Features**:
- Processes up to 100 emails at a time (configurable)
- Generates unique ticket IDs in format: `TKT-YYYYMMDD-XXXXX`
- Extracts sender name from email address
- Creates interactions with status "Open"
- Links emails to interactions
- Provides error handling and logging

**Usage**:
```sql
-- Run the entire script to create the stored procedure
-- Then execute it:
EXEC dbo.CreateInteractionsFromEmails @BatchSize = 100;
```

### 3. CreateSQLAgentJob.sql

**Purpose**: Creates a SQL Server Agent Job that runs the stored procedure every 2 minutes.

**Prerequisites**:
- SQL Server Agent must be running
- CreateInteractionsFromEmails stored procedure must exist
- User must have permissions to create jobs

**Usage**:
```sql
-- Run the entire script to create the job
-- It will automatically start running every 2 minutes

-- To manually trigger the job:
EXEC msdb.dbo.sp_start_job @job_name = N'CreateInteractionsFromEmails';

-- To check job history:
SELECT job.name, history.run_date, history.run_time, history.run_status, history.message
FROM msdb.dbo.sysjobs job
INNER JOIN msdb.dbo.sysjobhistory history ON job.job_id = history.job_id
WHERE job.name = 'CreateInteractionsFromEmails'
ORDER BY history.run_date DESC, history.run_time DESC;
```

### 4. ManualInteractionCreation.sql

**Purpose**: One-time script to manually create interactions from existing emails.

**When to use**:
- Initial setup with existing emails in database
- Testing the interaction creation process
- When SQL Agent is not available
- As a backup/manual process

**Usage**:
```sql
-- Simply run the entire script in SQL Server Management Studio
-- It will:
-- 1. Check how many emails need processing
-- 2. Execute the stored procedure
-- 3. Show verification results
```

## Quick Start Guide

### Option 1: Using Windows Service (Recommended)

The Windows Service (`InteractionCreationService`) automatically creates interactions every 2 minutes.

1. Ensure the Windows Service is running
2. Check logs at `logs/email-service.log`
3. Verify with SQL:
   ```sql
   SELECT COUNT(*) FROM dbo.Interactions;
   ```

### Option 2: Using SQL Server Agent Job

1. **Create the stored procedure**:
   - Run `CreateInteractionsFromEmails.sql` in SQL Server Management Studio

2. **Create the SQL Agent Job**:
   - Run `CreateSQLAgentJob.sql` in SQL Server Management Studio
   - Verify SQL Server Agent is running

3. **Monitor the job**:
   ```sql
   -- Check job status
   SELECT name, enabled, date_created 
   FROM msdb.dbo.sysjobs 
   WHERE name = 'CreateInteractionsFromEmails';
   
   -- View recent job history
   SELECT TOP 10
       job.name,
       history.run_date,
       history.run_time,
       CASE history.run_status
           WHEN 0 THEN 'Failed'
           WHEN 1 THEN 'Succeeded'
           WHEN 2 THEN 'Retry'
           WHEN 3 THEN 'Canceled'
           WHEN 4 THEN 'In Progress'
       END AS Status,
       history.message
   FROM msdb.dbo.sysjobs job
   INNER JOIN msdb.dbo.sysjobhistory history ON job.job_id = history.job_id
   WHERE job.name = 'CreateInteractionsFromEmails'
   ORDER BY history.run_date DESC, history.run_time DESC;
   ```

### Option 3: Manual Execution

1. **Create the stored procedure**:
   - Run `CreateInteractionsFromEmails.sql`

2. **Process existing emails**:
   - Run `ManualInteractionCreation.sql`
   - Or execute directly:
     ```sql
     EXEC dbo.CreateInteractionsFromEmails @BatchSize = 100;
     ```

## Verification Queries

### Check Interaction Statistics
```sql
SELECT 
    COUNT(*) AS TotalInteractions,
    SUM(CASE WHEN Status = 'Open' THEN 1 ELSE 0 END) AS OpenCount,
    SUM(CASE WHEN Status = 'Assigned' THEN 1 ELSE 0 END) AS AssignedCount,
    SUM(CASE WHEN Status = 'Resolved' THEN 1 ELSE 0 END) AS ResolvedCount
FROM dbo.Interactions;
```

### Check Emails Without Interactions
```sql
SELECT COUNT(*) AS EmailsWithoutInteractions
FROM dbo.EmailDump
WHERE InteractionId IS NULL AND Direction = 'Incoming';
```

### View Recent Interactions
```sql
SELECT TOP 10
    TicketId,
    Name,
    EmailId,
    Subject,
    Status,
    CreatedAt,
    CreatedBy
FROM dbo.Interactions
ORDER BY CreatedAt DESC;
```

### Check Interaction-Email Linkage
```sql
SELECT 
    i.TicketId,
    i.Subject,
    i.Status,
    COUNT(e.Id) AS EmailCount
FROM dbo.Interactions i
LEFT JOIN dbo.EmailDump e ON e.InteractionId = i.Id
GROUP BY i.TicketId, i.Subject, i.Status
ORDER BY i.CreatedAt DESC;
```

## Troubleshooting

### No Interactions Being Created

**Check if emails exist**:
```sql
SELECT COUNT(*) FROM dbo.EmailDump WHERE Direction = 'Incoming';
```

**Check if emails are unassigned**:
```sql
SELECT COUNT(*) FROM dbo.EmailDump WHERE InteractionId IS NULL AND Direction = 'Incoming';
```

**Manually create for testing**:
```sql
EXEC dbo.CreateInteractionsFromEmails @BatchSize = 1;
```

### SQL Server Agent Not Running

**Check Agent status**:
```sql
SELECT servicename, status_desc 
FROM sys.dm_server_services 
WHERE servicename LIKE 'SQL Server Agent%';
```

**Start Agent** (requires admin):
- Via SQL Server Configuration Manager
- Or via command: `EXEC xp_servicecontrol 'START','SQLServerAGENT';`

### Permissions Issues

Ensure the executing user has:
- `EXECUTE` permission on the stored procedure
- `INSERT`, `UPDATE` permissions on `Interactions` and `EmailDump` tables
- For SQL Agent: membership in `SQLAgentUserRole` in msdb database

## Configuration

### Adjust Processing Frequency

**For SQL Agent Job**:
Edit the schedule in `CreateSQLAgentJob.sql`:
```sql
@freq_subday_interval = 2,  -- Change from 2 to desired minutes
```

**For Windows Service**:
Edit `appsettings.json`:
```json
"InteractionPollingIntervalSeconds": 120  // Change to desired seconds
```

### Adjust Batch Size

Change the `@BatchSize` parameter when calling the stored procedure:
```sql
EXEC dbo.CreateInteractionsFromEmails @BatchSize = 50;  -- Process 50 at a time
```

## Best Practices

1. **Use Windows Service in Production**: Most reliable and integrated with the application
2. **Use SQL Agent as Backup**: If service fails, Agent can pick up the work
3. **Monitor Regularly**: Check that interactions are being created consistently
4. **Review Logs**: Check Windows Service logs and SQL Agent job history
5. **Test First**: Use manual execution to test before enabling automation

## Support

For issues or questions:
- Check TROUBLESHOOTING.md in the root directory
- Review Windows Service logs at `logs/email-service.log`
- Review SQL Agent job history
- Verify database connection strings
