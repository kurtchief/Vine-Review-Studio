# Current handoff — 2026-12-10

## Repository and application state

- Repository: `kurtchief/Vine-Review-Studio`
- Application version: `0.4.0`
- Current branch: `main`
- M7 installer repair PR [#1](https://github.com/kurtchief/Vine-Review-Studio/pull/1) was merged as `72a5583f4b86470f8e2b43fe06e9c97ea5addf43` on 2026-12-10. The merge contains installer fix commit `c7badc83c729b9cfdf08ed8759181a852c448ff6` and the verification documentation commits.
- The local Git transport had no GitHub password. The branch and PR were created through the connected GitHub integration. Local commits were preserved and merged with fetched `origin/main`; the local and remote trees match.
- Historical baseline: v0.3.5 / `f05bfd7`; no reset was performed. M0–M7 application implementation is present.

## Completed work and verification

- `installer/VineReviewStudio.iss` now declares its registry-root parameter as `Integer`, which resolves Inno Setup's `Unknown type 'HKEY'` compile error.
- The merged-main Windows Actions run [48676701411](https://github.com/kurtchief/Vine-Review-Studio/actions/runs/48676701411) passed 42 regression tests, restore, the transitive NuGet vulnerability report (no vulnerable packages), self-contained `win-x64` publish, installer compilation, silent install/reinstall/uninstall smoke test and both artifact uploads. The smoke test confirmed data outside the install directory remained after uninstall.
- App artifact: ID `16469831244`, ZIP digest `sha256:f5cb510c4cfc447b01adb861b76669ee4da71c701f04e0dde67c997ff4220ec4`.
- Installer artifact: ID `16467959682`, ZIP digest `sha256:5e12de49da801bcfdd50678e29f45508a506f1c7c1eb8f173f13bd654227a3ab`. Packaged setup executable SHA-256: `b9ce9e30f2a7989b80a9ffd3cb3ba85e03c363b28c9c626d5d4453559e868e32`.
- Earlier local verification recorded 42 passing tests and successful restore/audit/publish. The 8-image synthetic matching benchmark and its limits are in `SMART-MATCHING.md` and `DEVELOPMENT-ROADMAP.md`.

## Current environment and validation limits

- This machine has no .NET SDK or Inno Setup compiler. The attempted local `dotnet test` could not start; Windows Actions supplied the current verification.
- No user database, personal photos, credentials or live integrations were opened.
- No public release, signing, or deployment was performed.

## Remaining acceptance tasks

1. On a disposable Windows profile, manually test a real-version upgrade, WebView2 detection/availability, and uninstall while retaining `%LOCALAPPDATA%\VineReviewStudio`.
2. With disposable credentials/data, validate Google Photos OAuth and resume/account scoping, authorized Amazon/Vine selectors and queue behavior, and locally configured Ollama/Tesseract/ONNX/DirectML engines.
3. Measure smart matching on an independently labeled real-photo set and report top-1/top-5, coverage, latency, hardware and engine/model versions.

## Dependencies and machine-specific setup

- Windows x64, .NET 10 SDK, Inno Setup 6, and WebView2 Evergreen Runtime for the Amazon browser workspace.
- Optional integrations require user configuration: Google OAuth desktop client, authorized Amazon/Vine access, Ollama/Tesseract/ONNX model files, and compatible DirectML hardware.
- Do not copy credentials, OAuth material, live application data or model weights into the repository.

## Next Codex session instructions

Read `AGENTS.md`, this handoff, `DEVELOPMENT-ROADMAP.md`, `README.md`, `SMART-MATCHING.md` and `RELEASE-NOTES.md`. Confirm `main` and the latest Actions status before continuing. The implementation and release pipeline are verified; focus on the remaining manual acceptance tasks with disposable profiles and independently labeled photos. Do not publish a public release, sign with an unknown certificate, deploy to a user's machine, or call the application production-ready while external acceptance remains open.
