# Bootstrap Icons Fonts

To complete the offline setup, you need to download the Bootstrap Icons font files.

## Steps to Download Fonts:

1. Visit: https://github.com/twbs/icons/releases/latest
2. Download the latest release ZIP file
3. Extract the ZIP file
4. Copy the following files from the `fonts/` folder to this directory:
   - `bootstrap-icons.woff2`
   - `bootstrap-icons.woff`

## Alternative Method (Direct Download):

Download directly from jsDelivr CDN (requires internet access once):

```bash
curl -L -o bootstrap-icons.woff2 "https://cdn.jsdelivr.net/npm/bootstrap-icons@1.11.3/font/fonts/bootstrap-icons.woff2"
curl -L -o bootstrap-icons.woff "https://cdn.jsdelivr.net/npm/bootstrap-icons@1.11.3/font/fonts/bootstrap-icons.woff"
```

## Current Status:

- ✅ CSS file configured (bootstrap-icons.min.css in parent directory)
- ❌ Font files need to be added to this directory
- ✅ App.razor configured to use local files

Once you add the font files, all icons will display correctly without any internet connection.
