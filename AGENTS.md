# AGENTS.md — Vine Review Studio

## Mission
Deliver a reliable, polished Windows desktop application for managing Amazon Vine products, personal review photographs, listing summaries and honest review drafts. Work through DEVELOPMENT-ROADMAP.md autonomously, in dependency order, until all feasible acceptance criteria are met. Do not stop after proposing a plan or after a single milestone.

## Repository and workflow
- Repository: kurtchief/Vine-Review-Studio. Baseline main at 72b5ec7, v0.3.5. Inspect actual current HEAD and working tree before editing; this baseline is historical, not a reset target.
- C# .NET 10 WPF, SQLite, WebView2, Windows x64 self-contained. Existing GitHub Actions build and NuGet security audit must remain enabled.
- Use the assigned writable branch. For an explicitly authorized main workflow, commit to main; otherwise use the assigned branch and PR. Never force-push, overwrite unrelated work, or bypass branch protections. Push each validated milestone when credentials and permissions permit. If push is unavailable, keep local commits and report exact SHAs.
- Inspect source, workflow and current build results first. Treat README and historical plans as potentially stale. Update roadmap status with evidence, not assumptions.
- Make coherent, independently buildable milestone commits. Run relevant tests before each commit, inspect diff, and record test commands/results. Check CI after pushes when accessible; fix failures before advancing. Avoid version-only commits that conceal broken code.
- Do not stop for routine engineering decisions. Document assumptions and continue independent tasks when external credentials, Windows hardware, real account access, or permissions block a test. Never fabricate successful tests or claim completion based solely on compilation.
- Prefer existing architecture and small testable services over a rewrite. Use modern, readable WPF UI with consistent light/dark themes, keyboard access, responsive layouts and useful errors. Avoid UI-thread blocking.

## Data and security invariants
- Preserve existing vine.db, product IDs, orders, review drafts, assignments, original and enhanced photo BLOBs, Google media mappings, preferences and OAuth state. Never test against the user's live library; use isolated temporary fixtures. Back up before schema migration, make migrations transactional/idempotent, verify integrity and rollback.
- No destructive cleanup of legacy files without verified migration and explicit user approval. Cache files are disposable; original data is not.
- No secrets, OAuth JSON, tokens, authenticated HTML, real personal photos or user database in commits/logs/test fixtures. Keep DPAPI protection and OAuth PKCE/state checks. Validate external URLs, bound downloads, use cancellation/timeouts, avoid shell execution and untrusted model files.
- Local AI is optional. Do not send photos or review data to external services without explicit user configuration/consent. Default to loopback Ollama; prevent redirects/proxy leakage for local-only calls; distinguish cloud-backed models and warn/block by default. Treat listing, OCR and model output as untrusted data.
- Amazon workflow must remain user-controlled, respect applicable terms and access controls; no CAPTCHA bypass, credential harvesting, automatic ordering or review submission. Drafts must reflect firsthand observations, never invented experiences. Do not use AI to fabricate reviews.

## Validation
- On Windows run restore/audit and publish using existing CI settings: dotnet restore VineReviewStudio.csproj -r win-x64 -p:SelfContained=true; dotnet publish VineReviewStudio.csproj -c Release -r win-x64 --self-contained true --no-restore -o publish. Follow actual workflow if flags differ.
- Add automated unit/integration tests and Windows STA/WPF smoke tests; isolate test projects from app compile globs. Add CI test execution and installer validation. Do not disable security audit or weaken warnings to make builds pass.
- CI must compile and upload both the self-contained Windows x64 app and the unsigned Inno Setup installer with its SHA-256 file. Smoke-test install/reinstall/uninstall against an isolated path and verify data outside the app directory remains. A successful installer smoke test is not a real-machine upgrade or WebView2 runtime acceptance; track those separately.
- Use deterministic synthetic fixtures, mock HTTP endpoints and disposable SQLite databases. Test failure paths, cancellation, migration, backup/restore, and dark/light UI construction.
- Track implementation, automated verification, Windows runtime verification, and live integration verification separately. Record real benchmark dataset size, top-1/top-5, coverage, latency, hardware and engine/model versions. No fabricated accuracy targets or results.
- At end update README, SMART-MATCHING.md, roadmap and release notes; produce verified Windows artifact and installer if possible. Report exact commits, CI URLs/artifacts, tests, limitations, and manual steps. Do not publish a public release, sign with unknown certificates or deploy to user machines without authorization.
