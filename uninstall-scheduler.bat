@echo off
REM Email Polling Service - Uninstall Script
REM =========================================
REM This script removes the scheduled task for email polling service.

echo.
echo Email Polling Service - Scheduler Uninstallation
echo =================================================
echo.

REM Check for admin rights
net session >nul 2>&1
if %errorLevel% neq 0 (
    echo ERROR: This script requires Administrator privileges.
    echo Please right-click and select "Run as administrator"
    pause
    exit /b 1
)

set "TASK_NAME=EmailPollingService"

REM Check if task exists
schtasks /Query /TN "%TASK_NAME%" >nul 2>&1
if %errorLevel% neq 0 (
    echo Task "%TASK_NAME%" does not exist.
    pause
    exit /b 0
)

echo Removing scheduled task: %TASK_NAME%
schtasks /Delete /TN "%TASK_NAME%" /F

if %errorLevel% equ 0 (
    echo.
    echo SUCCESS: Scheduled task removed.
) else (
    echo.
    echo ERROR: Failed to remove scheduled task.
)

pause
