using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.IO;
using System.Text.Json;

namespace VineReviewStudio;

public sealed class AiClient : IDisposable
{
    const int MaxResponseBytes = 4 * 1024 * 1024;
    readonly HttpClient http;
    readonly Uri completionUri;
    readonly TimeSpan timeout;

    public AiClient(string endpoint, bool allowRemote, TimeSpan? timeout = null)
        : this(endpoint, allowRemote, timeout, CreateHandler(endpoint, allowRemote)) { }

    internal AiClient(string endpoint, bool allowRemote, TimeSpan? timeout, HttpMessageHandler handler)
    {
        var baseUri = ValidateEndpoint(endpoint, allowRemote);
        completionUri = new Uri(new Uri(EnsureTrailingSlash(baseUri), UriKind.Absolute), "chat/completions");
        this.timeout = timeout ?? TimeSpan.FromSeconds(90);
        if (this.timeout <= TimeSpan.Zero || this.timeout > TimeSpan.FromMinutes(5))
            throw new ArgumentOutOfRangeException(nameof(timeout), "AI request timeout must be between 1 second and 5 minutes.");
        http = new HttpClient(handler, disposeHandler: true) { Timeout = Timeout.InfiniteTimeSpan };
    }

    public static Uri ValidateEndpoint(string endpoint, bool allowRemote)
    {
        if (!Uri.TryCreate(endpoint?.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
            throw new InvalidDataException("Enter an OpenAI-compatible HTTP(S) endpoint without credentials, query strings or fragments.");

        if (IsLoopback(uri)) return uri;
        if (!allowRemote) throw new InvalidOperationException("This endpoint is not on this PC. Enable remote AI consent in Settings before sending review data.");
        if (uri.Scheme != Uri.UriSchemeHttps) throw new InvalidOperationException("Remote AI endpoints must use HTTPS.");
        return uri;
    }

    static bool IsLoopback(Uri uri) => uri.IsLoopback || uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase);
    static string EnsureTrailingSlash(Uri uri) => uri.AbsoluteUri.EndsWith('/') ? uri.AbsoluteUri : uri.AbsoluteUri + "/";

    static HttpMessageHandler CreateHandler(string endpoint, bool allowRemote)
    {
        var uri = ValidateEndpoint(endpoint, allowRemote);
        var local = IsLoopback(uri);
        return new HttpClientHandler { AllowAutoRedirect = false, UseProxy = !local };
    }

    public async Task<string> CompleteAsync(string model, string systemPrompt, string userContent, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(model)) throw new InvalidOperationException("Enter an AI model name in Settings.");
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        try
        {
            using var response = await http.PostAsJsonAsync(completionUri, new
            {
                model,
                messages = new[] { new { role = "system", content = systemPrompt }, new { role = "user", content = userContent } }
            }, timeoutSource.Token).ConfigureAwait(false);
            var body = await ReadLimitedAsync(response.Content, MaxResponseBytes, timeoutSource.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var detail = body.Length == 0 ? response.ReasonPhrase ?? "No response body." : System.Text.Encoding.UTF8.GetString(body);
                if ((int)response.StatusCode is >= 300 and < 400)
                    throw new InvalidOperationException("AI endpoint redirected the request. Redirects are blocked to protect review data.");
                throw new InvalidOperationException($"AI endpoint returned HTTP {(int)response.StatusCode}: {Trim(detail, 500)}");
            }

            using var document = JsonDocument.Parse(body);
            if (!document.RootElement.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0 ||
                !choices[0].TryGetProperty("message", out var message) || !message.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.String)
                throw new InvalidDataException("AI response did not contain choices[0].message.content.");
            var answer = content.GetString()?.Trim();
            if (string.IsNullOrWhiteSpace(answer)) throw new InvalidDataException("AI model returned an empty response.");
            return answer;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (OperationCanceledException ex)
        {
            throw new TimeoutException($"AI request exceeded {timeout.TotalSeconds:0} seconds. Check the model server, then retry.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new InvalidOperationException("Could not connect to the configured AI endpoint. Start the server and verify the endpoint in Settings. " + ex.Message, ex);
        }
    }

    static async Task<byte[]> ReadLimitedAsync(HttpContent content, int maxBytes, CancellationToken ct)
    {
        if (content.Headers.ContentLength > maxBytes) throw new InvalidDataException("AI response exceeded the 4 MB safety limit.");
        await using var input = await content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var output = new MemoryStream();
        var buffer = new byte[16 * 1024];
        int read;
        while ((read = await input.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
        {
            if (output.Length + read > maxBytes) throw new InvalidDataException("AI response exceeded the 4 MB safety limit.");
            output.Write(buffer, 0, read);
        }
        return output.ToArray();
    }

    static string Trim(string value, int max) => value.Length <= max ? value : value[..max] + "…";
    public void Dispose() => http.Dispose();
}
