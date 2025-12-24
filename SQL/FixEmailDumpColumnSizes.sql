-- Fix EmailDump table column sizes to handle full Graph API message IDs
-- Graph API message IDs can be 500+ characters long
-- This script updates existing EmailDump table to prevent truncation errors

-- IMPORTANT: This will fail if there are foreign key constraints referencing these columns
-- You may need to drop and recreate constraints, or this will only work if run BEFORE data exists

USE [MailDb]; -- Change to your database name
GO

PRINT 'Starting EmailDump column size fixes...';
GO

-- Check if table exists
IF EXISTS (SELECT * FROM sys.tables WHERE name = 'EmailDump')
BEGIN
    PRINT 'EmailDump table found. Updating column sizes...';
    
    -- Disable constraints temporarily
    DECLARE @sql NVARCHAR(MAX) = '';
    
    -- Get all foreign key constraints referencing EmailDump.Id
    SELECT @sql = @sql + 
        'ALTER TABLE ' + QUOTENAME(OBJECT_SCHEMA_NAME(fk.parent_object_id)) + '.' + 
        QUOTENAME(OBJECT_NAME(fk.parent_object_id)) + 
        ' DROP CONSTRAINT ' + QUOTENAME(fk.name) + ';' + CHAR(13)
    FROM sys.foreign_keys fk
    INNER JOIN sys.foreign_key_columns fkc ON fk.object_id = fkc.constraint_object_id
    WHERE fk.referenced_object_id = OBJECT_ID('dbo.EmailDump')
      AND COL_NAME(fk.referenced_object_id, fkc.referenced_column_id) = 'Id';
    
    IF LEN(@sql) > 0
    BEGIN
        PRINT 'Dropping foreign key constraints...';
        EXEC sp_executesql @sql;
    END
    
    -- Drop primary key constraint (dynamically get the constraint name)
    DECLARE @pkName NVARCHAR(255);
    DECLARE @dropPkSql NVARCHAR(500);
    
    SELECT @pkName = name 
    FROM sys.key_constraints 
    WHERE parent_object_id = OBJECT_ID('dbo.EmailDump') 
      AND type = 'PK';
    
    IF @pkName IS NOT NULL
    BEGIN
        PRINT 'Dropping primary key constraint: ' + @pkName;
        SET @dropPkSql = N'ALTER TABLE dbo.EmailDump DROP CONSTRAINT ' + QUOTENAME(@pkName);
        EXEC sp_executesql @dropPkSql;
    END
    
    -- Alter column sizes
    PRINT 'Altering Id column from NVARCHAR(50) to NVARCHAR(500)...';
    ALTER TABLE dbo.EmailDump ALTER COLUMN Id NVARCHAR(500) NOT NULL;
    
    PRINT 'Altering MessageId column from NVARCHAR(200) to NVARCHAR(500)...';
    ALTER TABLE dbo.EmailDump ALTER COLUMN MessageId NVARCHAR(500) NULL;
    
    PRINT 'Altering InteractionId column from NVARCHAR(50) to NVARCHAR(500)...';
    ALTER TABLE dbo.EmailDump ALTER COLUMN InteractionId NVARCHAR(500) NULL;
    
    -- Recreate primary key
    PRINT 'Recreating primary key constraint...';
    ALTER TABLE dbo.EmailDump ADD CONSTRAINT PK_EmailDump_Id PRIMARY KEY (Id);
    
    -- Recreate unique constraint on MessageId
    IF NOT EXISTS (SELECT * FROM sys.indexes 
                   WHERE object_id = OBJECT_ID('dbo.EmailDump') 
                   AND name = 'UQ_EmailDump_MessageId')
    BEGIN
        PRINT 'Recreating unique constraint on MessageId...';
        ALTER TABLE dbo.EmailDump ADD CONSTRAINT UQ_EmailDump_MessageId UNIQUE (MessageId);
    END
    
    PRINT 'Column size updates completed successfully!';
    PRINT '';
    PRINT 'IMPORTANT: If you had foreign key constraints, you need to recreate them manually.';
    PRINT 'Example for Attachments table:';
    PRINT 'ALTER TABLE dbo.Attachments ADD CONSTRAINT FK_Attachments_EmailDump ';
    PRINT '    FOREIGN KEY (EmailDumpId) REFERENCES dbo.EmailDump(Id);';
END
ELSE
BEGIN
    PRINT 'EmailDump table not found. No changes needed.';
END
GO

PRINT 'Script completed.';
GO
