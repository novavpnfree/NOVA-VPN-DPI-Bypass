NOVA WARP GENERATOR TEST — Cloudflare Pages Direct Upload

This branch adds a Pages Advanced Mode Worker at the repository root:
- _worker.js — proxies /health and /api/register to the existing NOVA API from the Cloudflare edge.
- The existing index.html and static assets are unchanged.
- When HTML is served, _worker.js rewrites the API origin to the current Pages origin, so browser calls use the same pages.dev domain.

DEPLOY

1. Download this branch as a ZIP:
   https://github.com/novavpnfree/NOVA-WARP-GENERATOR-TEST/archive/refs/heads/cloudflare-pages-direct-upload.zip

2. Extract the ZIP.
3. In the extracted folder (the folder named NOVA-WARP-GENERATOR-TEST-cloudflare-pages-direct-upload), the files index.html, favicon.svg, manifest.webmanifest, _worker.js, and the vendor folder must be directly inside the folder.
4. In Cloudflare, choose Upload your static files / Direct Upload.
5. Upload the extracted folder itself (or create a new ZIP containing its contents at the ZIP root; do not include the outer folder as an extra directory layer).
6. Deploy the site.

VERIFY

Open:
  https://YOUR-PROJECT.pages.dev/health

Expected JSON includes:
  "ok": true
  "service": "NOVA WARP GENERATOR API"
  "version": "2.2.0"

Then open the Pages site and try the API status check and a test registration.

IMPORTANT

- Keep the existing nova-warp-generator-api Worker deployed; this Pages Worker forwards API requests to it from Cloudflare's network.
- This fixes the browser's direct request to workers.dev by making the browser call the Pages origin. It will only help if the pages.dev host itself is reachable on the user's network.
- The archive includes the full Git repository contents. Upload only the extracted website folder; do not upload README files or the screenshot if Cloudflare reports file limits.
- This branch does not modify main.
