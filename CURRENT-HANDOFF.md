# Current handoff — 2026-12-10

## Repository and application state

- Repository: `kurtchief/Vine-Review-Studio`
- Application version: `0.4.0`
- Branch: `main`
- Resume started from `7d393f2dbddb92557656a7845d452e5b49bdf428`; the worktree was clean and matched `origin/main` after fetching.
- Historical baseline: v0.3.5 / `f05bfd7`; no reset was performed.
- M0–M7 application implementation is present. The M7 installer pipeline is not yet verified because its first final run failed during installer compilation.

## Completed work and evidence

- M0 regression infrastructure and M1–M7 implementation are described in `DEVELOPMENT-ROADMAP.md`; earlier implementation commits are `43e2718`, `721d27f`, `5a72b9a`, and `5a65bc0`.
- Previous Windows verification recorded 42 passing tests, successful restore, a clean full-transitive NuGet vulnerability report, and a successful self-contained `win-x64` publish. The synthetic matching fixture was 8 generated images (top-1 8/8, top-5 8/8, coverage 3/8); it does not establish real-photo accuracy.
- M7 workflow run [48667735243](https://github.com/kurtchief/Vine-Review-Studio/actions/runs/48667735243) failed. Tests, restore/audit and app publish passed. Inno Setup compilation failed at `installer/VineReviewStudio.iss:35` with `Unknown type 'HKEY'`; installer smoke test and both artifact uploads were skipped.
- The follow-up run for the handoff checkpoint, [48668254219](https://github.com/kurtchief/Vine-Review-Studio/actions/runs/48668254219), also failed on the same installer issue.
- The installer declaration has been corrected locally to use Inno Setup's integer registry-root type. The fix still needs a Windows workflow run before it is marked verified.

## Current environment and validation

- This machine has no `dotnet` SDK on `PATH` and no local Inno Setup compiler, so app tests/publish and installer compilation cannot run here.
- Git fetch from `origin` succeeded after allowing the required `.git` metadata write. GitHub Actions and artifacts are readable through the connected GitHub integration.
- Static validation: `git diff --check` passed. Windows regression, vulnerability audit, publish, installer compile and install/reinstall/uninstall smoke test remain delegated to CI.
- No user database, photos, credentials or live integrations were opened.

## Remaining tasks in order

1. Review and commit the installer registry-root type fix on the existing authorized `main` workflow; push it and inspect the resulting Windows Actions run.
2. If Inno Setup compilation fails again, inspect the job log and repair it. Do not mark M7 complete until the installer smoke test and both uploads pass.
3. Record the successful run, app and installer artifact IDs/digests, and installer `.sha256` contents in `DEVELOPMENT-ROADMAP.md` and `RELEASE-NOTES.md`; update this handoff with exact commit IDs.
4. Keep manual acceptance separate: real-version upgrade, WebView2 availability, Amazon/Vine selectors, Google account import, local AI engines/models/hardware, and an independently labeled real-photo benchmark.

## Dependencies and machine-specific setup

- Windows x64, .NET 10 SDK, WebView2 Evergreen Runtime for the Amazon browser workspace, and Inno Setup 6 to reproduce the full pipeline locally.
- Optional integrations require user configuration: Google OAuth desktop client, authorized Amazon/Vine browser access, Ollama/Tesseract/ONNX model files, and compatible DirectML hardware.
- Do not copy machine credentials, OAuth material, live application data or model weights into the repository.

## Next Codex session instructions

Read `AGENTS.md`, this file, `DEVELOPMENT-ROADMAP.md`, and `RELEASE-NOTES.md`. Check `git status`, `git log`, and the latest `origin/main` before editing. Start with the M7 registry-root fix recorded above, wait for its Actions result, repair any installer or smoke-test failure, and finish the artifact and handoff records. Do not publish a public release, sign with an unknown certificate, deploy to a user's machine, or call the application production-ready while the manual acceptance items remain open.
