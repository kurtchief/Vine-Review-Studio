using System.Text.RegularExpressions;

namespace VineReviewStudio;

public static class AmazonImportMerger
{
    public sealed record Result(int Added, int Updated, int Skipped, int Ambiguous);

    public static Result Merge(List<Order> orders, IEnumerable<AmazonPageItem> incoming)
    {
        var added = 0;
        var updated = 0;
        var skipped = 0;
        var ambiguous = 0;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in incoming)
        {
            var asin = item.Asin?.Trim().ToUpperInvariant() ?? "";
            var title = item.Title?.Trim() ?? "";
            if (!Regex.IsMatch(asin, "^[A-Z0-9]{10}$") || title.Length == 0)
            {
                skipped++;
                continue;
            }

            var rawOrderId = item.AmazonOrderId ?? "";
            var orderId = Regex.IsMatch(rawOrderId, "^\\d{3}-\\d{7}-\\d{7}$") ? rawOrderId : "";
            if (!seen.Add(asin + "|" + orderId))
            {
                skipped++;
                continue;
            }

            var matches = orders.Where(order => string.Equals(order.Asin, asin, StringComparison.OrdinalIgnoreCase) &&
                (orderId.Length == 0 || string.IsNullOrWhiteSpace(order.AmazonOrderId) || order.AmazonOrderId == orderId)).ToArray();
            if (matches.Length > 1)
            {
                ambiguous++;
                continue;
            }

            Order product;
            if (matches.SingleOrDefault() is { } matched)
            {
                product = matched;
                updated++;
            }
            else
            {
                product = new Order { Asin = asin, Title = MainWindow.CleanTitle(title) };
                orders.Add(product);
                added++;
            }

            if (!string.IsNullOrWhiteSpace(item.Details))
            {
                product.Details = Trim(item.Details, 30_000);
                product.Title = MainWindow.CleanTitle(title);
            }

            var image = AllowedImage(item.ImageUrl);
            if (image is not null) product.ImageUrl = image;
            if (DateTime.TryParse(item.OrderDate, System.Globalization.CultureInfo.GetCultureInfo("en-US"),
                    System.Globalization.DateTimeStyles.AllowWhiteSpaces, out var date))
                product.OrderDate = date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            if (decimal.TryParse(item.Etv, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var etv) && etv >= 0)
                product.Etv = etv.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            if (orderId.Length > 0) product.AmazonOrderId = orderId;
            ApplyReviewStatus(product, item.ReviewStatus);
        }

        return new Result(added, updated, skipped, ambiguous);
    }

    static string? AllowedImage(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            uri.UserInfo.Length > 0 || !(uri.Host.Equals("m.media-amazon.com", StringComparison.OrdinalIgnoreCase) ||
            uri.Host.Equals("images-na.ssl-images-amazon.com", StringComparison.OrdinalIgnoreCase))) return null;
        return uri.AbsoluteUri;
    }

    static void ApplyReviewStatus(Order product, string? incoming)
    {
        if (incoming is not ("Awaiting review" or "Submitted" or "Approved" or "Rejected")) return;
        var current = product.ReviewStatus ?? "";
        if (current == "Approved" && incoming != "Approved") return;
        if (current is "Submitted" or "Rejected" && incoming == "Awaiting review") return;
        product.ReviewStatus = incoming;
    }

    static string Trim(string value, int max) => value.Length <= max ? value : value[..max];
}
