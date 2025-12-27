# PowerShell script to download Bootstrap Icons fonts offline
# Run this script to download the font files for offline use

$fontsDir = $PSScriptRoot
$version = "1.11.3"

Write-Host "Downloading Bootstrap Icons fonts version $version..." -ForegroundColor Green

try {
    # Download WOFF2 file
    Write-Host "Downloading bootstrap-icons.woff2..." -ForegroundColor Yellow
    $woff2Url = "https://cdn.jsdelivr.net/npm/bootstrap-icons@$version/font/fonts/bootstrap-icons.woff2"
    $woff2File = Join-Path $fontsDir "bootstrap-icons.woff2"
    Invoke-WebRequest -Uri $woff2Url -OutFile $woff2File
    Write-Host "✓ Downloaded bootstrap-icons.woff2" -ForegroundColor Green

    # Download WOFF file
    Write-Host "Downloading bootstrap-icons.woff..." -ForegroundColor Yellow
    $woffUrl = "https://cdn.jsdelivr.net/npm/bootstrap-icons@$version/font/fonts/bootstrap-icons.woff"
    $woffFile = Join-Path $fontsDir "bootstrap-icons.woff"
    Invoke-WebRequest -Uri $woffUrl -OutFile $woffFile
    Write-Host "✓ Downloaded bootstrap-icons.woff" -ForegroundColor Green

    Write-Host "`nBootstrap Icons fonts downloaded successfully!" -ForegroundColor Green
    Write-Host "The application is now fully offline-ready." -ForegroundColor Cyan
}
catch {
    Write-Host "`nError downloading fonts: $_" -ForegroundColor Red
    Write-Host "`nPlease download manually from:" -ForegroundColor Yellow
    Write-Host "https://github.com/twbs/icons/releases/latest" -ForegroundColor Cyan
    Write-Host "Extract the ZIP and copy bootstrap-icons.woff2 and bootstrap-icons.woff to this folder." -ForegroundColor Cyan
}

Read-Host "`nPress Enter to exit"
