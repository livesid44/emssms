-- Add IsPendingSend column to EmailDump table for tracking outgoing emails
-- This column is used by the Email Sending Background Service

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.EmailDump') AND name = 'IsPendingSend')
BEGIN
    ALTER TABLE dbo.EmailDump ADD IsPendingSend BIT NOT NULL DEFAULT 0;
    PRINT 'Added IsPendingSend column to EmailDump table';
END
ELSE
BEGIN
    PRINT 'IsPendingSend column already exists in EmailDump table';
END

-- Create index for faster lookup of pending emails
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_EmailDump_IsPendingSend' AND object_id = OBJECT_ID('dbo.EmailDump'))
BEGIN
    CREATE INDEX IX_EmailDump_IsPendingSend ON dbo.EmailDump (IsPendingSend) WHERE Direction = 'Outgoing';
    PRINT 'Created index IX_EmailDump_IsPendingSend';
END

-- Verify the column was added
SELECT 
    c.name AS ColumnName,
    t.name AS DataType,
    c.is_nullable AS IsNullable
FROM sys.columns c
JOIN sys.types t ON c.user_type_id = t.user_type_id
WHERE c.object_id = OBJECT_ID('dbo.EmailDump')
AND c.name = 'IsPendingSend';

PRINT 'Script completed successfully';
