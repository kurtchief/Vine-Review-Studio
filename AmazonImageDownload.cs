using System.IO;
using System.Net;
using System.Net.Http;

namespace VineReviewStudio;

internal static class AmazonImageDownload
{
    internal static bool IsAllowedUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0 &&
        (uri.Host.Equals("m.media-amazon.com", StringComparison.OrdinalIgnoreCase) ||
         uri.Host.Equals("images-na.ssl-images-amazon.com", StringComparison.OrdinalIgnoreCase));

    internal static async Task<byte[]> DownloadAsync(HttpClient client, string url, CancellationToken cancellationToken, long maximumBytes = 8 * 1024 * 1024)
    {
        if (!IsAllowedUrl(url)) throw new InvalidDataException("Product image URL is not on an approved Amazon image host.");
        using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if ((int)response.StatusCode is >= 300 and < 400)
            throw new InvalidOperationException("Amazon image redirected. Redirects are blocked to keep the request on approved image hosts.");
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is long length && length > maximumBytes)
            throw new InvalidDataException($"Product image exceeds the {maximumBytes / (1024 * 1024)} MB limit.");

        await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var output = new MemoryStream();
        var buffer = new byte[16 * 1024];
        int read;
        while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (output.Length + read > maximumBytes)
                throw new InvalidDataException($"Product image exceeds the {maximumBytes / (1024 * 1024)} MB limit.");
            output.Write(buffer, 0, read);
        }
        return output.ToArray();
    }
}
