using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace VineReviewStudio;

internal sealed class SmartMatchWindow : Window
{
    readonly PhotoLibrary library;
    readonly Order[] orders;
    readonly SmartMatchOptions configured;
    readonly ListBox results = new() { SelectionMode = SelectionMode.Extended };
    readonly ListBox candidates = new() { MaxHeight = 230 };
    readonly ListBox catalog = new() { MaxHeight = 230 };
    readonly TextBox productSearch = new();
    readonly TextBlock chosenProduct = new() { TextWrapping = TextWrapping.Wrap };
    readonly TextBlock evidence = new() { TextWrapping = TextWrapping.Wrap };
    readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap };
    readonly TextBlock noMatch = new() { TextWrapping = TextWrapping.Wrap };
    readonly TextBlock engineInfo = new() { TextWrapping = TextWrapping.Wrap };
    readonly Image photo = new() { Width = 230, Height = 180, Stretch = Stretch.Uniform };
    readonly Image productImage = new() { Width = 230, Height = 180, Stretch = Stretch.Uniform };
    readonly ItemsControl groupGallery = new();
    readonly CheckBox original = new() { Content = "Show original photo" };
    readonly Slider zoom = new() { Minimum = 1, Maximum = 3, Value = 1, Width = 120 };
    readonly Slider groupWindow = new() { Minimum = 2, Maximum = 120, Value = 10, Width = 120 };
    readonly ProgressBar progress = new() { Minimum = 0, Maximum = 1, Height = 8 };
    readonly CheckBox useVision = new() { Content = "Use local Ollama vision" };
    readonly CheckBox useOcr = new() { Content = "Use Tesseract OCR" };
    readonly CheckBox useDirectMl = new() { Content = "Use DirectML for ONNX" };
    readonly CheckBox benchmark = new() { Content = "Benchmark assigned photos (read-only)" };
    readonly Button run = new() { Content = "Analyze unassigned photos" };
    readonly Button cancel = new() { Content = "Cancel", IsEnabled = false };
    readonly Button approve = new() { Content = "Assign selected photos", IsEnabled = false };
    readonly Button skip = new() { Content = "Skip selected", IsEnabled = false };
    readonly Button group = new() { Content = "Select nearby captures" };
    readonly Button export = new() { Content = "Export benchmark report", IsEnabled = false };
    CancellationTokenSource? running;
    SmartMatcher.Match? activeMatch;
    Order? selectedProduct;
    readonly Dictionary<string, Guid> chosenByPhoto = new(StringComparer.OrdinalIgnoreCase);
    BenchmarkReport? latestBenchmark;

    internal sealed record BenchmarkReport(int DatasetSize, int Top1Hits, int Top5Hits, int Covered, double Coverage,
        double ElapsedMilliseconds, double AverageMillisecondsPerPhoto, string Engine, string Model,
        string OperatingSystem, string Architecture, int LogicalProcessors, DateTimeOffset MeasuredAtUtc);

    sealed record Row(SmartMatcher.Match Match)
    {
        public string Hash => Match.Photo.Hash;
        public string Label => Match.Photo.Name +
            (Match.Captured is { } capture ? " · " + capture.ToString("g") : " · capture time unavailable") +
            (Match.Candidates.FirstOrDefault() is { } candidate ? " — " + candidate.Product.Title : " — No confident suggestion");
        public string PreviewPath { get; set; } = "";
    }

    sealed record Choice(Order Order, string Label)
    {
        public ImageSource? Thumbnail => new LocalImageConverter().Convert(Order.ThumbnailPath, typeof(ImageSource), null!, System.Globalization.CultureInfo.InvariantCulture) as ImageSource;
    }

    public SmartMatchWindow(PhotoLibrary library, Order[] orders, string visionModel = "qwen2.5vl:7b", bool visionEnabled = false)
        : this(library, orders, new SmartMatchOptions(visionEnabled, visionModel, "", "eng", "", false)) { }

    public SmartMatchWindow(PhotoLibrary library, Order[] orders, SmartMatchOptions options)
    {
        this.library = library;
        this.orders = orders;
        configured = options;
        Title = "Smart photo matching";
        Width = 1420; Height = 920; MinWidth = 900; MinHeight = 620;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        useVision.IsChecked = options.VisionEnabled;
        useVision.IsEnabled = !string.IsNullOrWhiteSpace(options.VisionModel);
        useOcr.IsChecked = !string.IsNullOrWhiteSpace(options.OcrPath);
        useOcr.IsEnabled = !string.IsNullOrWhiteSpace(options.OcrPath);
        useDirectMl.IsChecked = options.UseDirectMl;
        useDirectMl.IsEnabled = !string.IsNullOrWhiteSpace(options.OnnxPath);
        engineInfo.Text = "Configured: " + (string.IsNullOrWhiteSpace(options.OnnxPath) ? "CPU visual features" : "ONNX encoder") +
            (string.IsNullOrWhiteSpace(options.OnnxPath) ? "" : options.UseDirectMl ? " with DirectML" : " on CPU") +
            (string.IsNullOrWhiteSpace(options.VisionModel) ? "" : " · Ollama " + options.VisionModel) +
            (string.IsNullOrWhiteSpace(options.OcrPath) ? "" : " · Tesseract " + options.OcrLanguage);

        var root = new Grid { Margin = new Thickness(16) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var settings = new WrapPanel();
        foreach (var item in new UIElement[] { useVision, useOcr, useDirectMl, benchmark, export, engineInfo })
        {
            if (item is FrameworkElement element) element.Margin = new Thickness(6);
            settings.Children.Add(item);
        }
        var expander = new Expander { Header = "Matching engines and benchmark", Content = settings, IsExpanded = false, Margin = new Thickness(0, 0, 0, 8) };
        Grid.SetRow(expander, 0); root.Children.Add(expander);

        var toolbar = new WrapPanel();
        foreach (var button in new[] { run, cancel, approve, skip, group })
        {
            button.Margin = new Thickness(3); button.Padding = new Thickness(11, 7, 11, 7); toolbar.Children.Add(button);
        }
        toolbar.Children.Add(new TextBlock { Text = "Group window (min)", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 3, 0) });
        toolbar.Children.Add(groupWindow);
        Grid.SetRow(toolbar, 1); root.Children.Add(toolbar);

        var split = new Grid();
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star), MinWidth = 240 });
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(7) });
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 300 });
        results.ItemTemplate = RowTemplate();
        ScrollViewer.SetHorizontalScrollBarVisibility(results, ScrollBarVisibility.Disabled);
        Grid.SetColumn(results, 0); split.Children.Add(results);
        var splitter = new GridSplitter { Width = 7, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, Background = new SolidColorBrush(Color.FromRgb(125, 140, 162)), ShowsPreview = false };
        Grid.SetColumn(splitter, 1); split.Children.Add(splitter);
        var detailsPanel = CreateDetailsPanel();
        Grid.SetColumn(detailsPanel, 2); split.Children.Add(detailsPanel);
        Grid.SetRow(split, 2); root.Children.Add(split);

        progress.Margin = new Thickness(0, 8, 0, 4);
        Grid.SetRow(progress, 3); root.Children.Add(progress);
        status.Margin = new Thickness(0, 4, 0, 0);
        Grid.SetRow(status, 4); root.Children.Add(status);
        Content = root;

        results.SelectionChanged += (_, _) => SelectRow();
        candidates.SelectionChanged += (_, _) =>
        {
            if (candidates.SelectedItem is Choice choice) ChooseProduct(choice.Order);
        };
        catalog.SelectionChanged += (_, _) =>
        {
            if (catalog.SelectedItem is Choice choice) ChooseProduct(choice.Order);
        };
        productSearch.TextChanged += (_, _) => FilterCatalog();
        benchmark.Checked += (_, _) => UpdateCommands();
        benchmark.Unchecked += (_, _) => UpdateCommands();
        original.Checked += (_, _) => RefreshPhotoPreview();
        original.Unchecked += (_, _) => RefreshPhotoPreview();
        zoom.ValueChanged += (_, _) => ApplyZoom();
        results.PreviewKeyDown += OnResultKeyDown;
        run.Click += async (_, _) => await RunAnalysis();
        cancel.Click += (_, _) => running?.Cancel();
        approve.Click += (_, _) => AssignSelected();
        skip.Click += (_, _) => SkipSelected();
        group.Click += (_, _) => SelectNearby();
        export.Click += (_, _) => ExportBenchmark();
        Closing += (_, e) => { if (running is null) return; running.Cancel(); e.Cancel = true; status.Text = "Cancelling analysis. Close again when it finishes."; };
        FilterCatalog();
        UpdateCommands();
    }

    UIElement CreateDetailsPanel()
    {
        var panel = new DockPanel { Margin = new Thickness(12, 0, 0, 0) };
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        var content = new StackPanel();
        scroll.Content = content;
        panel.Children.Add(scroll);

        content.Children.Add(new TextBlock { Text = "Review this photo and product", FontSize = 20, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
        var toolbar = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        toolbar.Children.Add(original);
        toolbar.Children.Add(new TextBlock { Text = "Zoom", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 2, 0) });
        toolbar.Children.Add(zoom);
        content.Children.Add(toolbar);
        var preview = new Grid();
        preview.ColumnDefinitions.Add(new ColumnDefinition()); preview.ColumnDefinitions.Add(new ColumnDefinition());
        var your = new StackPanel { Margin = new Thickness(0, 0, 6, 8) };
        your.Children.Add(new TextBlock { Text = "Your photo" });
        your.Children.Add(new ScrollViewer { Content = photo, Height = 200, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var product = new StackPanel { Margin = new Thickness(6, 0, 0, 8) };
        product.Children.Add(new TextBlock { Text = "Amazon reference" });
        product.Children.Add(new ScrollViewer { Content = productImage, Height = 200, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Grid.SetColumn(product, 1); preview.Children.Add(your); preview.Children.Add(product); content.Children.Add(preview);

        chosenProduct.FontWeight = FontWeights.SemiBold;
        content.Children.Add(chosenProduct);
        evidence.Margin = new Thickness(0, 5, 0, 12); content.Children.Add(evidence);
        noMatch.FontWeight = FontWeights.SemiBold; noMatch.Margin = new Thickness(0, 0, 0, 6); content.Children.Add(noMatch);
        content.Children.Add(new TextBlock { Text = "Top ranked alternatives", FontWeight = FontWeights.SemiBold });
        candidates.ItemTemplate = ChoiceTemplate();
        ScrollViewer.SetHorizontalScrollBarVisibility(candidates, ScrollBarVisibility.Disabled);
        content.Children.Add(candidates);
        content.Children.Add(new TextBlock { Text = "Search all products", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 4) });
        productSearch.Margin = new Thickness(0, 0, 0, 4); productSearch.ToolTip = "Search product title or ASIN"; content.Children.Add(productSearch);
        catalog.ItemTemplate = ChoiceTemplate();
        ScrollViewer.SetHorizontalScrollBarVisibility(catalog, ScrollBarVisibility.Disabled);
        content.Children.Add(catalog);
        content.Children.Add(new TextBlock { Text = "Selected photo group — inspect each before bulk assignment", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 4) });
        var horizontal = new FrameworkElementFactory(typeof(WrapPanel));
        groupGallery.ItemsPanel = new ItemsPanelTemplate(horizontal);
        groupGallery.ItemTemplate = GalleryTemplate();
        groupGallery.Height = 120;
        var galleryScroll = new ScrollViewer { Content = groupGallery, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
        content.Children.Add(galleryScroll);
        return panel;
    }

    static DataTemplate RowTemplate()
    {
        var template = new DataTemplate();
        var text = new FrameworkElementFactory(typeof(TextBlock));
        text.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        text.SetValue(TextBlock.MarginProperty, new Thickness(7, 9, 7, 9));
        text.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(Row.Label)));
        template.VisualTree = text;
        return template;
    }

    static DataTemplate ChoiceTemplate()
    {
        var template = new DataTemplate();
        var panel = new FrameworkElementFactory(typeof(DockPanel));
        var image = new FrameworkElementFactory(typeof(Image));
        image.SetValue(Image.WidthProperty, 54.0); image.SetValue(Image.HeightProperty, 54.0);
        image.SetValue(Image.MarginProperty, new Thickness(4)); image.SetValue(Image.StretchProperty, Stretch.Uniform);
        image.SetBinding(Image.SourceProperty, new System.Windows.Data.Binding(nameof(Choice.Thumbnail)));
        panel.AppendChild(image);
        var label = new FrameworkElementFactory(typeof(TextBlock));
        label.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        label.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
        label.SetValue(TextBlock.MarginProperty, new Thickness(6));
        label.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(Choice.Label)));
        panel.AppendChild(label);
        template.VisualTree = panel;
        return template;
    }

    static DataTemplate GalleryTemplate()
    {
        var template = new DataTemplate();
        var stack = new FrameworkElementFactory(typeof(StackPanel));
        stack.SetValue(StackPanel.WidthProperty, 100.0); stack.SetValue(StackPanel.MarginProperty, new Thickness(4));
        var image = new FrameworkElementFactory(typeof(Image));
        image.SetValue(Image.WidthProperty, 92.0); image.SetValue(Image.HeightProperty, 72.0); image.SetValue(Image.StretchProperty, Stretch.Uniform);
        image.SetBinding(Image.SourceProperty, new System.Windows.Data.Binding(nameof(Row.PreviewPath)) { Converter = new LocalImageConverter() });
        stack.AppendChild(image);
        var text = new FrameworkElementFactory(typeof(TextBlock)); text.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        text.SetValue(TextBlock.MaxHeightProperty, 34.0); text.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(Row.Label)));
        stack.AppendChild(text); template.VisualTree = stack; return template;
    }

    async Task RunAnalysis()
    {
        if (running is not null) return;
        var preserveHash = (results.SelectedItem as Row)?.Hash;
        var preserveOrder = selectedProduct?.Id;
        var useVisionEngine = useVision.IsChecked == true;
        var useOcrEngine = useOcr.IsChecked == true;
        var useGpu = useDirectMl.IsChecked == true;
        var readOnly = benchmark.IsChecked == true;
        var options = configured with
        {
            VisionEnabled = useVisionEngine,
            OcrPath = useOcrEngine ? configured.OcrPath : "",
            UseDirectMl = useGpu
        };
        if (useVisionEngine && string.IsNullOrWhiteSpace(options.VisionModel)) { status.Text = "Choose a vision model in Settings first."; return; }
        if (useOcrEngine && string.IsNullOrWhiteSpace(options.OcrPath)) { status.Text = "Choose a Tesseract executable in Settings first."; return; }
        if (useGpu && string.IsNullOrWhiteSpace(options.OnnxPath)) { status.Text = "Choose an ONNX model in Settings first."; return; }

        using var source = new CancellationTokenSource();
        running = source;
        latestBenchmark = null; export.IsEnabled = false;
        run.IsEnabled = approve.IsEnabled = skip.IsEnabled = group.IsEnabled = false;
        cancel.IsEnabled = true; run.Content = "Resume analysis";
        var assignmentCounts = library.AssignmentCounts();
        progress.Value = 0; progress.Maximum = Math.Max(1, library.Photos().Count(p => assignmentCounts.GetValueOrDefault(p.Hash) == 0));
        var timer = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var progressSink = new Progress<string>(message =>
            {
                status.Text = message;
                var parts = message.Split(' ');
                if (parts.Length >= 3 && int.TryParse(parts[1].Split('/')[0], out var done) && int.TryParse(parts[1].Split('/').Last(), out var total))
                { progress.Maximum = Math.Max(1, total); progress.Value = done; }
            });
            var matches = await Task.Run(() => SmartMatcher.Run(library, orders, progressSink, source.Token, options, readOnly), source.Token);
            timer.Stop();
            results.ItemsSource = matches.Select(match => new Row(match) { PreviewPath = library.Materialize(match.Photo) }).ToList();
            if (!string.IsNullOrWhiteSpace(preserveHash)) results.SelectedItem = results.Items.Cast<Row>().FirstOrDefault(row => row.Hash == preserveHash);
            if (results.SelectedItem is null && results.Items.Count > 0) results.SelectedIndex = 0;
            if (readOnly)
            {
                latestBenchmark = BuildBenchmark(matches, timer.Elapsed.TotalMilliseconds, options);
                export.IsEnabled = true;
                status.Text = $"Read-only benchmark · {latestBenchmark.DatasetSize} assigned photos · top 1 {latestBenchmark.Top1Hits}, top 5 {latestBenchmark.Top5Hits}, coverage {latestBenchmark.Coverage:P1} · {latestBenchmark.ElapsedMilliseconds:0} ms · {latestBenchmark.Engine}";
            }
            else status.Text = $"{matches.Count} photos analyzed. Review each photo, choose a product, and confirm assignment explicitly.";
            if (preserveOrder is { } productId) RestoreProductSelection(productId);
        }
        catch (OperationCanceledException) { status.Text = "Analysis cancelled. Cached features are retained; run again to resume."; }
        catch (Exception ex) { status.Text = ex.Message; }
        finally
        {
            running = null; cancel.IsEnabled = false;
            run.Content = "Analyze / resume"; run.IsEnabled = true;
            SelectRow(); UpdateCommands();
        }
    }

    BenchmarkReport BuildBenchmark(List<SmartMatcher.Match> matches, double elapsed, SmartMatchOptions options)
    {
        var truths = orders.SelectMany(order => library.ForOrder(order).Select(photo => (photo.Hash, order.Id))).ToLookup(x => x.Hash, x => x.Id, StringComparer.OrdinalIgnoreCase);
        var top1 = matches.Count(match => match.Candidates.Take(1).Any(candidate => truths[match.Photo.Hash].Contains(candidate.Product.Id)));
        var top5 = matches.Count(match => match.Candidates.Take(5).Any(candidate => truths[match.Photo.Hash].Contains(candidate.Product.Id)));
        var covered = matches.Count(match => match.Candidates.Length > 0);
        var engine = !string.IsNullOrWhiteSpace(options.OnnxPath) ? (options.UseDirectMl ? "ONNX Runtime DirectML" : "ONNX Runtime CPU") : "Color / spatial / gradient heuristic";
        if (options.VisionEnabled) engine += " + Ollama vision";
        if (!string.IsNullOrWhiteSpace(options.OcrPath)) engine += " + Tesseract OCR";
        var model = string.Join(", ", new[] { options.VisionEnabled ? options.VisionModel : "", string.IsNullOrWhiteSpace(options.OnnxPath) ? "" : "ONNX model configured" }.Where(x => x.Length > 0));
        return new BenchmarkReport(matches.Count, top1, top5, covered, matches.Count == 0 ? 0 : (double)covered / matches.Count,
            elapsed, matches.Count == 0 ? 0 : elapsed / matches.Count, engine, model,
            RuntimeInformation.OSDescription, RuntimeInformation.ProcessArchitecture.ToString(), Environment.ProcessorCount, DateTimeOffset.UtcNow);
    }

    void ExportBenchmark()
    {
        if (latestBenchmark is null) return;
        var dialog = new Microsoft.Win32.SaveFileDialog { Filter = "JSON benchmark report|*.json", FileName = "vine-match-benchmark.json" };
        if (dialog.ShowDialog(this) != true) return;
        try { File.WriteAllText(dialog.FileName, JsonSerializer.Serialize(latestBenchmark, new JsonSerializerOptions { WriteIndented = true })); status.Text = "Benchmark report saved."; }
        catch (Exception ex) { status.Text = "Could not save benchmark report: " + ex.Message; }
    }

    void RestoreProductSelection(Guid id)
    {
        var product = orders.FirstOrDefault(order => order.Id == id);
        if (product is null) return;
        productSearch.Clear();
        catalog.SelectedItem = catalog.Items.Cast<Choice>().FirstOrDefault(choice => choice.Order.Id == id);
        if (catalog.SelectedItem is null && candidates.Items.Cast<Choice>().FirstOrDefault(choice => choice.Order.Id == id) is { } candidate)
            candidates.SelectedItem = candidate;
    }

    void SelectRow()
    {
        var selectedRows = results.SelectedItems.Cast<Row>().ToArray();
        foreach (var selectedRow in selectedRows) selectedRow.PreviewPath = library.Materialize(selectedRow.Match.Photo);
        groupGallery.ItemsSource = selectedRows.ToArray();
        skip.IsEnabled = selectedRows.Length > 0 && running is null && benchmark.IsChecked != true;
        if (results.SelectedItem is not Row row)
        {
            activeMatch = null; photo.Source = null; candidates.ItemsSource = null;
            chosenProduct.Text = "Choose a photo, then review its evidence."; evidence.Text = ""; noMatch.Text = "";
            UpdateCommands(); return;
        }

        activeMatch = row.Match;
        selectedProduct = null;
        catalog.SelectedItem = null;
        productImage.Source = null;
        RefreshPhotoPreview();
        var alternatives = row.Match.Candidates.Take(5).Select((candidate, index) => new Choice(candidate.Product,
            $"{index + 1}. {candidate.Product.Title} · {candidate.Product.Asin} · order date {candidate.Product.OrderDate}" )).ToArray();
        candidates.SelectedItem = null;
        candidates.ItemsSource = alternatives;
        noMatch.Text = row.Match.SuggestedOrderId is null
            ? "No confident match. Review ranked alternatives or search the full product library."
            : "Rankings are suggestions. Verify the product and each photo before assignment.";
        evidence.Text = row.Match.Evidence + "\nEngine: " + row.Match.Engine +
            (string.IsNullOrWhiteSpace(row.Match.Error) ? "" : "\nAnalysis issue: " + row.Match.Error);
        if (chosenByPhoto.TryGetValue(row.Hash, out var chosenId))
        {
            if (candidates.Items.Cast<Choice>().FirstOrDefault(choice => choice.Order.Id == chosenId) is { } chosen)
                candidates.SelectedItem = chosen;
            else if (catalog.Items.Cast<Choice>().FirstOrDefault(choice => choice.Order.Id == chosenId) is { } manual)
                catalog.SelectedItem = manual;
        }
        else if (row.Match.SuggestedOrderId is { } recommended && candidates.Items.Cast<Choice>().FirstOrDefault(choice => choice.Order.Id == recommended) is { } first)
            candidates.SelectedItem = first;
        UpdateCommands();
    }

    void RefreshPhotoPreview()
    {
        if (activeMatch is null) { photo.Source = null; return; }
        try
        {
            var bytes = library.Bytes(activeMatch.Photo.Hash, original.IsChecked == true);
            photo.Source = Load(bytes);
        }
        catch (Exception ex) { photo.Source = null; status.Text = "Photo preview unavailable: " + ex.Message; }
        ApplyZoom();
    }

    void ChooseProduct(Order order)
    {
        selectedProduct = order;
        if (activeMatch is not null) chosenByPhoto[activeMatch.Photo.Hash] = order.Id;
        chosenProduct.Text = order.Title + " · " + order.Asin + " · order date " + (string.IsNullOrWhiteSpace(order.OrderDate) ? "unknown" : order.OrderDate);
        productImage.Source = Load(order.ThumbnailPath);
        UpdateCommands();
    }

    void FilterCatalog()
    {
        var query = productSearch.Text.Trim();
        var filtered = orders.Where(order => order.Title.Contains(query, StringComparison.OrdinalIgnoreCase) || order.Asin.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
        var previous = selectedProduct?.Id;
        catalog.ItemsSource = filtered.Select(order => new Choice(order, order.Title + " · " + order.Asin + " · order date " + (string.IsNullOrWhiteSpace(order.OrderDate) ? "unknown" : order.OrderDate))).ToArray();
        if (previous is { } id) catalog.SelectedItem = catalog.Items.Cast<Choice>().FirstOrDefault(choice => choice.Order.Id == id);
    }

    void UpdateCommands()
    {
        var hasRows = results.SelectedItems.Count > 0;
        approve.IsEnabled = running is null && benchmark.IsChecked != true && hasRows && selectedProduct is not null;
        group.IsEnabled = running is null && benchmark.IsChecked != true && results.SelectedItem is Row;
        skip.IsEnabled = running is null && benchmark.IsChecked != true && hasRows;
    }

    void AssignSelected()
    {
        if (benchmark.IsChecked == true || running is not null || selectedProduct is null) return;
        var selected = results.SelectedItems.Cast<Row>().ToArray();
        if (selected.Length == 0 && results.SelectedItem is Row single) selected = new[] { single };
        if (selected.Length == 0) { status.Text = "Select one or more photos to assign."; return; }
        if (MessageBox.Show(this, $"Assign {selected.Length} selected photo(s) to {selectedProduct.Title}? Photos already assigned to a product will be skipped.", "Confirm photo assignment", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            var result = library.AssignUnassigned(selected.Select(row => row.Match.Photo), selectedProduct);
            var hashes = selected.Select(row => row.Hash).ToHashSet(StringComparer.OrdinalIgnoreCase);
            results.ItemsSource = results.Items.Cast<Row>().Where(row => !hashes.Contains(row.Hash)).ToArray();
            status.Text = $"Assigned {result.Assigned}; skipped {result.AlreadyAssigned} previously assigned; {result.MissingPhotos} missing photo record(s).";
        }
        catch (Exception ex) { status.Text = "Assignment was not completed: " + ex.Message; }
        SelectRow(); UpdateCommands();
    }

    void SkipSelected()
    {
        if (benchmark.IsChecked == true || running is not null) return;
        var hashes = results.SelectedItems.Cast<Row>().Select(row => row.Hash).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (hashes.Count == 0 && results.SelectedItem is Row row) hashes.Add(row.Hash);
        var remaining = results.Items.Cast<Row>().Where(item => !hashes.Contains(item.Hash)).ToArray();
        results.ItemsSource = remaining;
        status.Text = $"Skipped {hashes.Count} photo(s) for this review run. Nothing was assigned.";
        SelectRow();
    }

    void SelectNearby()
    {
        if (running is not null || results.SelectedItem is not Row anchor) return;
        var nearby = SmartScoring.GroupNearby(results.Items.Cast<Row>().Select(row => row.Match), anchor.Match, (int)Math.Round(groupWindow.Value));
        if (nearby.Length == 0) { status.Text = "No nearby, visually coherent captures with a distinct shared suggestion were found. Unknown capture dates are left out."; return; }
        var hashes = nearby.Select(match => match.Photo.Hash).ToHashSet(StringComparer.OrdinalIgnoreCase);
        results.SelectedItems.Clear();
        foreach (var item in results.Items.Cast<Row>().Where(row => hashes.Contains(row.Hash))) results.SelectedItems.Add(item);
        status.Text = $"Selected {nearby.Length} nearby, visually coherent captures with the same distinct suggestion. Inspect before assigning.";
    }

    void OnResultKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Delete or Key.Back) { SkipSelected(); e.Handled = true; }
        else if (e.Key == Key.Enter && Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) { AssignSelected(); e.Handled = true; }
        else if (e.Key == Key.Escape && running is not null) { running.Cancel(); e.Handled = true; }
    }

    void ApplyZoom()
    {
        photo.Width = productImage.Width = 230 * zoom.Value;
        photo.Height = productImage.Height = 180 * zoom.Value;
    }

    static BitmapImage? Load(string path)
    {
        try { if (!File.Exists(path)) return null; var image = new BitmapImage(); image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad; image.DecodePixelWidth = 720; image.UriSource = new Uri(path); image.EndInit(); image.Freeze(); return image; }
        catch { return null; }
    }

    static BitmapImage Load(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        var image = new BitmapImage(); image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad; image.StreamSource = stream; image.DecodePixelWidth = 1000; image.EndInit(); image.Freeze(); return image;
    }
}
