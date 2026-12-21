# Reproduce Browser Extension Installation Guide (Chrome & Edge MV3)

## Build from Source
```bash
cd extension
npm install
npm run build
```
This outputs the production Manifest V3 package to `extension/dist/`.

## Load in Google Chrome or Microsoft Edge
1. Open `chrome://extensions` (Chrome) or `edge://extensions` (Edge).
2. Enable **Developer mode**.
3. Click **Load unpacked** and select `d:\EXT\extension\dist`.
4. Pin **Reproduce — Bug Recorder & QA Assistant** to the toolbar.
5. Click the icon and choose **Open Side Panel**, sign in with your Reproduce credentials, select your Project & Environment, and click **Start Recording**.

## Permissions & Privacy
- `activeTab`, `tabs`, `scripting`, `sidePanel`, `storage`, `webNavigation`
- Password inputs, credit card fields, `Authorization` headers, and cookies are automatically redacted before leaving the browser.
- Cross-origin opaque responses are marked `responseBodyUnavailable: true` in accordance with Manifest V3 and CORS security boundaries.
