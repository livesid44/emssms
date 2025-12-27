-- =============================================
-- SQL Server Agent Job: Create Interactions from Emails
-- Description: Schedules the CreateInteractionsFromEmails stored procedure to run every 2 minutes
-- Prerequisites: 
--   1. SQL Server Agent must be running
--   2. CreateInteractionsFromEmails stored procedure must exist
-- =============================================

USE msdb
GO

-- Check if SQL Server Agent is running
IF (SELECT COUNT(*) FROM sys.dm_server_services WHERE servicename LIKE 'SQL Server Agent%' AND status = 4) = 0
BEGIN
    PRINT 'WARNING: SQL Server Agent is not running. Please start it before creating the job.';
    PRINT 'You can start it from SQL Server Configuration Manager or with: EXEC xp_servicecontrol ''START'',''SQLServerAGENT'';'
END
GO

-- Drop job if it exists
IF EXISTS (SELECT job_id FROM msdb.dbo.sysjobs WHERE name = N'CreateInteractionsFromEmails')
BEGIN
    EXEC msdb.dbo.sp_delete_job @job_name = N'CreateInteractionsFromEmails', @delete_unused_schedule=1;
    PRINT 'Existing job deleted';
END
GO

-- Create the job
EXEC msdb.dbo.sp_add_job
    @job_name = N'CreateInteractionsFromEmails',
    @enabled = 1,
    @description = N'Creates interactions (tickets) from emails that do not have an associated interaction',
    @category_name = N'Data Collector',
    @owner_login_name = N'sa';  -- Change to appropriate login if needed
GO

-- Add a job step
EXEC msdb.dbo.sp_add_jobstep
    @job_name = N'CreateInteractionsFromEmails',
    @step_name = N'Execute CreateInteractionsFromEmails Stored Procedure',
    @subsystem = N'TSQL',
    @command = N'EXEC dbo.CreateInteractionsFromEmails @BatchSize = 100;',
    @database_name = N'MailDb',
    @retry_attempts = 3,
    @retry_interval = 1;
GO

-- Create a schedule to run every 2 minutes
EXEC msdb.dbo.sp_add_schedule
    @schedule_name = N'Every2Minutes',
    @enabled = 1,
    @freq_type = 4,  -- Daily
    @freq_interval = 1,  -- Every 1 day
    @freq_subday_type = 4,  -- Minutes
    @freq_subday_interval = 2,  -- Every 2 minutes
    @active_start_time = 000000,  -- 00:00:00
    @active_end_time = 235959;  -- 23:59:59
GO

-- Attach the schedule to the job
EXEC msdb.dbo.sp_attach_schedule
    @job_name = N'CreateInteractionsFromEmails',
    @schedule_name = N'Every2Minutes';
GO

-- Add the job to the local server
EXEC msdb.dbo.sp_add_jobserver
    @job_name = N'CreateInteractionsFromEmails',
    @server_name = N'(local)';
GO

PRINT 'SQL Agent Job "CreateInteractionsFromEmails" created successfully';
PRINT 'The job will run every 2 minutes';
PRINT '';
PRINT 'To manually start the job immediately:';
PRINT '  EXEC msdb.dbo.sp_start_job @job_name = N''CreateInteractionsFromEmails'';';
PRINT '';
PRINT 'To check job history:';
PRINT '  SELECT job.name, history.run_date, history.run_time, history.run_status, history.message';
PRINT '  FROM msdb.dbo.sysjobs job';
PRINT '  INNER JOIN msdb.dbo.sysjobhistory history ON job.job_id = history.job_id';
PRINT '  WHERE job.name = ''CreateInteractionsFromEmails''';
PRINT '  ORDER BY history.run_date DESC, history.run_time DESC;';
GO
