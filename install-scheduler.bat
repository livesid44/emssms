@echo off
REM Email Polling Service - Windows Task Scheduler Installation Script
REM ===================================================================
REM This script creates a Windows Scheduled Task to run the email polling
REM service every 2 minutes automatically.

echo.
echo Email Polling Service - Scheduler Installation
echo ===============================================
echo.

REM Check for admin rights
net session >nul 2>&1
if %errorLevel% neq 0 (
    echo ERROR: This script requires Administrator privileges.
    echo Please right-click and select "Run as administrator"
    pause
    exit /b 1
)

REM Get the current directory (where the exe should be)
set "EXE_PATH=%~dp0mail-graph-sqlite.exe"
set "WORKING_DIR=%~dp0"
set "TASK_NAME=EmailPollingService"

REM Check if exe exists
if not exist "%EXE_PATH%" (
    echo ERROR: mail-graph-sqlite.exe not found in current directory.
    echo Please build the application first using: dotnet publish -c Release -o .
    pause
    exit /b 1
)

echo EXE Path: %EXE_PATH%
echo Working Directory: %WORKING_DIR%
echo Task Name: %TASK_NAME%
echo.

REM Delete existing task if it exists
schtasks /Query /TN "%TASK_NAME%" >nul 2>&1
if %errorLevel% equ 0 (
    echo Removing existing scheduled task...
    schtasks /Delete /TN "%TASK_NAME%" /F
)

REM Create the scheduled task to run every 2 minutes
echo Creating scheduled task to run every 2 minutes...
schtasks /Create /TN "%TASK_NAME%" ^
    /TR "\"%EXE_PATH%\"" ^
    /SC MINUTE ^
    /MO 2 ^
    /ST 00:00 ^
    /RU SYSTEM ^
    /RL HIGHEST ^
    /F

if %errorLevel% equ 0 (
    echo.
    echo =========================================
    echo SUCCESS: Scheduled task created!
    echo =========================================
    echo.
    echo Task Name: %TASK_NAME%
    echo Schedule: Every 2 minutes
    echo.
    echo To view the task: 
    echo   schtasks /Query /TN "%TASK_NAME%" /V /FO LIST
    echo.
    echo To run the task manually:
    echo   schtasks /Run /TN "%TASK_NAME%"
    echo.
    echo To delete the task:
    echo   schtasks /Delete /TN "%TASK_NAME%" /F
    echo.
) else (
    echo.
    echo ERROR: Failed to create scheduled task.
    echo Error code: %errorLevel%
)

pause
