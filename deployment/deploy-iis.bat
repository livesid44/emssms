@echo off
REM ============================================================
REM Campaign Manager IIS Deployment Script - Root Application
REM ============================================================
REM This script deploys the Campaign Manager to IIS as separate sites
REM - Web: Separate IIS site (e.g., https://cm.testservice.in)
REM - API: Separate IIS site (e.g., https://api.cm.testservice.in)
REM ============================================================

setlocal enabledelayedexpansion

REM Configuration - Change these paths as needed
set "SOURCE_DIR=%~dp0..\src"
set "WEB_DEPLOY_DIR=C:\inetpub\wwwroot\CampaignManagerWeb"
set "API_DEPLOY_DIR=C:\inetpub\wwwroot\CampaignManagerApi"

echo ============================================================
echo Campaign Manager IIS Deployment - Root Application
echo ============================================================
echo.
echo Source: %SOURCE_DIR%
echo Web Deploy: %WEB_DEPLOY_DIR%
echo API Deploy: %API_DEPLOY_DIR%
echo.

REM Step 0: Install required .NET workloads
echo [Step 0/6] Installing required .NET workloads...
echo This may take a few minutes...
dotnet workload install wasm-tools-net8 --skip-sign-check
if errorlevel 1 (
    echo WARNING: Workload installation may have failed. Trying to continue...
)
echo Done.
echo.

REM Step 1: Clean and remove old deployments
echo [Step 1/6] Cleaning old deployments...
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

REM Step 2: Clean build artifacts and restore packages
echo [Step 2/6] Cleaning build artifacts and restoring packages...
cd /d "%SOURCE_DIR%\CampaignManager.Web"
if exist "obj" rmdir /s /q "obj"
if exist "bin" rmdir /s /q "bin"
dotnet restore
if errorlevel 1 (
    echo ERROR: Failed to restore Web packages
    exit /b 1
)
cd /d "%SOURCE_DIR%\CampaignManager.Api"
if exist "obj" rmdir /s /q "obj"
if exist "bin" rmdir /s /q "bin"
dotnet restore
if errorlevel 1 (
    echo ERROR: Failed to restore API packages
    exit /b 1
)
echo Done.
echo.

REM Step 3: Clean projects
echo [Step 3/6] Cleaning projects...
cd /d "%SOURCE_DIR%\CampaignManager.Web"
dotnet clean -c Release
cd /d "%SOURCE_DIR%\CampaignManager.Api"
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

echo [Step 6/6] Deployment complete!
echo.

echo ============================================================
echo Deployment Complete!
echo ============================================================
echo.
echo IIS Configuration Steps:
echo.
echo 1. Create IIS Site for WEB:
echo    - Site Name: CampaignManagerWeb
echo    - Physical Path: %WEB_DEPLOY_DIR%\wwwroot
echo    - Binding: https://cm.testservice.in (or your domain)
echo    - Application Pool: No Managed Code
echo.
echo 2. Create IIS Site for API:
echo    - Site Name: CampaignManagerApi
echo    - Physical Path: %API_DEPLOY_DIR%
echo    - Binding: https://api.cm.testservice.in (or your API domain)
echo    - Application Pool: No Managed Code
echo.
echo 3. Update %WEB_DEPLOY_DIR%\wwwroot\appsettings.json:
echo    Set ApiBaseUrl to your API URL (e.g., https://api.cm.testservice.in)
echo.
echo 4. Update %API_DEPLOY_DIR%\appsettings.json:
echo    - Set your database connection string
echo    - Add your Web domain to Cors:AllowedOrigins
echo.
echo 5. Browse to https://cm.testservice.in/
echo.
echo Sample Login: admin@campaignmanager.local / Admin@123
echo ============================================================

pause
