using System.IO;
using System.Diagnostics;
using System.Windows.Media;
using Xunit.Abstractions;
using Xunit;

namespace VineReviewStudio.Tests;

public sealed class SmartMatchingTests
{
    readonly ITestOutputHelper output;
    public SmartMatchingTests(ITestOutputHelper output) => this.output = output;

    static readonly Color[] Palette =
    {
        Colors.Tomato, Colors.DodgerBlue, Colors.LimeGreen, Colors.Gold,
        Colors.MediumOrchid, Colors.Cyan, Colors.DarkOrange, Colors.SlateBlue
    };

    [Fact]
    public void Visual_features_compare_repeated_synthetic_products_and_reject_dissimilar_patterns()
    {
        TestSupport.OnSta(() =>
        {
            var root = TempRoot();
            try
            {
                var library = new PhotoLibrary(root);
                var reference = SmartImageFeatures.Get(library, TestSupport.ProductPattern(Palette[0], 0));
                var repeat = SmartImageFeatures.Get(library, TestSupport.ProductPattern(Palette[0], 0, .86));
                var different = SmartImageFeatures.Get(library, TestSupport.ProductPattern(Palette[4], 2));

                var repeatedScore = SmartImageFeatures.Similarity(reference, repeat);
                var differentScore = SmartImageFeatures.Similarity(reference, different);
                Assert.Equal(1, SmartImageFeatures.Similarity(reference, reference), 5);
                Assert.True(repeatedScore > .70, $"Repeated object similarity was {repeatedScore:0.000}.");
                Assert.True(repeatedScore > differentScore + .10,
                    $"Repeated score {repeatedScore:0.000} should exceed different score {differentScore:0.000}.");
            }
            finally { TestSupport.DeleteTempDirectory(root); }
            return true;
        });
    }

    [Fact]
    public void Synthetic_held_out_matching_fixture_reports_top1_and_top5_coverage()
    {
        TestSupport.OnSta(() =>
        {
            var root = TempRoot();
            try
            {
                var library = new PhotoLibrary(root);
                var orders = Palette.Select((color, index) => new Order
                {
                    Id = Guid.NewGuid(), Asin = $"B0000000{index + 1:00}",
                    Title = $"Synthetic {index} {new[] { "lamp", "mug", "case", "tool", "vase", "speaker", "bottle", "clock" }[index]}"
                }).ToArray();
                var references = orders.Select((_, index) => SmartImageFeatures.Get(library, TestSupport.ProductPattern(Palette[index], index))).ToArray();
                var catalog = SmartScoring.CreateIndex(orders);
                var top1 = 0;
                var top5 = 0;
                var covered = 0;
                var elapsed = Stopwatch.StartNew();

                for (var index = 0; index < orders.Length; index++)
                {
                    var heldOut = SmartImageFeatures.Get(library, TestSupport.ProductPattern(Palette[index], index, .88));
                    var scores = orders.Select((order, candidate) => new
                    {
                        order.Id,
                        Score = SmartImageFeatures.Similarity(heldOut, references[candidate])
                    }).ToDictionary(value => value.Id, value => value.Score);
                    var ranked = SmartScoring.Rank(orders, scores, "", null, catalog);
                    var expected = orders[index].Id;
                    if (ranked.FirstOrDefault()?.Product.Id == expected) top1++;
                    if (ranked.Take(5).Any(candidate => candidate.Product.Id == expected)) top5++;
                    if (SmartScoring.Assess(ranked).SuggestedOrderId is not null) covered++;
                }
                elapsed.Stop();

                Assert.Equal(8, orders.Length);
                Assert.Equal(8, top1);
                Assert.Equal(8, top5);
                Assert.Equal(3, covered);
                output.WriteLine($"Synthetic benchmark: n={orders.Length}; top1={top1}/{orders.Length}; top5={top5}/{orders.Length}; coverage={covered}/{orders.Length}; elapsed={elapsed.Elapsed.TotalMilliseconds:0.0} ms; mean={elapsed.Elapsed.TotalMilliseconds / orders.Length:0.00} ms/photo; engine=CPU color/spatial/gradient v4; runtime={Environment.Version}; os={Environment.OSVersion}; arch={System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}; logicalProcessors={Environment.ProcessorCount}.");
                Assert.True(SmartScoring.DateCompatibility(.6, null, "2026-01-01") == .6);
            }
            finally { TestSupport.DeleteTempDirectory(root); }
            return true;
        });
    }

