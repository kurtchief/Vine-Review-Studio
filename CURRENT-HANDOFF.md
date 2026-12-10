# Current handoff — 2026-12-10

## Repository and application state

- Repository: `kurtchief/Vine-Review-Studio`
- Application version: `0.4.0`
- Local branch: `main`; the installer repair is committed locally as `840fcd58e47d2ee148aa74b70754024d212fc700`.
- The local Git transport could not authenticate. The connected GitHub integration published the repair tree as `c7badc83c729b9cfdf08ed8759181a852c448ff6` on `codex/m7-installer-root-840fcd5` and opened [PR #1](https://github.com/kurtchief/Vine-Review-Studio/pull/1). Documentation checkpoint `bc399ed76e89bf92c4242b94121af65b39c144fc` was published as `b54eaed5c949ca8bfd519ab4ea701c1d660cf126`; that PR head passed Windows run [48675196787](https://github.com/kurtchief/Vine-Review-Studio/actions/runs/48675196787). At the last branch check, the PR was open and `origin/main` remained at `7d393f2dbddb92557656a7845d452e5b49bdf428`.
- Historical baseline: v0.3.5 / `f05bfd7`; no reset was performed. M0–M7 implementation is present.

## Completed work and verification

- M7 installer repair: `installer/VineReviewStudio.iss` now uses `Integer` for the Inno Setup registry-root parameter. The source tree at local commit `840fcd58e47d2ee148aa74b70754024d212fc700` matches the initial PR commit tree.
- The first final runs, [48667735243](https://github.com/kurtchief/Vine-Review-Studio/actions/runs/48667735243) and [48668254219](https://github.com/kurtchief/Vine-Review-Studio/actions/runs/48668254219), failed at installer compilation with `Unknown type 'HKEY'`. The later fix was validated by successful push run [48672927261](https://github.com/kurtchief/Vine-Review-Studio/actions/runs/48672927261) and PR run [48673007815](https://github.com/kurtchief/Vine-Review-Studio/actions/runs/48673007815).
- PR run 48673007815 passed all 42 Windows regression tests, restore, the transitive NuGet vulnerability report (no vulnerable packages), self-contained `win-x64` publish, Inno Setup compilation, silent install/reinstall/uninstall smoke test, and both artifact uploads. The smoke test confirmed that the data-retention marker outside the install directory remained after uninstall.
- Documentation checkpoint run [48675196787](https://github.com/kurtchief/Vine-Review-Studio/actions/runs/48675196787) also passed on the updated PR head.
- App artifact: ID `16469056948`, ZIP digest `sha256:638355d4b42491bda6c21561f788b56d477ffc35da3c60e2e7ec255fe4ec79c2`.
- Installer artifact: ID `16468156840`, ZIP digest `sha256:b6760c3d9de4adb9ffa24ebb5fc0121cdbc6e1de80a354f6a68b5fbe5db4478e`. Packaged setup executable SHA-256: `ae89f31ff3d06b7655e3fe0e2ed5e1cfc80c0595aeb93ef1be37a4fadd83b8b0`.
- Earlier local verification recorded 42 passing tests, successful restore/audit/publish, and the 8-image synthetic matching benchmark in `DEVELOPMENT-ROADMAP.md`. That fixture does not establish real-photo accuracy.

## Current environment and validation limits

- This machine has no .NET SDK or Inno Setup compiler. The attempted local `dotnet test` could not start; the Windows Actions run supplies the current automated verification.
- The GitHub App connection could create the feature branch and PR, but local `git push` reported that it could not obtain a password. Preserve the local commits and do not try to bypass branch protection.
- No user database, photos, credentials or live integrations were opened.

## Remaining acceptance tasks

1. Confirm PR #1 remains green on its latest head; if it is still open, merge only through the repository's normal protected-branch path.
2. On a disposable Windows profile, manually test a real-version upgrade, WebView2 detection/availability, and uninstall while retaining `%LOCALAPPDATA%\VineReviewStudio`.
3. With disposable credentials/data, validate Google Photos OAuth and resume/account scoping, authorized Amazon/Vine selectors and queue behavior, and locally configured Ollama/Tesseract/ONNX/DirectML engines.
4. Measure smart matching on an independently labeled real-photo set and report top-1/top-5, coverage, latency, hardware and engine/model versions.

## Dependencies and machine-specific setup

- Windows x64, .NET 10 SDK, Inno Setup 6, and WebView2 Evergreen Runtime for the Amazon browser workspace.
- Optional integrations require user configuration: Google OAuth desktop client, authorized Amazon/Vine access, Ollama/Tesseract/ONNX model files, and compatible DirectML hardware.
- Do not copy credentials, OAuth material, live application data or model weights into the repository.

## Next Codex session instructions

Read `AGENTS.md`, this handoff, `DEVELOPMENT-ROADMAP.md`, `README.md`, `SMART-MATCHING.md` and `RELEASE-NOTES.md`. Check local and remote Git state, then inspect PR #1 and its latest Windows run. If it is still open and required checks remain green, follow the repository's normal protected-branch merge path; keep the manual acceptance items clearly separate. Do not publish a public release, sign with an unknown certificate, deploy to a user's machine, or call the application production-ready while external acceptance remains open.
