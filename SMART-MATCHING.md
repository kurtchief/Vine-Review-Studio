# Smart photo matching (0.4.0)

Smart matching is a review aid. It ranks possible products, reports the active engine and evidence, abstains on weak or close results, and requires the user to approve assignments. It does not claim calibrated confidence or automatically assign photos.

## CPU baseline

The built-in CPU encoder decodes a photo, preserves its aspect ratio on a neutral letterbox canvas, and creates normalized color-histogram, 4×4 spatial-color and per-cell gradient features. Similarity weights those feature groups 0.4, 0.3 and 0.3. Neutral and near-white/near-black background pixels contribute less. Inputs over 80 megapixels are rejected for analysis; original photo data is retained. Results are cached under a versioned key in the disposable match cache.

Candidate ranking compares an unassigned photo with product reference thumbnails and already assigned library photos. Optional OCR/vision descriptions are matched against distinctive product title, ASIN and listing-detail terms; title terms weigh more than details and common terms are removed. Order date is a soft compatibility factor when EXIF capture date exists. Import time is never substituted for capture time. With no usable text evidence the visual ranking is retained. The current minimum evidence and separation thresholds are heuristics, not calibrated probabilities.

Top five alternatives are displayed separately from full-catalog search. The system abstains when the top evidence is weak or the leading alternatives are too close. Nearby-photo grouping requires a matching suggestion, EXIF capture times within the selected 2–120 minute window and visual similarity of at least 0.90. Unknown capture dates cannot be grouped automatically. User approval assigns only photos that remain unassigned when the transaction commits.

## Optional engines

### Ollama vision

Enable local vision in Settings and select an installed vision-capable Ollama model. The setup screen can query Ollama and test a synthetic image. Photo requests are limited in size, loopback-only, not sent through a proxy and not followed across redirects. Model responses are untrusted text and contribute only matching terms. Errors are shown per photo; the CPU ranking can still be used. No model is silently downloaded or substituted.

### Tesseract OCR

Configure an installed trusted `tesseract.exe` and a language installed with it (for example `eng`). Processing uses a bounded temporary input, timeout, cancellation and bounded output. The OCR cache key includes engine version, language and photo content. Missing executable/language and process failures appear as per-photo diagnostics.

### ONNX image encoder

Select a trusted standalone image encoder that accepts one float NCHW RGB tensor with fixed square dimensions and returns a pooled `[1,D]` embedding. Unsupported dynamic/multiple inputs, unexpected ranks, non-finite vectors and zero vectors fail clearly. CPU execution is the default; DirectML is optional. If DirectML provider initialization is unavailable, the app falls back to CPU and displays that provider status. No model file is downloaded or included. The application validates tensor shape but cannot verify a model's training, license, intended preprocessing, semantic quality or provenance. Use a trusted model with its own documented preprocessing contract. SigLIP-specific preprocessing is not implemented.

## Regression benchmark

On 2026-12-10 the Windows x64 synthetic held-out fixture ran on .NET 10.0.16, Windows NT 10.0.26200.0, 14 logical processors. It contained 8 generated product-pattern images: top-1 was 8/8, top-5 was 8/8, recommendation coverage was 3/8, elapsed time was 66.0 ms total (8.25 ms/photo). Engine: CPU color/spatial/gradient v4. The coverage figure means the heuristic abstained on 5 of 8 images. This small, generated fixture tests deterministic scoring and abstention only. It is not representative of household products, variants, lighting, backgrounds, camera angles, OCR, external engines or user-photo accuracy. No real-photo benchmark, GPU measurement or comparative baseline is available.

The 42-test Windows regression suite passed in the merged-main M7 Actions run [48676701411](https://github.com/kurtchief/Vine-Review-Studio/actions/runs/48676701411). That verifies automated regression behavior; it does not add real-photo accuracy evidence.

Use **Benchmark assigned photos** for a read-only report over locally assigned photos. It excludes the identical photo from its own references but may compare against similar photos of the same product; the resulting report is not an independent accuracy estimate. Keep product groups and any exported report local. Confirm suggestions manually.

## Known limitations

- CPU features are visual heuristics, not a semantic embedding; visually similar products can remain ambiguous.
- OCR and vision quality depends on locally installed engines/models. No supported-model pack, licensing manifest, checksum catalogue or GPU runtime acceptance is provided.
- EXIF may be absent or wrong; unknown dates do not contribute a time-based grouping.
- Actual top-1/top-5 accuracy and coverage on the user's photos are unmeasured.
- DirectML, Ollama and Tesseract need manual Windows verification on the target machine.
