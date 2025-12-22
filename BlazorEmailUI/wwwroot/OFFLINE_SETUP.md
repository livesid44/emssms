# Offline Asset Setup for Email Management System

This application is configured to work **completely offline** without requiring any CDN or internet access.

## Current Status

### ✅ Already Configured (No Action Needed)
- Bootstrap CSS (local)
- Application CSS (local)
- Custom Rich Text Editor (pure JavaScript, no external dependencies)
- Blazor framework files

### ⚠️ Requires One-Time Setup
- **Bootstrap Icons Fonts** - Download required for icons to display

## Bootstrap Icons Setup (Required)

The application uses Bootstrap Icons for the user interface. To enable icons in an offline environment, you need to download the font files **once**.

### Option 1: PowerShell Script (Recommended - Windows)

1. Navigate to the fonts directory:
   ```
   cd BlazorEmailUI\wwwroot\bootstrap-icons\fonts
   ```

2. Run the PowerShell script:
   ```powershell
   .\download-fonts.ps1
   ```

This will automatically download the required font files.

### Option 2: Manual Download

1. Download Bootstrap Icons from: https://github.com/twbs/icons/releases/latest
2. Extract the ZIP file
3. Copy the following files from the `fonts/` folder to `BlazorEmailUI/wwwroot/bootstrap-icons/fonts/`:
   - `bootstrap-icons.woff2`
   - `bootstrap-icons.woff`

### Option 3: Direct Download (if you have temporary internet access)

Run these commands in the `BlazorEmailUI/wwwroot/bootstrap-icons/fonts/` directory:

**Windows (PowerShell):**
```powershell
Invoke-WebRequest -Uri "https://cdn.jsdelivr.net/npm/bootstrap-icons@1.11.3/font/fonts/bootstrap-icons.woff2" -OutFile "bootstrap-icons.woff2"
Invoke-WebRequest -Uri "https://cdn.jsdelivr.net/npm/bootstrap-icons@1.11.3/font/fonts/bootstrap-icons.woff" -OutFile "bootstrap-icons.woff"
```

**Linux/Mac:**
```bash
curl -L -o bootstrap-icons.woff2 "https://cdn.jsdelivr.net/npm/bootstrap-icons@1.11.3/font/fonts/bootstrap-icons.woff2"
curl -L -o bootstrap-icons.woff "https://cdn.jsdelivr.net/npm/bootstrap-icons@1.11.3/font/fonts/bootstrap-icons.woff"
```

## Verification

After adding the font files, the directory structure should look like this:

```
BlazorEmailUI/wwwroot/
├── bootstrap-icons/
│   ├── bootstrap-icons.min.css
│   └── fonts/
│       ├── bootstrap-icons.woff2
│       ├── bootstrap-icons.woff
│       ├── download-fonts.ps1
│       └── DOWNLOAD_FONTS.md
├── bootstrap/
│   └── bootstrap.min.css
├── css/
├── app.css
└── favicon.png
```

## Deployment Checklist

Before deploying to a network without internet access:

- [x] Bootstrap CSS is local
- [ ] Bootstrap Icons fonts downloaded (bootstrap-icons.woff2 and bootstrap-icons.woff)
- [x] Application CSS is local
- [x] No external CDN references in code
- [x] All JavaScript is embedded or local

## Testing Offline Functionality

1. Build the application
2. Disconnect from the internet
3. Run the application
4. Verify that all icons display correctly

If icons appear as squares or are missing, the font files need to be downloaded as described above.

## File Sizes

- bootstrap-icons.woff2: ~160 KB
- bootstrap-icons.woff: ~230 KB

Total additional storage: ~390 KB

## Support

For issues or questions about the offline setup, refer to:
- Bootstrap Icons documentation: https://icons.getbootstrap.com/
- This application's documentation
