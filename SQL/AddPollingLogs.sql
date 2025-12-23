-- PollingLogs table for tracking email polling service performance
-- SQL Server 2019 compatible

IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[PollingLogs]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[PollingLogs](
        [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [EmailConfigId] INT NOT NULL,
        [StartTime] DATETIME2(7) NOT NULL,
        [EndTime] DATETIME2(7) NOT NULL,
        [FilterStartTime] DATETIME2(7) NULL,
        [FilterEndTime] DATETIME2(7) NULL,
        [TotalEmailsFetched] INT NOT NULL DEFAULT 0,
        [EmailsInsertedInDump] INT NOT NULL DEFAULT 0,
        [InteractionsCreated] INT NOT NULL DEFAULT 0,
        [Status] NVARCHAR(50) NOT NULL DEFAULT 'Completed',
        [ErrorMessage] NVARCHAR(MAX) NULL,
        [CreatedAt] DATETIME2(7) NOT NULL DEFAULT GETUTCDATE()
    );
    
    -- Index for querying by EmailConfigId
    CREATE NONCLUSTERED INDEX [IX_PollingLogs_EmailConfigId] ON [dbo].[PollingLogs]([EmailConfigId]);
    
    -- Index for querying by date
    CREATE NONCLUSTERED INDEX [IX_PollingLogs_StartTime] ON [dbo].[PollingLogs]([StartTime] DESC);
    
    PRINT 'Created PollingLogs table with indexes';
END
ELSE
BEGIN
    PRINT 'PollingLogs table already exists';
END
GO
