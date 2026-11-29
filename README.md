# Vine Review Studio

Windows desktop application for organizing product reviews, photos and firsthand observations with local AI assistance.

## Build
Install .NET 10 SDK on Windows:
```powershell
dotnet publish VineReviewStudio.csproj -c Release -r win-x64 --self-contained true -o publish
```
GitHub Actions also publishes a Windows x64 artifact.

## Current functionality
- SQLite storage in %LOCALAPPDATA%/VineReviewStudio/vine.db, with one-time transactional migration from orders.json.
- Manual product entry and user-provided JSON import. Example:
```json
[{"asin":"B000000001","title":"Example product","details":"Listing specifications"}]
```
- Local OpenAI-compatible chat/completions endpoint for listing summaries and review drafts.
- Photo import, original preservation, exact duplicate detection, JPEG export, EXIF orientation correction, resizing and conservative exposure correction.
- Browser links to Vine, Google Photos and Amazon review pages.

## Limitations
Direct Amazon order synchronization and Google Photos Picker OAuth are not implemented. JSON is an application-specific import format, not a native Amazon export. Product summaries are not persisted yet. AI endpoint authentication, advanced photo editing and installer remain pending. Review submission is manual. Verify all generated text against firsthand experience.

## Testing
Windows build and runtime validation are required before release. Back up the entire local data folder before testing migration.
