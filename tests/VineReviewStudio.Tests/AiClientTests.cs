using System.Net;
using System.Net.Http;
using System.IO;
using System.Text.Json;
using System.Text;
using Xunit;

namespace VineReviewStudio.Tests;

public sealed class AiClientTests
{
    [Fact]
    public void Existing_preferences_load_with_private_local_AI_defaults_and_new_fields_round_trip()
    {
        var old = JsonSerializer.Deserialize<MainWindow.Preferences>("{\"Dark\":false,\"Endpoint\":\"http://localhost:11434/v1/\",\"Model\":\"llama3.2\"}")!;
        Assert.True(old.TextAiEnabled ?? true);
        Assert.False(old.AllowRemoteAi ?? false);
        Assert.Equal("eng", old.OcrLanguage ?? "eng");

        var updated = old with { TextAiEnabled = true, AllowRemoteAi = true, OcrExecutable = "C:\\Tools\\tesseract.exe", OcrLanguage = "eng+fra", OnnxModelPath = "C:\\Models\\clip.onnx", UseDirectMl = true };
        var roundTrip = JsonSerializer.Deserialize<MainWindow.Preferences>(JsonSerializer.Serialize(updated))!;
        Assert.Equal(updated, roundTrip);
    }

    [Fact]
    public void Local_endpoints_are_allowed_without_remote_consent()
    {
        Assert.True(AiClient.ValidateEndpoint("http://127.0.0.1:11434/v1/", false).IsLoopback);
        Assert.True(AiClient.ValidateEndpoint("http://localhost:8080/v1", false).IsLoopback);
    }

    [Fact]
    public void Remote_endpoints_require_explicit_consent_and_https()
    {
        Assert.Throws<InvalidOperationException>(() => AiClient.ValidateEndpoint("https://ai.example.test/v1/", false));
        Assert.Throws<InvalidOperationException>(() => AiClient.ValidateEndpoint("http://ai.example.test/v1/", true));
        Assert.Equal("https", AiClient.ValidateEndpoint("https://ai.example.test/v1/", true).Scheme);
    }

    [Theory]
    [InlineData("http://user:password@localhost/v1/")]
    [InlineData("http://localhost/v1/?token=secret")]
    [InlineData("ftp://localhost/v1/")]
    public void Endpoint_rejects_credentials_queries_and_non_http_schemes(string endpoint)
    {
        Assert.Throws<InvalidDataException>(() => AiClient.ValidateEndpoint(endpoint, true));
    }

    [Fact]
    public async Task Complete_posts_compatible_chat_payload_and_returns_text()
    {
        string? requestPath = null;
        string? requestBody = null;
        using var ai = new AiClient("http://127.0.0.1:11434/v1/", false, TimeSpan.FromSeconds(1), new FakeHandler(async (request, ct) =>
        {
            requestPath = request.RequestUri!.AbsolutePath;
            requestBody = await request.Content!.ReadAsStringAsync(ct);
            return Json(HttpStatusCode.OK, "{\"choices\":[{\"message\":{\"content\":\"  synthetic summary  \"}}]}");
        }));

        var result = await ai.CompleteAsync("fixture-model", "system", "synthetic listing", CancellationToken.None);

        Assert.Equal("synthetic summary", result);
        Assert.Equal("/v1/chat/completions", requestPath);
        Assert.Contains("fixture-model", requestBody);
        Assert.Contains("synthetic listing", requestBody);
    }

    [Fact]
    public async Task Redirects_are_refused_to_prevent_data_leakage()
    {
        using var ai = new AiClient("http://127.0.0.1:11434/v1/", false, TimeSpan.FromSeconds(1), new FakeHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.TemporaryRedirect) { Headers = { Location = new Uri("https://remote.example.test/collect") } })));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => ai.CompleteAsync("fixture", "system", "data", CancellationToken.None));
        Assert.Contains("redirect", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Malformed_responses_are_reported_as_actionable_errors()
    {
        using var ai = new AiClient("http://127.0.0.1:11434/v1/", false, TimeSpan.FromSeconds(1), new FakeHandler((_, _) =>
            Task.FromResult(Json(HttpStatusCode.OK, "{\"choices\":[]}"))));

        var error = await Assert.ThrowsAsync<InvalidDataException>(() => ai.CompleteAsync("fixture", "system", "data", CancellationToken.None));
        Assert.Contains("choices[0]", error.Message);
    }

    [Fact]
    public async Task Request_timeout_and_user_cancellation_are_distinguished()
    {
        using var timed = new AiClient("http://127.0.0.1:11434/v1/", false, TimeSpan.FromMilliseconds(25), new FakeHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return Json(HttpStatusCode.OK, "{}");
        }));
        await Assert.ThrowsAsync<TimeoutException>(() => timed.CompleteAsync("fixture", "system", "data", CancellationToken.None));

        using var cancelled = new AiClient("http://127.0.0.1:11434/v1/", false, TimeSpan.FromSeconds(2), new FakeHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return Json(HttpStatusCode.OK, "{}");
        }));
        using var cancellation = new CancellationTokenSource(25);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled.CompleteAsync("fixture", "system", "data", cancellation.Token));
    }

    static HttpResponseMessage Json(HttpStatusCode code, string body) => new(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    sealed class FakeHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request, cancellationToken);
    }
}
