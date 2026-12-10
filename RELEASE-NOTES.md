# Release notes

## 0.4.0 — 2026-12-10

This release completes the current M0–M7 implementation and adds regression coverage for local workflows. It remains an unsigned Windows build with external integration checks outstanding.

### Added and improved

- Optional AI settings for local-first text, local Ollama vision, OCR and ONNX; bounded requests, cancellation and actionable per-item failures.
- Listing summaries persisted per product with stale-input detection. Review generation requires firsthand notes and protects existing drafts.
- Smart photo matching with searchable top-five alternatives, abstention on low/ambiguous evidence, image grouping, explicit assignment approval, versioned caches and local benchmark export.
- Account-scoped Google Photos import checkpoints, DPAPI-protected OAuth material, bounded downloads and isolated import retries.
- Amazon import validation, duplicate/ambiguous reconciliation, preservation of review data, selector settings and bounded product-image downloads.
- Safer SQLite upgrades, transactional photo and assignment operations, verified backup creation and staged restore with rollback.
- Automated Windows test project and CI execution, security audit, self-contained publish and installer artifact pipeline.

### Verification

- Windows synthetic/local regression suite: 42 passed, 0 failed on .NET SDK 10.0.404 / runtime 10.0.16.
- Synthetic 8-image photo-pattern fixture: top-1 8/8, top-5 8/8, coverage 3/8, 66.0 ms total and 8.25 ms/photo on the recorded Windows x64 machine. This does not represent real-photo accuracy.
- The final GitHub Actions run, dependency audit, published artifact digest and installer validation are recorded in [DEVELOPMENT-ROADMAP.md](DEVELOPMENT-ROADMAP.md) after completion.

### Limitations

- No live Amazon or Google account, user's library, Ollama model, Tesseract installation, ONNX weight file or DirectML GPU was used. Those integrations require manual acceptance testing.
- The app does not submit reviews, place orders, bypass Amazon access controls or automatically download models.
- The installer is unsigned and requires the WebView2 Evergreen Runtime for its Amazon browser workspace.
- Do not treat heuristic smart-match suggestions as verified recognition; review them before assigning.
