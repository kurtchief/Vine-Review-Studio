using System.IO;
using System.Net;
using System.Net.Http;
using Xunit;

namespace VineReviewStudio.Tests;

public sealed class ImportTests
{
    [Fact]
    public void Clipboard_import_accepts_amazon_product_urls_and_deduplicates_asins()
    {
        var products = AmazonClipboard.Parse("Ceramic mug https://www.amazon.com/dp/B000000001\nAgain https://amazon.com/gp/product/B000000001?ref=x");

        var product = Assert.Single(products);
        Assert.Equal("B000000001", product.Asin);
        Assert.Equal("Ceramic mug", product.Title);
    }

    [Fact]
    public void Clipboard_import_rejects_lookalike_hosts()
    {
        Assert.Empty(AmazonClipboard.Parse("https://amazon.com.evil.example/dp/B000000001"));
    }

    [Fact]
    public void Product_json_requires_a_valid_array_and_asin()
    {
        Assert.Throws<FormatException>(() => VineImport.Parse("{}"));
        Assert.Throws<FormatException>(() => VineImport.Parse("[{\"asin\":\"bad\",\"title\":\"x\"}]"));
        Assert.Equal("B000000001", Assert.Single(VineImport.Parse("[{\"asin\":\"b000000001\",\"title\":\"Chair\"}]")).Asin);
    }

