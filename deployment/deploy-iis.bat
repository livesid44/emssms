@echo off
REM ============================================================
REM Campaign Manager IIS Deployment Script
REM ============================================================
REM This script deploys the Campaign Manager to IIS as sub-applications
REM - Web: /web (Blazor WebAssembly)
REM - API: /api (ASP.NET Core API)
REM ============================================================

setlocal enabledelayedexpansion

REM Configuration - Change these paths as needed
set "SOURCE_DIR=%~dp0..\src"
set "WEB_DEPLOY_DIR=C:\inetpub\wwwroot\CampaignManagerWeb"
set "API_DEPLOY_DIR=C:\inetpub\wwwroot\CampaignManagerApi"
set "SITE_NAME=Default Web Site"

echo ============================================================
echo Campaign Manager IIS Deployment
echo ============================================================
echo.
echo Source: %SOURCE_DIR%
echo Web Deploy: %WEB_DEPLOY_DIR%
echo API Deploy: %API_DEPLOY_DIR%
echo.

REM Step 0: Install required .NET workloads
echo [Step 0/7] Installing required .NET workloads...
dotnet workload install wasm-tools-net8
echo Done.
echo.

REM Step 1: Clean and remove old deployments
echo [Step 1/7] Cleaning old deployments...
if exist "%WEB_DEPLOY_DIR%" (
    echo Removing %WEB_DEPLOY_DIR%...
    rmdir /s /q "%WEB_DEPLOY_DIR%"
)
if exist "%API_DEPLOY_DIR%" (
    echo Removing %API_DEPLOY_DIR%...
    rmdir /s /q "%API_DEPLOY_DIR%"
)
echo Done.
echo.

REM Step 2: Restore NuGet packages
echo [Step 2/7] Restoring NuGet packages...
cd /d "%SOURCE_DIR%\CampaignManager.Web"
dotnet restore
if errorlevel 1 (
    echo ERROR: Failed to restore Web packages
    exit /b 1
)
cd /d "%SOURCE_DIR%\CampaignManager.Api"
dotnet restore
if errorlevel 1 (
    echo ERROR: Failed to restore API packages
    exit /b 1
)
echo Done.
echo.

REM Step 3: Clean build artifacts
echo [Step 3/6] Cleaning build artifacts...
cd /d "%SOURCE_DIR%\CampaignManager.Web"
if exist "obj" rmdir /s /q "obj"
if exist "bin" rmdir /s /q "bin"
dotnet clean -c Release
cd /d "%SOURCE_DIR%\CampaignManager.Api"
if exist "obj" rmdir /s /q "obj"
if exist "bin" rmdir /s /q "bin"
dotnet clean -c Release
echo Done.
echo.

REM Step 4: Publish Web (Blazor)
echo [Step 4/6] Publishing Web (Blazor WebAssembly)...
cd /d "%SOURCE_DIR%\CampaignManager.Web"
dotnet publish -c Release -o "%WEB_DEPLOY_DIR%"
if errorlevel 1 (
    echo ERROR: Failed to publish Web project
    exit /b 1
)
echo Done.
echo.

REM Step 5: Publish API
echo [Step 5/6] Publishing API...
cd /d "%SOURCE_DIR%\CampaignManager.Api"
dotnet publish -c Release -o "%API_DEPLOY_DIR%"
if errorlevel 1 (
    echo ERROR: Failed to publish API project
    exit /b 1
)
echo Done.
echo.

REM Step 6: Add PathBase to API appsettings.json
echo [Step 6/6] Configuring API PathBase...
powershell -Command "(Get-Content '%API_DEPLOY_DIR%\appsettings.json') -replace '\"Logging\"', '\"PathBase\": \"/api\",`n  \"Logging\"' | Set-Content '%API_DEPLOY_DIR%\appsettings.json'"
echo Done.
echo.

echo ============================================================
echo Deployment Complete!
echo ============================================================
echo.
echo Next Steps:
echo 1. Open IIS Manager
echo 2. Under '%SITE_NAME%', create Application '/web'
echo    - Physical Path: %WEB_DEPLOY_DIR%\wwwroot
echo    - Application Pool: No Managed Code
echo 3. Under '%SITE_NAME%', create Application '/api'
echo    - Physical Path: %API_DEPLOY_DIR%
echo    - Application Pool: No Managed Code
echo 4. Update API appsettings.json with your connection string
echo 5. Browse to https://your-domain/web/
echo.
echo Sample Login: admin@campaignmanager.local / Admin@123
echo ============================================================

pause
