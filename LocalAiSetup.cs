using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace VineReviewStudio;

internal sealed class LocalAiSetup : Window
{
    readonly TextBox endpoint = new() { Text = "http://127.0.0.1:11434/v1/" };
    readonly ComboBox textModel = new() { IsEditable = true };
    readonly ComboBox visionModel = new() { IsEditable = true };
    readonly CheckBox enableText = new() { Content = "Enable text summaries and review drafts" };
    readonly CheckBox allowRemoteCheckBox = new() { Content = "Allow sending listing and review text to a configured remote HTTPS endpoint" };
    readonly CheckBox enableVision = new() { Content = "Enable local Ollama vision matching by default" };
    readonly TextBox ocrExecutable = new();
    readonly TextBox ocrLanguage = new() { Text = "eng" };
    readonly TextBox onnxPath = new();
    readonly CheckBox directMlCheckBox = new() { Content = "Use DirectML GPU with the selected ONNX model" };
    readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap };
    readonly Button detect = new() { Content = "Detect local Ollama models" };
    readonly Button test = new() { Content = "Test enabled AI inference" };
    readonly Button cancel = new() { Content = "Cancel test", IsEnabled = false };
    readonly Button save = new() { Content = "Save AI settings" };
    CancellationTokenSource? active;
    bool busy;

    public string Endpoint => endpoint.Text.Trim();
    public string TextModel => textModel.Text.Trim();
    public string VisionModel => visionModel.Text.Trim();
    public bool TextEnabled => enableText.IsChecked == true;
    public bool VisionEnabled => enableVision.IsChecked == true;
    public bool AllowRemote => allowRemoteCheckBox.IsChecked == true;
    public string OcrExecutable => ocrExecutable.Text.Trim();
    public string OcrLanguage => ocrLanguage.Text.Trim();
    public string OnnxPath => onnxPath.Text.Trim();
    public bool UseDirectMl => directMlCheckBox.IsChecked == true;

    public LocalAiSetup(string textModel, string visionModel, bool visionEnabled)
        : this("http://127.0.0.1:11434/v1/", textModel, visionModel, true, visionEnabled, false, "", "eng", "", false) { }

    public LocalAiSetup(string endpointValue, string textModelValue, string visionModelValue, bool textEnabledValue, bool visionEnabledValue,
        bool allowRemoteValue, string ocrExecutableValue, string ocrLanguageValue, string onnxPathValue, bool directMlValue)
    {
        Title = "AI and matching settings";
        Width = 720; Height = 760; MinWidth = 500; MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        endpoint.Text = endpointValue;
        textModel.Text = textModelValue;
        visionModel.Text = visionModelValue;
        enableText.IsChecked = textEnabledValue;
        enableVision.IsChecked = visionEnabledValue;
        allowRemoteCheckBox.IsChecked = allowRemoteValue;
        this.ocrExecutable.Text = ocrExecutableValue;
        this.ocrLanguage.Text = string.IsNullOrWhiteSpace(ocrLanguageValue) ? "eng" : ocrLanguageValue;
        this.onnxPath.Text = onnxPathValue;
        directMlCheckBox.IsChecked = directMlValue;

        var panel = new StackPanel { Margin = new Thickness(20) };
        void Heading(string value) => panel.Children.Add(new TextBlock { Text = value, FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 16, 0, 6) });
        void Label(string value) => panel.Children.Add(new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 4) });
        void Add(string label, UIElement control) { Label(label); panel.Children.Add(control); }

        UIElement FilePath(TextBox box, string buttonText, string filter, string title)
        {
            var row = new DockPanel();
            var browse = new Button { Content = buttonText, Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(8, 4, 8, 4) };
            DockPanel.SetDock(browse, Dock.Right);
            browse.Click += (_, _) =>
            {
                var dialog = new OpenFileDialog { Filter = filter, Title = title, CheckFileExists = true };
                if (dialog.ShowDialog(this) == true) box.Text = dialog.FileName;
            };
            row.Children.Add(browse); row.Children.Add(box); return row;
        }

        Heading("Text models and endpoint");
        Label("Install Ollama from ollama.com/download/windows, then download models only after you choose to run these commands:");
        foreach (var command in new[] { "ollama pull llama3.2", "ollama pull qwen2.5vl:7b" })
        {
            var copy = new Button { Content = "Copy: " + command, Margin = new Thickness(0, 3, 0, 3) };
            copy.Click += (_, _) => Clipboard.SetText(command);
            panel.Children.Add(copy);
        }
        var download = new Button { Content = "Open Ollama download page" };
        download.Click += (_, _) => Process.Start(new ProcessStartInfo("https://ollama.com/download/windows") { UseShellExecute = true });
        panel.Children.Add(download);
        Add("OpenAI-compatible text endpoint", endpoint);
        Add("Text model", textModel);
        panel.Children.Add(enableText);
        panel.Children.Add(allowRemoteCheckBox);
        Label("Loopback HTTP requests bypass proxies and redirects. Remote requests require explicit consent and HTTPS.");

        Heading("Photo matching");
        panel.Children.Add(detect);
        Add("Local Ollama vision model", visionModel);
        panel.Children.Add(enableVision);
        Label("ONNX encoder models are user supplied. Accepted contract: one fixed-size float NCHW RGB image input and one pooled float embedding. SigLIP preprocessing is not supported. CPU runs without setup; DirectML requires a compatible Windows GPU and model.");
        Add("Tesseract executable (optional)", FilePath(ocrExecutable, "Browse…", "Tesseract executable|tesseract.exe|Executable|*.exe", "Choose tesseract.exe"));
        Add("Tesseract language code", ocrLanguage);
        Add("Standalone CLIP ONNX model path (optional)", FilePath(onnxPath, "Browse…", "ONNX model|*.onnx|All files|*.*", "Choose a trusted ONNX model"));
        panel.Children.Add(directMlCheckBox);

        Heading("Verify and save");
        var buttons = new WrapPanel();
        foreach (var button in new[] { test, cancel, save }) { button.Margin = new Thickness(3); button.Padding = new Thickness(10); buttons.Children.Add(button); }
        panel.Children.Add(buttons);
        panel.Children.Add(status);
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        detect.Click += async (_, _) => await Work(DetectModels);
        test.Click += async (_, _) => await Work(TestSelectedModels);
        cancel.Click += (_, _) => active?.Cancel();
        save.Click += (_, _) =>
        {
            try
            {
                if (TextEnabled && string.IsNullOrWhiteSpace(TextModel)) throw new InvalidOperationException("Enter a text model name.");
                if (VisionEnabled && string.IsNullOrWhiteSpace(VisionModel)) throw new InvalidOperationException("Enter a vision model name.");
                if (VisionEnabled) OllamaUri("api/tags");
                if (TextEnabled)
                {
                    if (Uri.TryCreate(Endpoint, UriKind.Absolute, out _)) AiClient.ValidateEndpoint(Endpoint, AllowRemote);
                    else throw new InvalidDataException("Enter an absolute HTTP(S) endpoint.");
                }
                if (!string.IsNullOrWhiteSpace(OcrExecutable) &&
                    (!File.Exists(OcrExecutable) || !Path.GetFileName(OcrExecutable).Equals("tesseract.exe", StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException("Choose an installed tesseract.exe.");
                if (!System.Text.RegularExpressions.Regex.IsMatch(OcrLanguage, "^[A-Za-z0-9_+.-]{1,32}$"))
                    throw new InvalidDataException("Use a valid Tesseract language code, such as eng or eng+fra.");
                if (directMlCheckBox.IsChecked == true && string.IsNullOrWhiteSpace(OnnxPath)) throw new InvalidOperationException("Choose an ONNX file before enabling DirectML.");
                if (!string.IsNullOrWhiteSpace(OnnxPath) && !File.Exists(OnnxPath)) throw new FileNotFoundException("The selected ONNX model file was not found.", OnnxPath);
                DialogResult = true;
            }
            catch (Exception ex) { status.Text = ex.Message; }
        };
        Closing += (_, e) =>
        {
            if (!busy) return;
            e.Cancel = true;
            active?.Cancel();
            status.Text = "Cancelling the AI check…";
        };
    }

    async Task Work(Func<CancellationToken, Task> action)
    {
        if (busy) return;
        busy = true;
        using var source = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        active = source;
        detect.IsEnabled = test.IsEnabled = save.IsEnabled = false;
        cancel.IsEnabled = true;
        status.Text = "Checking the selected service…";
        try { await action(source.Token); }
        catch (OperationCanceledException) when (source.IsCancellationRequested) { status.Text = "AI check cancelled."; }
        catch (HttpRequestException ex) { status.Text = "Could not reach Ollama or the configured endpoint. Start the server and check its address. " + ex.Message; }
        catch (Exception ex) { status.Text = "AI check failed: " + ex.Message; }
        finally
        {
            active = null;
            busy = false;
            detect.IsEnabled = test.IsEnabled = save.IsEnabled = true;
            cancel.IsEnabled = false;
        }
    }

    async Task DetectModels(CancellationToken ct)
    {
        using var http = LocalHttpClient();
        using var response = await http.GetAsync(OllamaUri("api/tags"), ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException($"Ollama model list returned HTTP {(int)response.StatusCode}: {body}");
        using var document = JsonDocument.Parse(body);
        if (!document.RootElement.TryGetProperty("models", out var models) || models.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("Ollama response did not include a models list.");
        var names = models.EnumerateArray().Select(m => m.TryGetProperty("name", out var name) ? name.GetString() : null)
            .Where(n => !string.IsNullOrWhiteSpace(n)).Cast<string>().ToArray();
        SetModels(textModel, names);
        SetModels(visionModel, names);
        status.Text = names.Length == 0 ? "Ollama is running, but no models are installed. Use a copied command to download one." : $"Found {names.Length} installed model(s). Model tags alone do not guarantee vision support.";
    }

    static void SetModels(ComboBox picker, string[] names)
    {
        var selected = picker.Text;
        picker.ItemsSource = names;
        picker.Text = names.Contains(selected, StringComparer.OrdinalIgnoreCase) ? selected : names.FirstOrDefault(n => n.StartsWith(selected + ":", StringComparison.OrdinalIgnoreCase)) ?? selected;
    }

    async Task TestSelectedModels(CancellationToken ct)
    {
        if (!TextEnabled && !VisionEnabled) throw new InvalidOperationException("Enable a model before testing it.");
        if (TextEnabled)
        {
            using var client = new AiClient(Endpoint, AllowRemote, TimeSpan.FromSeconds(90));
            var answer = await client.CompleteAsync(TextModel, "Reply with only the word OK.", "Reply with only the word OK.", ct);
            status.Text = "Text inference succeeded: " + answer;
        }
        if (VisionEnabled)
        {
            using var http = LocalHttpClient();
            using (var modelResponse = await http.PostAsJsonAsync(OllamaUri("api/show"), new { model = VisionModel }, ct))
            {
                var body = await modelResponse.Content.ReadAsStringAsync(ct);
                if (!modelResponse.IsSuccessStatusCode) throw new InvalidOperationException($"Vision model '{VisionModel}' is missing or unavailable: {body}");
                using var modelInfo = JsonDocument.Parse(body);
                if (!modelInfo.RootElement.TryGetProperty("capabilities", out var capabilities) ||
                    !capabilities.EnumerateArray().Any(c => c.GetString() == "vision"))
                    throw new InvalidOperationException($"Ollama model '{VisionModel}' does not report vision capability.");
            }

            var image = Convert.ToBase64String(CreateSyntheticPng());
            using var imageResponse = await http.PostAsJsonAsync(OllamaUri("api/chat"), new
            {
                model = VisionModel,
                messages = new[] { new { role = "user", content = "Describe this simple synthetic color test image in a few words.", images = new[] { image } } },
                stream = false,
                options = new { temperature = 0, num_predict = 40 }
            }, ct);
            var imageBody = await imageResponse.Content.ReadAsStringAsync(ct);
            if (!imageResponse.IsSuccessStatusCode) throw new InvalidOperationException($"Vision inference for '{VisionModel}' failed: {imageBody}");
            using var imageResult = JsonDocument.Parse(imageBody);
            if (!imageResult.RootElement.TryGetProperty("message", out var message) ||
                !message.TryGetProperty("content", out var content) || string.IsNullOrWhiteSpace(content.GetString()))
                throw new InvalidDataException("Vision model returned no image description.");
            status.Text += " | Synthetic-image inference succeeded.";
        }
    }

    static HttpClient LocalHttpClient() => new(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false })
    { Timeout = Timeout.InfiniteTimeSpan };

    static Uri OllamaUri(string path)
    {
        var uri = new Uri("http://127.0.0.1:11434/" + path);
        if (uri.Host != IPAddress.Loopback.ToString()) throw new InvalidDataException("Ollama tests are restricted to loopback.");
        return uri;
    }

    static byte[] CreateSyntheticPng()
    {
        const int width = 32, height = 24;
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++) for (var x = 0; x < width; x++)
        {
            var i = (y * width + x) * 4;
            pixels[i] = (byte)(x < width / 2 ? 30 : 220);
            pixels[i + 1] = (byte)(y < height / 2 ? 80 : 180);
            pixels[i + 2] = (byte)((x + y) % 2 == 0 ? 240 : 20);
            pixels[i + 3] = 255;
        }
        var bitmap = BitmapSource.Create(width, height, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null, pixels, width * 4);
        bitmap.Freeze();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }
}
