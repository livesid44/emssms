@echo off
echo ==========================================
echo Downloading local JavaScript libraries
echo ==========================================

echo.
echo Downloading Quill.js...
cd /d "%~dp0quill"
curl -L -o quill.min.js "https://cdn.quilljs.com/1.3.7/quill.min.js"
curl -L -o quill.snow.css "https://cdn.quilljs.com/1.3.7/quill.snow.css"

echo.
echo Downloading Bootstrap Icons...
cd /d "%~dp0bootstrap-icons"
curl -L -o bootstrap-icons.min.css "https://cdn.jsdelivr.net/npm/bootstrap-icons@1.11.1/font/bootstrap-icons.min.css"
curl -L -o bootstrap-icons-1.11.1.zip "https://github.com/twbs/icons/releases/download/v1.11.1/bootstrap-icons-1.11.1.zip"

echo.
echo Extracting fonts from Bootstrap Icons...
powershell -Command "Expand-Archive -Path 'bootstrap-icons-1.11.1.zip' -DestinationPath 'temp' -Force"
xcopy /E /I /Y "temp\bootstrap-icons-1.11.1\font\fonts" "fonts"
rmdir /S /Q temp
del bootstrap-icons-1.11.1.zip

echo.
echo ==========================================
echo Download complete!
echo ==========================================
echo.
pause
