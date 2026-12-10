using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace VineReviewStudio;

public sealed record AmazonParserSettings(
    string RowSelector = "tr,[role=row],.vvp-orders-table--row,.vvp-reviews-table--row",
    string TitleSelector = "#productTitle")
{
    const int MaxHtmlBytes = 30 * 1024 * 1024;
    const int MaxRows = 500;
    const int MaxDetails = 30_000;
    const string AmazonImageHost = "m.media-amazon.com";
    static readonly string[] DetailSelectors =
    {
        "#feature-bullets", "#productDescription", "#productDetails_techSpec_section_1",
        "#productDetails_detailBullets_sections1", "#detailBullets_feature_div"
    };

    public static AmazonParserSettings Load(string root)
    {
        var path = Path.Combine(root, "amazon-parser.json");
        return File.Exists(path) ? JsonSerializer.Deserialize<AmazonParserSettings>(File.ReadAllText(path)) ?? new() : new();
    }

    public void Save(string root)
    {
        ValidateSelector(RowSelector, nameof(RowSelector));
        ValidateSelector(TitleSelector, nameof(TitleSelector));
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "amazon-parser.json");
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(this));
            File.Move(temp, path, overwrite: true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    static void ValidateSelector(string selector, string name)
    {
        if (string.IsNullOrWhiteSpace(selector) || selector.Length > 512)
            throw new InvalidDataException($"{name} must contain 1 to 512 characters.");
        var document = new HtmlParser().ParseDocument("<html><body><div id='productTitle'></div><div id='sample'></div></body></html>");
        _ = document.QuerySelectorAll(selector);
    }

    public static async Task<List<AmazonPageItem>> ParseHtml(string path, AmazonParserSettings settings, int mode)
    {
        var file = new FileInfo(path);
        if (file.Length > MaxHtmlBytes) throw new InvalidDataException("HTML exceeds 30 MB.");
        ValidateSelector(settings.RowSelector, nameof(RowSelector));
        ValidateSelector(settings.TitleSelector, nameof(TitleSelector));
        var document = await new HtmlParser().ParseDocumentAsync(await File.ReadAllTextAsync(path));
        foreach (var element in document.QuerySelectorAll("script,style,noscript").ToArray()) element.Remove();

        if (mode == 3) return ParseProduct(document, settings);
        var result = new List<AmazonPageItem>();
        foreach (var row in document.QuerySelectorAll(settings.RowSelector).Take(MaxRows))
        {
            var link = row.QuerySelectorAll("a[href]").FirstOrDefault(anchor => ReadAsin(anchor.GetAttribute("href") ?? "").Length > 0);
            if (link is null) continue;
            var title = Clean(link.TextContent, 1000);
            if (title.Length == 0) title = Clean(link.QuerySelector("img")?.GetAttribute("alt") ?? "", 1000);
            if (title.Length == 0) continue;
            var evidence = Clean(row.TextContent, 4000);
            var image = AllowedImage(row.QuerySelector("img")?.GetAttribute("src"));
            result.Add(new AmazonPageItem
            {
                Asin = ReadAsin(link.GetAttribute("href") ?? ""),
                Title = title,
                Evidence = evidence,
                AmazonOrderId = Regex.Match(evidence, @"\b\d{3}-\d{7}-\d{7}\b").Value,
                OrderDate = Regex.Match(evidence, @"\b[A-Za-z]{3,9} \d{1,2},? \d{4}\b").Value,
                Etv = Regex.Match(evidence, @"(?:ETV|estimated tax(?:able)? value)\s*:?\s*\$([\d,]+\.\d{2})", RegexOptions.IgnoreCase).Groups[1].Value.Replace(",", ""),
                ImageUrl = image ?? ""
            });
        }
        return result;
    }

    static List<AmazonPageItem> ParseProduct(IDocument document, AmazonParserSettings settings)
    {
        var title = Clean(document.QuerySelector(settings.TitleSelector)?.TextContent ?? "", 1000);
        var canonical = document.QuerySelector("link[rel=canonical]")?.GetAttribute("href") ?? "";
        var asin = ReadAsin(canonical);
        if (asin.Length == 0) asin = document.QuerySelector("#ASIN")?.GetAttribute("value")?.ToUpperInvariant() ?? "";
        if (!Regex.IsMatch(asin, "^[A-Z0-9]{10}$") || title.Length == 0) return new();
        var details = string.Join("\n\n", DetailSelectors.Select(selector => Clean(document.QuerySelector(selector)?.TextContent ?? "", MaxDetails))
            .Where(value => value.Length > 0));
        return new()
        {
            new AmazonPageItem
            {
                Asin = asin, Title = title, Details = Trim(details, MaxDetails),
                ImageUrl = AllowedImage(document.QuerySelector("#landingImage")?.GetAttribute("src")) ?? ""
            }
        };
    }

    static string ReadAsin(string value) => Regex.Match(value, @"/(?:dp|gp/product)/([A-Za-z0-9]{10})(?![A-Za-z0-9])").Groups[1].Value.ToUpperInvariant();

    static string? AllowedImage(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            !(uri.Host.Equals(AmazonImageHost, StringComparison.OrdinalIgnoreCase) ||
              uri.Host.Equals("images-na.ssl-images-amazon.com", StringComparison.OrdinalIgnoreCase))) return null;
        return uri.AbsoluteUri;
    }

    static string Clean(string value, int max) => Trim(Regex.Replace(value, @"\s+", " ").Trim(), max);
    static string Trim(string value, int max) => value.Length <= max ? value : value[..max];
}