    [Fact]
    public async Task Html_parser_extracts_only_product_rows_without_running_scripts()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".html");
        try
        {
            await File.WriteAllTextAsync(path, "<div id='productTitle'>Desk lamp</div><div id='feature-bullets'>USB powered</div><script>fetch('https://invalid');</script><link rel='canonical' href='https://www.amazon.com/dp/B000000001'>");
            var item = Assert.Single(await AmazonParserSettings.ParseHtml(path, new(), 3));
            Assert.Equal("Desk lamp", item.Title);
            Assert.Equal("B000000001", item.Asin);
            Assert.Contains("USB powered", item.Details);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task Order_page_parser_bounds_fields_removes_script_text_and_rejects_untrusted_images()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".html");
        try
        {
            await File.WriteAllTextAsync(path, "<table><tr><td><a href='https://www.amazon.com/dp/B000000001'>Desk lamp</a><img src='https://evil.example/tracker.png'></td><td>Order 123-1234567-1234567 · Nov 7, 2026 · ETV: $12.34</td><script>steal tokens</script></tr></table>");
            var row = Assert.Single(await AmazonParserSettings.ParseHtml(path, new(), 0));
            Assert.Equal("B000000001", row.Asin);
            Assert.Equal("Desk lamp", row.Title);
            Assert.Equal("123-1234567-1234567", row.AmazonOrderId);
            Assert.Equal("Nov 7, 2026", row.OrderDate);
            Assert.Equal("12.34", row.Etv);
            Assert.Equal("", row.ImageUrl);
            Assert.DoesNotContain("steal tokens", row.Evidence, StringComparison.OrdinalIgnoreCase);
            Assert.True(row.Evidence.Length <= 4000);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Parser_settings_validate_selectors_and_write_atomically()
    {
        var root = Path.Combine(Path.GetTempPath(), "VineTests", Guid.NewGuid().ToString("N"));
        try
        {
            new AmazonParserSettings("tr.fixture", "#title").Save(root);
            Assert.Equal("tr.fixture", AmazonParserSettings.Load(root).RowSelector);
            Assert.ThrowsAny<Exception>(() => new AmazonParserSettings("[", "#title").Save(root));
            Assert.Equal("tr.fixture", AmazonParserSettings.Load(root).RowSelector);
        }
        finally { TestSupport.DeleteTempDirectory(root); }
    }

    [Fact]
    public void Amazon_import_merge_preserves_notes_drafts_photos_and_review_progress_and_skips_ambiguous_rows()
    {
        var existing = new Order
        {
            Asin = "B000000001", AmazonOrderId = "123-1234567-1234567", Title = "Original title",
            Details = "Old details", Notes = "Firsthand observations", Rating = "5", Draft = "Edited draft",
            Summary = "Old summary", SummaryInputHash = "old-hash", ReviewStatus = "Approved", Etv = "9.99",
            ImageUrl = "https://m.media-amazon.com/old.jpg"
        };
        var ambiguousA = new Order { Asin = "B000000002", AmazonOrderId = "123-1111111-1111111", Title = "Variant A" };
        var ambiguousB = new Order { Asin = "B000000002", AmazonOrderId = "123-2222222-2222222", Title = "Variant B" };
        var orders = new List<Order> { existing, ambiguousA, ambiguousB };
        var incoming = new[]
        {
            new AmazonPageItem { Asin = existing.Asin, AmazonOrderId = existing.AmazonOrderId, Title = "Updated lamp\nmarketing", Details = "New listing facts", OrderDate = "Nov 7, 2026", Etv = "12.34", ImageUrl = "https://evil.example/image.jpg", ReviewStatus = "Awaiting review" },
            new AmazonPageItem { Asin = existing.Asin, AmazonOrderId = existing.AmazonOrderId, Title = "Duplicate row", Details = "conflicting duplicate" },
            new AmazonPageItem { Asin = ambiguousA.Asin, Title = "Cannot identify order" },
            new AmazonPageItem { Asin = "bad", Title = "Invalid row" },
            new AmazonPageItem { Asin = "B000000003", Title = "New timer", Details = "New product facts", ImageUrl = "https://m.media-amazon.com/new.jpg", ReviewStatus = "Submitted" }
        };

        var result = AmazonImportMerger.Merge(orders, incoming);

        Assert.Equal(new AmazonImportMerger.Result(1, 1, 2, 1), result);
        Assert.Equal("New listing facts", existing.Details);
        Assert.Equal("Updated lamp", existing.Title);
        Assert.Equal("Firsthand observations", existing.Notes);
        Assert.Equal("Edited draft", existing.Draft);
        Assert.Equal("Old summary", existing.Summary);
        Assert.Equal("old-hash", existing.SummaryInputHash);
        Assert.Equal("Approved", existing.ReviewStatus);
        Assert.Equal("12.34", existing.Etv);
        Assert.Equal("https://m.media-amazon.com/old.jpg", existing.ImageUrl);
        Assert.Equal("New product facts", orders[^1].Details);
        Assert.Equal("https://m.media-amazon.com/new.jpg", orders[^1].ImageUrl);
    }

    [Fact]
    public async Task Google_media_download_is_host_checked_bounded_and_does_not_follow_redirects()
    {
        var payload = new byte[] { 1, 2, 3, 4 };
        using (var http = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(payload) })))
        {
            Assert.Equal(payload, await GooglePhotoPicker.DownloadMediaAsync(http, "https://lh3.googleusercontent.com/media", CancellationToken.None));
            await Assert.ThrowsAsync<InvalidDataException>(() => GooglePhotoPicker.DownloadMediaAsync(http,
                "https://lh3.googleusercontent.com/media", CancellationToken.None, maxBytes: 3));
        }

        using (var http = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Redirect)
        { Headers = { Location = new Uri("https://elsewhere.example/photo") } })))
            await Assert.ThrowsAsync<InvalidOperationException>(() => GooglePhotoPicker.DownloadMediaAsync(http,
                "https://lh3.googleusercontent.com/media", CancellationToken.None));

        using (var http = new HttpClient(new StubHandler(_ => throw new InvalidOperationException("Request must not be sent."))))
            await Assert.ThrowsAsync<InvalidDataException>(() => GooglePhotoPicker.DownloadMediaAsync(http,
                "https://googleusercontent.com.evil.example/media", CancellationToken.None));
    }

    [Fact]
    public async Task Amazon_thumbnail_download_is_host_checked_bounded_and_does_not_follow_redirects()
    {
        var payload = new byte[] { 8, 7, 6, 5 };
        using (var http = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(payload) })))
        {
            Assert.Equal(payload, await AmazonImageDownload.DownloadAsync(http, "https://m.media-amazon.com/images/I/fixture.jpg", CancellationToken.None));
            await Assert.ThrowsAsync<InvalidDataException>(() => AmazonImageDownload.DownloadAsync(http,
                "https://m.media-amazon.com/images/I/fixture.jpg", CancellationToken.None, maximumBytes: 3));
        }

        using (var http = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Redirect)
        { Headers = { Location = new Uri("https://other.example/photo") } })))
            await Assert.ThrowsAsync<InvalidOperationException>(() => AmazonImageDownload.DownloadAsync(http,
                "https://m.media-amazon.com/images/I/fixture.jpg", CancellationToken.None));

        using (var http = new HttpClient(new StubHandler(_ => throw new InvalidOperationException("Request must not be sent."))))
            await Assert.ThrowsAsync<InvalidDataException>(() => AmazonImageDownload.DownloadAsync(http,
                "https://media-amazon.com.evil.example/fixture.jpg", CancellationToken.None));
    }

    sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(send(request));
        }
    }
}