    [Fact]
    public void Generic_vision_text_does_not_create_a_suggestion_and_close_scores_abstain()
    {
        var orders = new[]
        {
            new Order { Asin = "B000000001", Title = "Blue travel mug" },
            new Order { Asin = "B000000002", Title = "Blue coffee mug" }
        };
        var index = SmartScoring.CreateIndex(orders);
        var genericWords = SmartScoring.Words("This product image shows an object in the background.");
        Assert.Empty(genericWords);
        Assert.Empty(SmartScoring.Rank(orders, new Dictionary<Guid, double>(), "This product image shows an object in the background.", null, index));
        var visualOnly = Assert.Single(SmartScoring.Rank(orders, new Dictionary<Guid, double> { [orders[0].Id] = .8 },
            "This product image shows an object in the background.", null, index));
        Assert.Equal(.8, visualOnly.Score, 5);

        var ambiguous = new[] { new SmartMatcher.Candidate(orders[0], .82), new SmartMatcher.Candidate(orders[1], .80) };
        var assessment = SmartScoring.Assess(ambiguous);
        Assert.Null(assessment.SuggestedOrderId);
        Assert.Contains("Ambiguous", assessment.Evidence);
    }

    [Fact]
    public void DirectML_initialization_failure_uses_cpu_and_reports_fallback()
    {
        var cpuCreated = false;
        var selected = SmartOnnx.CreateSession(true,
            () => throw new DllNotFoundException("synthetic provider unavailable"),
            () => { cpuCreated = true; return "cpu-session"; });

        Assert.True(cpuCreated);
        Assert.Equal("cpu-session", selected.Session);
        Assert.Equal("CPU", selected.Provider);
        Assert.Contains("CPU fallback", selected.Notice);
    }

    [Fact]
    public void DirectML_session_is_used_when_provider_initializes()
    {
        var cpuCreated = false;
        var selected = SmartOnnx.CreateSession(true,
            () => "directml-session",
            () => { cpuCreated = true; return "cpu-session"; });

        Assert.False(cpuCreated);
        Assert.Equal("directml-session", selected.Session);
        Assert.Equal("DirectML", selected.Provider);
        Assert.Null(selected.Notice);
    }

    [Fact]
    public void Non_provider_model_errors_do_not_trigger_cpu_fallback()
    {
        var cpuCreated = false;
        Assert.Throws<InvalidDataException>(() => SmartOnnx.CreateSession(true,
            () => throw new InvalidDataException("synthetic invalid model"),
            () => { cpuCreated = true; return "cpu-session"; }));

        Assert.False(cpuCreated);
    }

    [Fact]
    public void Nearby_group_requires_known_capture_times_shared_suggestion_and_visual_similarity()
    {
        TestSupport.OnSta(() =>
        {
            var root = TempRoot();
            try
            {
                var library = new PhotoLibrary(root);
                var first = SmartImageFeatures.Get(library, TestSupport.ProductPattern(Palette[0], 0));
                var similar = SmartImageFeatures.Get(library, TestSupport.ProductPattern(Palette[0], 0, .9));
                var different = SmartImageFeatures.Get(library, TestSupport.ProductPattern(Palette[5], 1));
                var orderId = Guid.NewGuid();
                var otherOrderId = Guid.NewGuid();
                var capture = new DateTime(2026, 11, 1, 12, 0, 0);
                var rows = new[]
                {
                    Match("a", first, orderId, capture),
                    Match("b", similar, orderId, capture.AddMinutes(5)),
                    Match("c", similar, orderId, capture.AddMinutes(40)),
                    Match("d", similar, otherOrderId, capture.AddMinutes(3)),
                    Match("e", similar, orderId, null),
                    Match("f", different, orderId, capture.AddMinutes(2))
                };

                var unrelatedSimilarity = SmartImageFeatures.Similarity(first, different);
                Assert.True(unrelatedSimilarity < .90, $"Unrelated visual coherence score was {unrelatedSimilarity:0.000}.");
                var grouped = SmartScoring.GroupNearby(rows, rows[0], 10);
                Assert.Equal(new[] { "a", "b" }, grouped.Select(match => match.Photo.Hash).OrderBy(hash => hash));
                Assert.Empty(SmartScoring.GroupNearby(rows, rows[4], 10));
            }
            finally { TestSupport.DeleteTempDirectory(root); }
            return true;
        });
    }

    static SmartMatcher.Match Match(string hash, float[] features, Guid orderId, DateTime? capture)
    {
        var photo = new PhotoLibrary.Photo(hash, hash + ".png", "fixture", DateTimeOffset.UtcNow, hash + ".original", hash + ".jpg");
        return new SmartMatcher.Match(photo, Array.Empty<SmartMatcher.Candidate>(), capture,
            Features: features, SuggestedOrderId: orderId);
    }

    static string TempRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "VineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return root;
    }
}
