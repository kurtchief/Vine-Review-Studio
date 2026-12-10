using System.Text.RegularExpressions;

namespace VineReviewStudio;

internal static class SmartScoring
{
    internal sealed record Assessment(Guid? SuggestedOrderId, string Evidence);
    internal sealed class CatalogIndex
    {
        internal readonly Order[] Orders;
        internal readonly HashSet<string>[] Documents;
        internal readonly HashSet<string>[] Titles;
        internal readonly HashSet<string>[] Details;
        internal readonly Dictionary<string, int> Frequencies;
        internal readonly Dictionary<Guid, int> ProductIndices;

        internal CatalogIndex(Order[] orders)
        {
            Orders = orders;
            ProductIndices = orders.Select((order, index) => (Id: order.Id, Index: index)).ToDictionary(value => value.Id, value => value.Index);
            Titles = orders.Select(order => Words(order.Title + " " + order.Asin)).ToArray();
            Details = orders.Select(order => Words(order.Details)).ToArray();
            Documents = orders.Select((order, index) => new HashSet<string>(Titles[index].Concat(Details[index]), StringComparer.OrdinalIgnoreCase)).ToArray();
            Frequencies = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var word in Documents.SelectMany(document => document).Distinct(StringComparer.OrdinalIgnoreCase))
                Frequencies[word] = Documents.Count(document => document.Contains(word));
        }
    }
    const double MinimumEvidence = .35;
    const double MinimumSeparation = .06;

    static readonly HashSet<string> GenericWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "the", "and", "with", "this", "that", "from", "for", "are", "was", "were", "have", "has", "had", "into", "onto", "your", "their", "they", "them", "an", "in", "of", "on", "at", "to", "is", "it", "as", "by", "or", "be", "image", "photo", "product", "item", "object", "visible", "appears", "shown", "show", "shows", "looks", "view", "picture", "background", "front", "back", "side", "top", "bottom", "left", "right", "small", "large", "new", "black", "white", "color", "colored", "made", "used", "use", "one", "two", "three", "there", "here", "some", "many", "more", "most", "very", "only", "also", "each", "other", "thing", "part", "place", "people", "brand"
    };

    public static HashSet<string> Words(string text) => Regex.Matches(text.ToLowerInvariant(), @"[\p{L}\p{N}][\p{L}\p{N}-]{1,}")
        .Select(match => match.Value.Trim('-'))
        .Where(word => word.Length >= 2 && !GenericWords.Contains(word))
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public static double TextScore(string description, Order order, IReadOnlyCollection<Order> catalog)
    {
        var index = CreateIndex(catalog.Count == 0 ? new[] { order } : catalog.ToArray());
        return TextScore(description, order, index);
    }

    public static CatalogIndex CreateIndex(Order[] catalog) => new(catalog);

    public static double TextScore(string description, Order order, CatalogIndex catalog)
    {
        var observed = Words(description);
        if (observed.Count == 0) return 0;
        var productIndex = catalog.ProductIndices.GetValueOrDefault(order.Id, -1);
        var title = productIndex >= 0 ? catalog.Titles[productIndex] : Words(order.Title + " " + order.Asin);
        var details = productIndex >= 0 ? catalog.Details[productIndex] : Words(order.Details);
        double totalWeight = 0, matchedWeight = 0;
        foreach (var word in observed)
        {
            var frequency = catalog.Frequencies.GetValueOrDefault(word);
            var inverseFrequency = 1 + Math.Log((catalog.Orders.Length + 1d) / (frequency + 1d));
            totalWeight += inverseFrequency;
            if (title.Contains(word)) matchedWeight += inverseFrequency * 1.5;
            else if (details.Contains(word)) matchedWeight += inverseFrequency;
        }
        return totalWeight == 0 ? 0 : Math.Clamp(matchedWeight / totalWeight, 0, 1);
    }

    public static double DateCompatibility(double visualScore, DateTime? capture, string? orderDate)
    {
        if (capture is null || !DateTime.TryParse(orderDate, out var ordered)) return visualScore;
        var days = (capture.Value.Date - ordered.Date).TotalDays;
        var compatibility = days < 0
            ? .75 + .25 * Math.Exp(days / 14)
            : .80 + .20 * Math.Exp(-days / 60);
        return visualScore * compatibility;
    }

    public static SmartMatcher.Candidate[] Rank(Order[] orders, IReadOnlyDictionary<Guid, double> visualScores,
        string description, DateTime? capture)
        => Rank(orders, visualScores, description, capture, CreateIndex(orders));

    public static SmartMatcher.Candidate[] Rank(Order[] orders, IReadOnlyDictionary<Guid, double> visualScores,
        string description, DateTime? capture, CatalogIndex index)
    {
        var textScores = string.IsNullOrWhiteSpace(description)
            ? new Dictionary<Guid, double>()
            : orders.ToDictionary(order => order.Id, order => TextScore(description, order, index));
        var hasTextEvidence = textScores.Values.Any(score => score > 0);
        return orders
            .Where(order => visualScores.ContainsKey(order.Id) || hasTextEvidence)
            .Select(order =>
            {
                var visual = visualScores.GetValueOrDefault(order.Id);
                var text = textScores.GetValueOrDefault(order.Id);
                var raw = hasTextEvidence && visualScores.ContainsKey(order.Id) ? .45 * visual + .55 * text : hasTextEvidence ? text : visual;
                return new SmartMatcher.Candidate(order, DateCompatibility(raw, capture, order.OrderDate));
            })
            .Where(candidate => double.IsFinite(candidate.Score) && candidate.Score > 0)
            .OrderByDescending(candidate => candidate.Score)
            .ThenBy(candidate => candidate.Product.Asin, StringComparer.OrdinalIgnoreCase)
            .Take(5)
            .ToArray();
    }

    public static Assessment Assess(IReadOnlyList<SmartMatcher.Candidate> candidates)
    {
        if (candidates.Count == 0) return new(null, "No product references or distinctive text support a suggestion. Search the full catalog.");
        var best = candidates[0].Score;
        if (best < MinimumEvidence) return new(null, "Low evidence: the leading visual or text match is weak. Choose from the ranked alternatives or search the catalog.");
        if (candidates.Count > 1 && best - candidates[1].Score < MinimumSeparation)
            return new(null, "Ambiguous: top alternatives are too close to recommend one. Choose manually.");
        return new(candidates[0].Product.Id, "Evidence is distinct enough to place this product first. This ranking is heuristic, not a calibrated probability.");
    }

    public static SmartMatcher.Match[] GroupNearby(IEnumerable<SmartMatcher.Match> matches, SmartMatcher.Match anchor, int minutes)
    {
        if (anchor.Captured is not { } capture || anchor.SuggestedOrderId is not { } suggested || anchor.Features is null) return Array.Empty<SmartMatcher.Match>();
        var window = Math.Clamp(minutes, 2, 120);
        return matches.Where(match => match.SuggestedOrderId == suggested && match.Captured is { } date && match.Features is not null &&
            Math.Abs((date - capture).TotalMinutes) <= window && SmartImageFeatures.Similarity(anchor.Features, match.Features) >= .90)
            .ToArray();
    }
}
