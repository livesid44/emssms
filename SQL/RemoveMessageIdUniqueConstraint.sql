-- Remove UNIQUE constraint from EmailDump.MessageId column
-- This allows emails with similar MessageIds from different senders to be inserted
-- We rely on checkpoint-based time filtering instead of duplicate detection

PRINT 'Removing UNIQUE constraint from EmailDump.MessageId...';

-- Find and drop the UNIQUE constraint on MessageId column
DECLARE @constraintName NVARCHAR(200);

SELECT @constraintName = name
FROM sys.key_constraints
WHERE type = 'UQ' 
  AND parent_object_id = OBJECT_ID('dbo.EmailDump')
  AND COL_NAME(parent_object_id, parent_column_id) = 'MessageId';

IF @constraintName IS NOT NULL
BEGIN
    DECLARE @sql NVARCHAR(500) = N'ALTER TABLE dbo.EmailDump DROP CONSTRAINT ' + QUOTENAME(@constraintName);
    EXEC sp_executesql @sql;
    PRINT 'UNIQUE constraint dropped: ' + @constraintName;
END
ELSE
BEGIN
    PRINT 'No UNIQUE constraint found on EmailDump.MessageId';
END

PRINT 'Migration complete.';
