# Development roadmap and verification handoff

Baseline inspected: v0.3.5 at `f05bfd7` on `main`; no reset performed. The earlier v0.3.3–v0.3.5 notes reported poor smart-match recommendations and blank previews, so current implementation and acceptance were checked directly. This document distinguishes automated verification from external runtime acceptance.

## Execution status — 2026-12-10

- M0 test infrastructure commit: `43e27187e187c8ca353c30934609129bfa54516a`. Windows Actions run [48651187758](https://github.com/kurtchief/Vine-Review-Studio/actions/runs/48651187758) passed tests, vulnerability audit, self-contained publish and uploaded `VineReviewStudio-win-x64` (artifact `16458341564`, SHA-256 `665b65e23311556e0d5325dd8c1cfd476c18afcd782ad41b9e5405e32a85bade`).
- Current implementation regression run: `dotnet test tests/VineReviewStudio.Tests/VineReviewStudio.Tests.csproj -c Release --no-restore --logger "console;verbosity=minimal"` — 42 passed, 0 failed on Windows x64, .NET SDK 10.0.404 / runtime 10.0.16. Fixtures use generated inputs, isolated temporary roots and disposable SQLite databases.
- Smart-match synthetic benchmark: 8 generated held-out product-pattern photos; top-1 8/8, top-5 8/8, suggestion coverage 3/8, 66.0 ms total / 8.25 ms per photo. Machine: Windows NT 10.0.26200.0, x64, 14 logical processors; engine: CPU color/spatial/gradient v4. Five of eight cases abstained. This small fixture is not evidence of real-photo accuracy.
- ONNX Runtime DirectML resolves to 1.24.1. Vulnerability audit, final publish, installer validation, final commits and their Actions/artifact links are appended when complete.
- No live Vine/Amazon page, Google account, personal library, Ollama model, Tesseract installation, ONNX weight file or DirectML GPU was used. Those runtime checks remain externally blocked and are listed at the end.

## M0 — Baseline and regression infrastructure

Scope: inspect current branch/source/workflows and CI; add isolated Windows tests, STA/theme coverage and synthetic storage/import tests; wire test execution into CI.

Status: **automated verified locally and by CI**. Test project is excluded from the WPF application's compile glob. The M0 run and artifact are linked above. Current suite has since grown to 39 tests. Current final workflow status is recorded below.

## M1 — AI setup and listing/review workflow

Implemented: centralized local-first text, vision, OCR and ONNX preferences; Ollama model discovery and synthetic inference checks; OpenAI-compatible text requests with timeout, cancellation, response limits and loopback proxy/redirect protections; remote HTTPS use requires explicit consent. Product summaries persist with input hashes and stale results are rejected. Review generation requires firsthand notes and protects existing drafts.

Verification: mock HTTP and isolated storage/WPF tests pass as part of the 39-test suite. No live Ollama or remote endpoint and no real user-profile restart were tested.

Status: **implemented; automated verified; external model/runtime acceptance pending**.

## M2 — Smart matching UI and approval

Implemented: resizable review layout, top-five alternatives separate from catalog search, product metadata and previews, no-match states, grouping gallery, progress/cancellation, engine/evidence/errors, explicit single/group approval, read-only report, and transactional assignment of only photos that remain unassigned.

Verification: STA construction in both themes and assignment behavior pass synthetic tests. Full visual review on a target display is still required.

Status: **implemented; automated verified; human visual acceptance pending**.

## M3 — Matching and engine reliability

Implemented: aspect-preserving feature preprocessing, reduced neutral-background dominance, versioned caches, bounded image size, color/spatial/gradient scoring, distinctive-term ranking, soft EXIF/order-date compatibility, evidence/separation abstention, capture-time visual grouping, indexed references, per-photo failures, bounded Ollama/Tesseract paths and ONNX tensor validation. CPU, DirectML and CPU fallback are reported distinctly. SigLIP preprocessing is explicitly unsupported.

Verification: deterministic score/date/group/cache/failure tests pass. Synthetic benchmark result and environment are above. It covers only 8 generated patterns; there is no independent real-photo dataset, external-engine latency, DirectML result or measured real-photo accuracy. Ollama, Tesseract and ONNX inference need local models/hardware.

Status: **heuristic CPU path implemented and automated verified; real-photo and external-engine acceptance pending**.

## M4 — Photo library and Google Photos

Implemented: account-scoped media mappings and resumable import checkpointing; DPAPI-protected OAuth client/token material; PKCE/state validation; refresh-once after 401; bounded API/media reads and host/redirect checks; hash deduplication; atomic storage of originals and edits; idempotent mappings and transactional assignment operations. Legacy user files are retained.

Verification: isolated credential, duplicate/mapping, storage and bounded-download tests pass. No live Google account, pagination/expiry scenario against the service, account switch or interrupted Picker session was exercised.

Status: **implemented; synthetic/local behavior automated verified; live Google acceptance pending**.

## M5 — Amazon import and product management

Implemented: bounded sanitized HTML parsing and configurable selectors; import validation and duplicate/ambiguous ASIN/order reconciliation; preservation of notes, drafts and more advanced review states; validated metadata and Amazon image-host limits; transactional save before updating in-memory records; user-triggered listing retrieval and CSV/JSON/clipboard paths remain user controlled.

Verification: sanitized parser, synthetic merge, image allowlist/size/redirect and data-preservation tests pass. Authenticated Amazon pages, current selectors and queue behavior need an authorized manual run.

Status: **implemented; synthetic/local behavior automated verified; live Amazon acceptance pending**.

## M6 — Storage, backup, recovery and security

Implemented: transactional/idempotent schema setup with pre-migration snapshots; SQLite-backed photo/reference data and assignments; verified ZIP snapshot; restore path whitelist, traversal/size/database integrity checks, staging and rollback; OAuth material excluded from backups; disposable cache is excluded/rebuilt; legacy files are not deleted automatically.

Verification: isolated round-trip with BLOBs, edits, assignments, summary, settings and thumbnails; traversal rejection and injected rollback; migration snapshot checks. Current vulnerability report and final audit evidence are recorded below. No user database was opened.

Status: **implemented; automated verified; final dependency audit pending below**.

## M7 — Release engineering and final acceptance

Implemented: version 0.4.0, updated README and smart-matching guide, release notes, versioned Inno Setup metadata/icon, optional signing, installer SHA-256, and CI packaging for the app and installer. The app artifact is unsigned unless an authorized certificate is explicitly supplied. WebView2 Evergreen Runtime remains a prerequisite for the Amazon browser workspace.

Verification: final Windows restore/test/audit/publish/installer/Actions results, exact commits and artifact hashes are recorded below. No public release or deployment is authorized or performed.

Status: **implementation and Windows CI verification complete; real-machine and live-integration acceptance remains pending**.

## Final verification record

The baseline below was recorded from `5a65bc071926521b0959f25c25968cdd0d28275d` before the final installer repair.

- Local Windows x64 restore succeeded: `dotnet restore VineReviewStudio.csproj -r win-x64 -p:SelfContained=true`.
- Local regression suite: 42 passed, 0 failed on .NET SDK 10.0.404 / runtime 10.0.16. Local full-transitive NuGet vulnerability report: no vulnerable packages.
- Local self-contained publish succeeded. `publish/VineReviewStudio.exe` reports FileVersion 0.4.0.0, ProductVersion `0.4.0+5a65bc071926521b0959f25c25968cdd0d28275d`, SHA-256 `1D10DFBD581224B5467B26970B185BF99826EC0645531F1070C20815F1BF5D1F`.
- The M1–M6 push run [48666166326](https://github.com/kurtchief/Vine-Review-Studio/actions/runs/48666166326) passed all tests, audit and publish. Artifact `16466015008` (`VineReviewStudio-win-x64`) digest: `sha256:2cb3c71331bcecc66659d6d3a22f0555d3a79a867b8ac770ec36bab948314e6b`.
- The M3 fallback follow-up run [48666930242](https://github.com/kurtchief/Vine-Review-Studio/actions/runs/48666930242) passed all tests, audit and publish.
- Final M7 run [48667735243](https://github.com/kurtchief/Vine-Review-Studio/actions/runs/48667735243) completed with failure. Its 42-test regression suite, restore/audit and app publish passed; Inno Setup failed compiling `installer/VineReviewStudio.iss:35` with `Unknown type 'HKEY'`. Installer smoke test and artifact uploads were skipped.
- Handoff-checkpoint run [48668254219](https://github.com/kurtchief/Vine-Review-Studio/actions/runs/48668254219) failed on the same Inno Setup declaration. The script was corrected to declare the registry root as `Integer`, the type expected by Inno Setup's registry functions; the corrected version passed the later Windows runs listed below.
- Repair PR [#1](https://github.com/kurtchief/Vine-Review-Studio/pull/1), head commit `c7badc83c729b9cfdf08ed8759181a852c448ff6`, passed push run [48672927261](https://github.com/kurtchief/Vine-Review-Studio/actions/runs/48672927261) and PR run [48673007815](https://github.com/kurtchief/Vine-Review-Studio/actions/runs/48673007815). The Windows run reports 42 passed tests, no vulnerable packages, successful self-contained publish, successful installer compilation and successful silent install/reinstall/uninstall smoke test with the data-retention marker preserved.
- PR #1 was merged as main commit `72a5583f4b86470f8e2b43fe06e9c97ea5addf43`. Merged-main run [48676701411](https://github.com/kurtchief/Vine-Review-Studio/actions/runs/48676701411) passed 42 tests, restore, the vulnerability report (no vulnerable packages), self-contained publish, installer compilation, install/reinstall/uninstall smoke test and both artifact uploads. The smoke test preserved the marker outside the install directory.
- Main run `48676701411` uploaded app artifact `16469831244` (`VineReviewStudio-win-x64`), digest `sha256:f5cb510c4cfc447b01adb861b76669ee4da71c701f04e0dde67c997ff4220ec4`, and installer artifact `16467959682` (`VineReviewStudio-installer-win-x64`), digest `sha256:5e12de49da801bcfdd50678e29f45508a506f1c7c1eb8f173f13bd654227a3ab`. Installer executable SHA-256 from the packaged `.sha256` file: `b9ce9e30f2a7989b80a9ffd3cb3ba85e03c363b28c9c626d5d4453559e868e32`.
- Local `dotnet test` could not start because this workspace has no .NET SDK. CI ran the complete Windows suite successfully. Earlier local restore, audit and publish results are retained above as evidence for commit `5a65bc0`.
- The earlier M0 run [48651187758](https://github.com/kurtchief/Vine-Review-Studio/actions/runs/48651187758) passed and uploaded the initial M0 app artifact.

Resume instructions and the commit list are in [CURRENT-HANDOFF.md](CURRENT-HANDOFF.md). Do not call the app production-ready until the listed live account, model/hardware and real-photo acceptance checks are completed.

## Manual acceptance still required

1. On a disposable Windows profile, install, upgrade and uninstall the unsigned installer; confirm `%LOCALAPPDATA%\VineReviewStudio` remains intact and WebView2 is available.
2. With a test Google account and disposable photos, configure OAuth, import duplicate media, pause/resume and switch accounts; confirm scoped mappings and preserved originals.
3. With authorized Amazon access, validate current selectors, preview edits, ambiguous reconciliation, retrieval retry and image refresh.
4. On compatible hardware, configure a trusted Ollama vision model, Tesseract with language data and a documented compatible ONNX model; verify local-only behavior and separately exercise DirectML.
5. With an approved, independently labeled photo set, report top-1/top-5, recommendation coverage, latency, engine/model versions and hardware. The synthetic fixture above is not a substitute.
