# Current handoff — 2026-12-10

## Repository state

- Repository: `kurtchief/Vine-Review-Studio`
- Branch: `main`
- Starting historical baseline inspected: v0.3.5 / `f05bfd7`
- Current code commit: `5a65bc071926521b0959f25c25968cdd0d28275d` (M7 release docs and installer pipeline)
- Prior commits: `43e27187e187c8ca353c30934609129bfa54516a` (M0 test infrastructure); `721d27f7e8ce4f16d9ad54105fb420ea7454706f` (integrated M1–M6 implementation); `5a72b9a08a74b47c6ffc2818bfceeafa65e5d106` (M3 DirectML-to-CPU fallback)
- Worktree was clean before this handoff note. All application and release changes are pushed to `origin/main`.

## Completed and verified so far

- Local Windows regression suite: 42 passed, 0 failed (`dotnet test tests/VineReviewStudio.Tests/VineReviewStudio.Tests.csproj -c Release --no-restore`). Tests use temporary roots, synthetic images/HTML, mocked HTTP and disposable SQLite databases.
- Local restore, full-transitive NuGet vulnerability report and self-contained `win-x64` publish succeeded. Audit reported no vulnerable packages.
- Synthetic matching fixture: 8 generated images; top-1 8/8, top-5 8/8, coverage 3/8, 66.0 ms total / 8.25 ms per image. This is not representative real-photo accuracy.
- Local EXE: version 0.4.0.0; SHA-256 `1D10DFBD581224B5467B26970B185BF99826EC0645531F1070C20815F1BF5D1F`.
- M1–M6 Windows run [48666166326](https://github.com/kurtchief/Vine-Review-Studio/actions/runs/48666166326) succeeded. M3 fallback run [48666930242](https://github.com/kurtchief/Vine-Review-Studio/actions/runs/48666930242) succeeded.

## Current wait point

Final M7 Windows run [48667735243](https://github.com/kurtchief/Vine-Review-Studio/actions/runs/48667735243) was in progress at handoff. Its regression, audit and publish steps passed. It was installing Inno Setup. Installer compile, install/reinstall/uninstall smoke test and app/installer artifact uploads remained pending. Local Inno Setup is unavailable.

## Next steps when resuming

1. Check run `48667735243` and its build job. If it failed, inspect its logs and fix the installer, PowerShell smoke step or packaging, then rerun CI.
2. If successful, fetch the run artifacts. Record both artifact IDs/digests and the installer `.sha256` value in `DEVELOPMENT-ROADMAP.md` and `RELEASE-NOTES.md`.
3. The installer smoke test covers silent install, same-version reinstall and uninstall in a temporary app directory, plus retention of a marker outside the install directory. It does not prove a real-version upgrade or test a machine with WebView2 missing. Keep those as manual acceptance items.
4. Commit and push the final verification record, verify the resulting Actions run, then report commits, tests, audit, artifacts, benchmark limits and remaining live account/model/hardware checks.
5. Do not publish a public release, sign without an authorized certificate or install on a user's machine.

## External acceptance still outstanding

No live Amazon/Vine page, Google account, personal library, Ollama model, Tesseract installation, ONNX weights or DirectML GPU was available. Validate those on a disposable/test profile. Measure matching with an independently labeled real-photo dataset before making accuracy claims.
