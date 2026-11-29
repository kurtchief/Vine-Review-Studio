# Vine Review Studio

C# .NET 10 WPF desktop application for managing Vine products, photos and review drafts. AI is optional.

## Build
```powershell
dotnet publish VineReviewStudio.csproj -c Release -r win-x64 --self-contained true -o publish
```
GitHub Actions publishes a Windows x64 artifact.

## Google Photos setup
1. Open https://console.cloud.google.com/ and create or select a project.
2. Enable the Google Photos Picker API.
3. Configure the OAuth consent screen. For an external app in testing, add your Google account as a test user.
4. Create an OAuth client of type Desktop app and download its JSON configuration. Keep it local; do not commit it.
5. Select a product in the application, open Photos, click Import from Google Photos and select the downloaded JSON.
6. Complete browser authorization and select photos in the Picker.

The app uses a loopback redirect, PKCE and state validation. Access tokens are held in memory for the import session. The app does not enumerate the entire Google Photos library. Videos are skipped; unsupported image codecs can fail. The current UI requests the OAuth configuration each import.

## Amazon workflow
Open Vine orders in your browser. Copy product titles and Amazon product URLs as plain text, one product per line, for example:
```text
Example product https://www.amazon.com/dp/B000000001
```
Click Import Amazon clipboard and confirm. Existing ASINs are skipped. To add listing details, open a product listing, copy the relevant text and click Paste listing details. This is a manual, user-controlled workflow, not automatic Vine order sync or listing retrieval.

Alternatively import an application-specific JSON array:
```json
[{"asin":"B000000001","title":"Example product","details":"Listing specifications"}]
```

## Order history CSV
Request your own data from Amazon or use a locally prepared CSV. In the library choose Import order CSV, select only Vine rows, and confirm. The importer recognizes ASIN, Product Name (or Title), Order Date, Order ID and Estimated Tax Value (or ETV). Example:
```csv
ASIN,Product Name,Order Date,Order ID,ETV
B000000001,Example product,2026-11-01,example-order,12.99
```
Actual Amazon export schemas vary; this format has not yet been verified against a real Vine export. Unknown dates and ETV remain blank. Existing records are reconciled by ASIN and order ID; ambiguous matches are skipped. No automatic website scraping, credential collection, ordering or review submission is performed. Direct synchronization requires a supported authorized access mechanism.

## Local storage and offline features
SQLite database at %LOCALAPPDATA%/VineReviewStudio/vine.db. Legacy orders.json is migrated once. Original and processed photos are stored in product GUID folders. Search, filters, review status, manual drafts, CSV exports, backups, photo comparison and light/dark themes work without AI. Preferences are stored separately. Backup restoration is manual.

## Optional AI
Configure an OpenAI-compatible endpoint and model in Settings. Review drafts and listing summaries require a reachable server. Summaries are not persisted yet. Review submission is manual; verify all generated content.

## Validation
Windows compilation, runtime testing, Google OAuth end-to-end testing and Amazon import acceptance testing are required before release. Direct Amazon Vine synchronization, automatic listing retrieval, advanced photo editing and installer remain pending.

## Manual Amazon browser workspace
Click Amazon import workspace, sign in normally, and navigate to Orders, Awaiting review, Reviewed or a selected product. Click Preview current page import, verify or edit extracted fields, select rows and confirm. The embedded Edge WebView2 profile is local and persistent; Clear browser session removes its browsing data. No automatic navigation, pagination or background extraction is performed. Reviewed defaults to Submitted, not Approved. Order date and ETV can be entered in the preview; automatic extraction of these fields and product images is not implemented. Selectors are provisional until tested with actual authenticated pages. WebView2 Evergreen Runtime is required. User-triggered extraction remains subject to Amazon terms.

## Pre-build release 0.1.0
Saved HTML import uses AngleSharp without executing scripts. Parser settings customize row and product title CSS selectors. Writing preferences are saved locally and guide optional AI tone. Secondary windows have basic shared dark styling. Thumbnail caching is explicitly initiated. Backup restoration stages and checks the database, retains a recovery directory and closes the application. Test restoration on a disposable library first.

### Installer and signing
Install .NET 10 SDK, Inno Setup 6 and (for signing) Windows SDK SignTool. Run from PowerShell:
```powershell
.\scripts\Build-Installer.ps1 -Version 0.1.0
# Optional signing using an installed certificate:
.\scripts\Build-Installer.ps1 -Version 0.1.0 -CertificateThumbprint YOUR_THUMBPRINT
```
Installer and SHA-256 checksum are written to dist. WebView2 Evergreen Runtime must be installed separately if absent. Publish the installer and checksum as GitHub release assets with tag v0.1.0. Settings > Check for updates checks public GitHub releases and opens the official release page with user confirmation. Automatic download/install and private repository authentication are not implemented. No signing certificate or release assets have been supplied. No Windows build or live integration acceptance test has been performed in this pass.

## Version 0.1.1 security stabilization
AngleSharp 1.8.2 and native SQLitePCLRaw.lib.e_sqlite3 3.53.3 replace vulnerable dependencies. The native library is directly pinned until upstream dependencies resolve a safe version. CI audits all NuGet dependencies and treats NU1900–NU1905 as errors. Checkout v6, setup-dotnet v5 and upload-artifact v6 use modern action runtimes. Verify the new Windows workflow, SQLite persistence and offline HTML parsing before using real account data. Build the installer using -Version 0.1.1. No runtime verification or signed release yet.
