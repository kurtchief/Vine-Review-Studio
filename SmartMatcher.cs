using System.IO;

namespace VineReviewStudio;

internal sealed record SmartMatchOptions(bool VisionEnabled, string VisionModel, string OcrPath, string OcrLanguage, string OnnxPath, bool UseDirectMl)
{
    public static SmartMatchOptions Defaults => new(false, "qwen2.5vl:7b", "", "eng", "", false);
}

internal static class SmartMatcher
{
    internal sealed record Candidate(Order Product, double Score);
    internal sealed record Match(PhotoLibrary.Photo Photo, Candidate[] Candidates, DateTime? Captured = null, string Description = "",
        float[]? Features = null, Guid? SuggestedOrderId = null, string Evidence = "", string Engine = "", string Error = "");

    public static List<Match> Run(PhotoLibrary library, Order[] orders, IProgress<string> progress, CancellationToken ct,
        string? visionModel = null, string? ocrPath = null, string? onnxPath = null, bool gpu = false, bool benchmark = false) =>
        Run(library, orders, progress, ct,
            new SmartMatchOptions(!string.IsNullOrWhiteSpace(visionModel), visionModel ?? "", ocrPath ?? "", "eng", onnxPath ?? "", gpu), benchmark);

    public static List<Match> Run(PhotoLibrary library, Order[] orders, IProgress<string> progress, CancellationToken ct,
        SmartMatchOptions options, bool benchmark = false)
    {
        using var vision = options.VisionEnabled ? new SmartLocalVision(options.VisionModel, ct) : null;
        using var encoder = string.IsNullOrWhiteSpace(options.OnnxPath) ? null : new SmartOnnx(options.OnnxPath, options.UseDirectMl);
        float[] Features(byte[] bytes) => encoder?.Encode(library, bytes) ?? SmartImageFeatures.Get(library, bytes);
        double Similarity(float[] a, float[] b) => encoder is null ? SmartImageFeatures.Similarity(a, b) : SmartOnnx.Similarity(a, b);

        var references = new List<(Order Product, float[] Features, string? Hash)>();
        foreach (var order in orders)
        {
            ct.ThrowIfCancellationRequested();
            if (!File.Exists(order.ThumbnailPath)) continue;
            try { references.Add((order, Features(File.ReadAllBytes(order.ThumbnailPath)), null)); }
            catch (Exception ex) when (ex is not OperationCanceledException) { progress.Report($"Reference image skipped for {order.Asin}: {ex.Message}"); }
        }
        foreach (var order in orders)
        foreach (var assigned in library.ForOrder(order))
        {
            ct.ThrowIfCancellationRequested();
            try { references.Add((order, Features(library.Bytes(assigned.Hash)), assigned.Hash)); }
            catch (Exception ex) when (ex is not OperationCanceledException) { progress.Report($"Assigned reference skipped for {order.Asin}: {ex.Message}"); }
        }

        var assignmentCounts = library.AssignmentCounts();
        var photos = library.Photos().Where(photo => benchmark
            ? assignmentCounts.GetValueOrDefault(photo.Hash) > 0
            : assignmentCounts.GetValueOrDefault(photo.Hash) == 0).ToArray();
        var results = new List<Match>(photos.Length);
        var catalog = SmartScoring.CreateIndex(orders);
        var engine = encoder is not null
            ? $"ONNX Runtime {encoder.Provider}{(encoder.ProviderNotice is null ? "" : " — " + encoder.ProviderNotice)}"
            : "CPU color, spatial and gradient features";
        if (options.VisionEnabled) engine += " + local Ollama vision";
        if (!string.IsNullOrWhiteSpace(options.OcrPath)) engine += " + Tesseract OCR";

        for (var index = 0; index < photos.Length; index++)
        {
            ct.ThrowIfCancellationRequested();
            var photo = photos[index];
            try
            {
                var bytes = library.Bytes(photo.Hash);
                float[]? features = null;
                var errors = new List<string>();
                try { features = Features(bytes); }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { errors.Add("Image encoder failed: " + ex.Message); }

                var description = "";
                if (vision is not null)
                {
                    try { description = vision.Describe(library, bytes, ct); }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex) { errors.Add("Ollama vision failed: " + ex.Message); }
                }
                if (!string.IsNullOrWhiteSpace(options.OcrPath))
                {
                    try
                    {
                        var text = SmartOcr.Read(library, bytes, options.OcrPath, ct, options.OcrLanguage);
                        if (!string.IsNullOrWhiteSpace(text)) description = string.Join(" ", description, text).Trim();
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex) { errors.Add("Tesseract OCR failed: " + ex.Message); }
                }

                var captured = SmartCapture.Read(library, photo);
                var visualScores = new Dictionary<Guid, double>();
                if (features is not null)
                {
                    foreach (var reference in references)
                    {
                        if (reference.Hash == photo.Hash) continue;
                        var score = Similarity(features, reference.Features);
                        if (!visualScores.TryGetValue(reference.Product.Id, out var current) || score > current)
                            visualScores[reference.Product.Id] = score;
                    }
                }

                var candidates = SmartScoring.Rank(orders, visualScores, description, captured, catalog);
                var assessment = SmartScoring.Assess(candidates);
                results.Add(new Match(photo, candidates, captured, description, features, assessment.SuggestedOrderId,
                    assessment.Evidence, engine, string.Join(" ", errors)));
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                results.Add(new Match(photo, Array.Empty<Candidate>(), null,
                    Evidence: "This photo could not be analyzed. Retry after checking its file format.", Engine: engine, Error: ex.Message));
            }
            progress.Report($"Analyzed {index + 1}/{photos.Length} photos");
        }
        return results;
    }
}
