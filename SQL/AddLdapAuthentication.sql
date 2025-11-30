-- =============================================
-- Add LDAP Authentication Support to Users Table
-- Run this script to add AuthType and LdapDomain columns
-- =============================================

USE MailDb
GO

PRINT 'Adding LDAP authentication columns to Users table...'

-- Add AuthType column (Password or LDAP)
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Users]') AND name = 'AuthType')
BEGIN
    ALTER TABLE dbo.Users ADD AuthType NVARCHAR(50) NULL DEFAULT 'Password'
    PRINT 'Added AuthType column'
END
ELSE
    PRINT 'AuthType column already exists'

-- Add LdapDomain column
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Users]') AND name = 'LdapDomain')
BEGIN
    ALTER TABLE dbo.Users ADD LdapDomain NVARCHAR(255) NULL
    PRINT 'Added LdapDomain column'
END
ELSE
    PRINT 'LdapDomain column already exists'

-- Update existing users to use Password authentication
UPDATE dbo.Users SET AuthType = 'Password' WHERE AuthType IS NULL
PRINT 'Updated existing users to Password authentication'

PRINT ''
PRINT '=============================================  '
PRINT 'LDAP Authentication Setup Complete!'
PRINT '============================================='
PRINT ''
PRINT 'To create an LDAP user:'
PRINT ''
PRINT 'INSERT INTO Users (Username, PasswordHash, Email, FullName, Role, IsActive, AuthType, LdapDomain, CreatedAt, CreatedBy)'
PRINT 'VALUES (''john.smith'', ''NOT_USED'', ''john.smith@xyz.com'', ''John Smith'', ''Agent'', 1, ''LDAP'', ''xyz.com'', GETDATE(), ''Admin'')'
PRINT ''
PRINT 'Or update an existing user to use LDAP:'
PRINT ''
PRINT 'UPDATE Users SET AuthType = ''LDAP'', LdapDomain = ''xyz.com'' WHERE Username = ''john.smith'''
PRINT ''

-- Show current user authentication types
SELECT Username, FullName, Role, AuthType, LdapDomain, IsActive
FROM Users
ORDER BY Username
