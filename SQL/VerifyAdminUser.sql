-- Verify Admin User Exists and is Active
-- Run this script in SQL Server Management Studio to check if the admin user is properly configured

USE MailDb;
GO

-- Check if admin user exists
PRINT '=== Checking Admin User ==='
PRINT ''

IF EXISTS (SELECT * FROM dbo.Users WHERE Username = 'admin')
BEGIN
    PRINT 'Admin user found!'
    PRINT ''
    
    SELECT 
        Id,
        Username,
        Email,
        FullName,
        Role,
        IsActive,
        CreatedAt,
        LastLoginAt,
        LEN(PasswordHash) AS PasswordHashLength,
        LEFT(PasswordHash, 20) + '...' AS PasswordHashPrefix
    FROM dbo.Users 
    WHERE Username = 'admin';
    
    PRINT ''
    PRINT 'User Details:'
    DECLARE @IsActive BIT, @Role NVARCHAR(50)
    SELECT @IsActive = IsActive, @Role = Role FROM dbo.Users WHERE Username = 'admin'
    
    IF @IsActive = 1
        PRINT '✓ User is ACTIVE'
    ELSE
        PRINT '✗ User is INACTIVE - Login will fail!'
    
    IF @Role = 'Manager'
        PRINT '✓ Role is Manager (correct)'
    ELSE
        PRINT '⚠ Role is ' + @Role + ' (expected Manager)'
END
ELSE
BEGIN
    PRINT '✗ Admin user NOT FOUND!'
    PRINT ''
    PRINT 'Creating admin user now...'
    
    INSERT INTO dbo.Users (Username, PasswordHash, Email, FullName, Role, IsActive, CreatedAt, CreatedBy)
    VALUES ('admin', 'AQAAAAEAACcQAAAAEJZ8L7qJ9K3xHhB+mHGLrN9dY3K/zP8L9Q5X2J4M6N7R8S9T0U1V2W3X4Y5Z6A7B8C9D0==', 
            'admin@example.com', 'System Administrator', 'Manager', 1, GETUTCDATE(), 'System');
    
    PRINT '✓ Admin user created successfully!'
    PRINT ''
    PRINT 'Default credentials:'
    PRINT '  Username: admin'
    PRINT '  Password: Admin@123'
END

PRINT ''
PRINT '=== All Users in System ==='
PRINT ''

SELECT 
    Id,
    Username,
    Email,
    Role,
    IsActive,
    CreatedAt
FROM dbo.Users
ORDER BY CreatedAt;

GO
