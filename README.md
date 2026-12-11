# Vine Review Studio

Vine Review Studio is a Windows x64 WPF app for managing Vine products, personal review photos, listing notes and review drafts. It stores the library locally. AI and Google Photos are optional. The app does not order products or submit reviews.

## Install and first run

Download the Windows x64 app and unsigned installer artifacts from the [verified main-branch Actions run](https://github.com/kurtchief/Vine-Review-Studio/actions/runs/48676701411). The installer artifact includes its `.sha256` file; the installer is unsigned, so Windows may show the usual publisher warning. WebView2 Evergreen Runtime is required for the Amazon browser workspace. Install it from the [official WebView2 page](https://developer.microsoft.com/microsoft-edge/webview2/) if Windows does not already have it.

Your library is kept under `%LOCALAPPDATA%\VineReviewStudio`, separately from the app install folder. On first run, add a product manually or import product JSON, Amazon clipboard text, an order-history CSV, or rows from the user-opened Amazon import workspace. Inspect imported values before saving. Reimports preserve notes, review drafts, summaries and advanced review status; ambiguous order matches are skipped and reported.

## Products and reviews

Search and filter the product list, edit order details, import listing text, or retrieve selected listing details through the user-triggered queue. Amazon selectors are configurable in the Amazon import workspace. HTML parsing strips scripts and styles and limits input size and rows. Authenticated Amazon pages and selector behavior still need validation against a real account. Use the normal browser session and review the import preview; the app does not bypass access controls, place orders or submit reviews.

Write firsthand observations in the Review tab. Draft from notes without AI or enable optional generation in Settings. Generated drafts require your notes, remain editable, and are never submitted. Listing summaries are saved per product and become stale when listing inputs change. A draft or summary request can be cancelled; stale results are not applied to another selected product.

## Personal photos and Google Photos

Import photos from disk, drag them into a product, edit copies, compare an edit with its original, or select existing library photos. Original bytes and edits are kept separately. The photo library detects duplicate content and stores product assignments in SQLite. Amazon listing images are reference thumbnails and are not personal review photos.

To use Google Photos:

1. In Google Cloud, enable the Google Photos Picker API, configure the consent screen and create a Desktop OAuth client.
2. In Settings, import the downloaded OAuth JSON once and sign in through your system browser.
3. Select photos in the Google Picker and click Done. Import again to resume an interrupted selection.

The app uses PKCE and OAuth state validation. The client secret and refresh token are protected with Windows DPAPI for the current Windows user. Imported media mappings are account-scoped. Only selected photos are imported; videos are skipped. Network responses and image sizes are bounded. Google account authorization and a real interrupted import still require manual acceptance testing.

## Smart photo matching

Open **Manage photos → Smart photo matching**. The CPU baseline compares cached color histograms, spatial color and image gradients. It can also use optional local Ollama vision, Tesseract OCR, or a user-supplied ONNX image encoder. A suggestion is a heuristic ranking, not a probability. Weak or closely tied results abstain; inspect the ranked alternatives and use the full catalog search when needed. Single and group assignments require explicit confirmation and never silently reassign an already assigned photo.

Read [SMART-MATCHING.md](SMART-MATCHING.md) for engine setup, supported ONNX input/output shape and benchmark limits. Models are not bundled or downloaded. DirectML/GPU and local vision require suitable hardware, runtime and model files, which were not available for this verification.

## Optional AI and privacy

Text summaries and review drafts use an OpenAI-compatible endpoint. Loopback Ollama is the default. Local calls disable proxy use and redirects. Remote text endpoints must use HTTPS and require the explicit **Allow sending listing and review text** setting. Do not enter credentials in endpoint URLs. Optional photo vision uses local Ollama only; photos are not sent to remote services. Tesseract and ONNX are disabled unless configured. The core library, storage, imports, manual review writing and backup do not require AI.

Settings are saved per Windows profile. AI model names and endpoint availability depend on the user's local installation. The setup dialog detects available local Ollama models and can run synthetic text and image checks; it does not install models or software.

## Backup and restore

Use **Settings → Backup library** to create a ZIP snapshot. It contains the SQLite database, library photos, edits, product thumbnails, legacy order data and app preferences/parser settings when present. OAuth tokens/client secrets and disposable match/download caches are excluded. Restore validates the archive and database, stages the current library in a recovery folder, and rolls back if replacement fails. Keep an independent backup before restoring. Legacy files are retained rather than deleted automatically.

## Build and verify on Windows

Install the .NET 10 SDK. From the repository root:

```powershell
dotnet restore VineReviewStudio.csproj -r win-x64 -p:SelfContained=true
dotnet test tests/VineReviewStudio.Tests/VineReviewStudio.Tests.csproj -c Release
dotnet list VineReviewStudio.csproj package --vulnerable --include-transitive --no-restore
dotnet publish VineReviewStudio.csproj -c Release -r win-x64 --self-contained true --no-restore -o publish
```

The regression suite uses synthetic fixtures and disposable SQLite databases, including WPF STA startup/theme checks, parser and import cases, storage migration/backup/restore, credential protection, AI HTTP behavior and smart-matching scoring. GitHub Actions runs the tests, NuGet vulnerability audit and self-contained publish on pushes and pull requests.

## Installer and release

Install Inno Setup 6, then run:

```powershell
.\scripts\Build-Installer.ps1 -Version 0.4.0
```

The setup executable and `.sha256` checksum are written to `dist`. To package an already-published build, pass `-SkipPublish`. Signing is optional and only runs if an authorized certificate thumbprint is supplied. Do not treat unsigned artifacts as publisher-verified. Setup checks for the WebView2 Evergreen Runtime and explains that it is required for the Amazon browser workspace; installation can continue if you plan to add WebView2 later. The installer keeps the library in `%LOCALAPPDATA%\VineReviewStudio` when the app is upgraded or uninstalled.

## Verification limits

The automated suite and CI validate synthetic/local behavior, not live Amazon or Google integrations. This release has not been verified against a real Vine account, Google account, user's library, Tesseract installation, Ollama model, ONNX model or DirectML GPU. Synthetic matching results are not a claim of real-photo accuracy. Use the manual checks in [DEVELOPMENT-ROADMAP.md](DEVELOPMENT-ROADMAP.md) before relying on external integrations.
