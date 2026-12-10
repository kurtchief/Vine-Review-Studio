using System.IO;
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
}
