-- Remove UNIQUE constraint from EmailDump.MessageId column
-- This allows emails with similar MessageIds from different senders to be inserted
-- We rely on checkpoint-based time filtering instead of duplicate detection

PRINT 'Removing UNIQUE constraint from EmailDump.MessageId...';

-- Find and drop the UNIQUE constraint on MessageId column
DECLARE @constraintName NVARCHAR(200);

-- Use sys.indexes instead of sys.key_constraints for UNIQUE constraints
SELECT @constraintName = i.name
FROM sys.indexes i
INNER JOIN sys.index_columns ic ON i.object_id = ic.object_id AND i.index_id = ic.index_id
INNER JOIN sys.columns c ON ic.object_id = c.object_id AND ic.column_id = c.column_id
WHERE i.is_unique = 1 
  AND i.is_primary_key = 0
  AND i.object_id = OBJECT_ID('dbo.EmailDump')
  AND c.name = 'MessageId';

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
