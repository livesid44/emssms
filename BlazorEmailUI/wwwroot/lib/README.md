# Local JavaScript Libraries

This folder contains local copies of JavaScript libraries used by the Blazor Email UI.

## Required Libraries

1. **Quill.js** (Rich Text Editor) - `lib/quill/`
   - quill.min.js
   - quill.snow.css

2. **Bootstrap Icons** - `lib/bootstrap-icons/`
   - bootstrap-icons.min.css
   - fonts/bootstrap-icons.woff
   - fonts/bootstrap-icons.woff2

## Quick Setup (Windows)

Run the `download-libraries.bat` script to automatically download all required files:

\`\`\`cmd
cd BlazorEmailUI\wwwroot\lib
download-libraries.bat
\`\`\`

## Manual Download

### Quill.js
1. Download from: https://cdn.quilljs.com/1.3.7/quill.min.js
2. Download from: https://cdn.quilljs.com/1.3.7/quill.snow.css
3. Place both files in `lib/quill/`

### Bootstrap Icons
1. Download from: https://github.com/twbs/icons/releases/download/v1.11.1/bootstrap-icons-1.11.1.zip
2. Extract and copy:
   - `font/bootstrap-icons.min.css` → `lib/bootstrap-icons/`
   - `font/fonts/*` → `lib/bootstrap-icons/fonts/`

## NPM Alternative

\`\`\`bash
npm install quill@1.3.7 bootstrap-icons@1.11.1
\`\`\`

Then copy the required files from `node_modules/`.
