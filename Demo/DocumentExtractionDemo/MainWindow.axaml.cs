using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Microsoft.Extensions.DocumentExtraction;
using Microsoft.Extensions.Documents;
using DemoShared;
using Path = System.IO.Path;

namespace DocumentExtractionDemo;

public record SampleFile(string Title, string Kind, string Path);

public partial class MainWindow : Window
{
    static readonly string SamplesDir = Path.Combine(AppContext.BaseDirectory, "Samples");

    static readonly SampleFile[] Samples =
    [
        new("Faktur penjualan", "PDF teks · tabel item & total", Path.Combine(SamplesDir, "faktur-kopi-digital.pdf")),
        new("Laporan komunitas", "PDF teks · 2 halaman, judul, tabel", Path.Combine(SamplesDir, "laporan-komunitas.pdf")),
        new("Surat undangan (scan)", "PDF tanpa layer teks · butuh OCR", Path.Combine(SamplesDir, "surat-undangan-scan.pdf")),
        new("Foto struk belanja", "JPG · foto miring di atas meja", Path.Combine(SamplesDir, "foto-struk.jpg")),
        new("Screenshot jadwal", "PNG · tabel dalam gambar", Path.Combine(SamplesDir, "jadwal-sesi.png")),
    ];

    // Warna stabilo per jenis elemen (sama dengan App.axaml)
    static readonly Dictionary<string, Color> Marks = new()
    {
        ["heading"] = Color.Parse("#FF5FA2"), ["text"] = Color.Parse("#4CC9F0"), ["table"] = Color.Parse("#A6E05A"),
        ["image"] = Color.Parse("#FFB347"), ["furniture"] = Color.Parse("#8C9AAD"),
    };
    static readonly Dictionary<string, string> KindLabel = new()
    {
        ["heading"] = "judul", ["text"] = "teks", ["table"] = "tabel", ["image"] = "gambar", ["furniture"] = "header/footer",
    };

    string? _file;
    List<(Bitmap Image, double Width, double Height)> _pages = [];
    int _page;
    List<Item> _items = [];
    readonly Dictionary<Item, Polygon> _shapes = [];
    string _markdown = "";

    // Panel kode memakai warna stabilo yang sama dengan sorotan elemen
    readonly CodeView _code = new(new CodePalette(
        Background: Color.Parse("#141A22"), Header: Color.Parse("#1B222C"), Plain: Color.Parse("#E9EEF4"), Muted: Color.Parse("#5E6B7C"),
        Keyword: Color.Parse("#FF5FA2"), Type: Color.Parse("#4CC9F0"), Method: Color.Parse("#CFE8FF"),
        String: Color.Parse("#A6E05A"), Number: Color.Parse("#FFB347"), Comment: Color.Parse("#8C9AAD")),
        new FontFamily("avares://DocumentExtractionDemo/Assets/Fonts#IBM Plex Mono"), 11.5);

    public MainWindow()
    {
        InitializeComponent();
        CodeHost.Child = _code;
        foreach (var rb in new[] { ProvPdfPig, ProvVision, ProvAuto }) rb.IsCheckedChanged += (_, _) => RefreshCode();
        FileList.ItemsSource = Samples;
        FileList.SelectedIndex = 0;
        Opened += async (_, _) => await SnapshotIfRequestedAsync();
    }

    #region Memilih & menampilkan dokumen
    void OnFileChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (FileList.SelectedItem is SampleFile f) LoadFile(f.Path);
    }

    async void OnOpenFile(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Pilih PDF atau gambar",
            FileTypeFilter = [new FilePickerFileType("PDF & gambar") { Patterns = ["*.pdf", "*.png", "*.jpg", "*.jpeg"] }],
        });
        if (files.FirstOrDefault()?.TryGetLocalPath() is { } path) { FileList.SelectedItem = null; LoadFile(path); }
    }

    /// <summary>Render pratinjau: PDF per halaman (ukuran dalam point), gambar apa adanya (ukuran dalam piksel).</summary>
    void LoadFile(string path)
    {
        _file = path;
        _pages = [];
        if (Providers.MediaType(path) == "application/pdf")
        {
            var bytes = File.ReadAllBytes(path);
            var sizes = PDFtoImage.Conversion.GetPageSizes(bytes).ToList();
            for (int i = 0; i < sizes.Count; i++)
            {
                using var png = new MemoryStream();
                PDFtoImage.Conversion.SavePng(png, bytes, i, options: new(Dpi: 110));
                png.Position = 0;
                _pages.Add((new Bitmap(png), sizes[i].Width, sizes[i].Height));
            }
        }
        else
        {
            var bmp = new Bitmap(path);
            _pages.Add((bmp, bmp.PixelSize.Width, bmp.PixelSize.Height));
        }
        ClearResults();
        ShowPage(0);
        RefreshCode();
    }

    #region Tab Kode
    /// <summary>Contoh kode mengikuti provider dan file yang sedang dipilih.</summary>
    void RefreshCode()
    {
        if (_file is null) return;
        var provider = ProvVision.IsChecked == true ? CodeSamples.Provider.Vision
            : ProvAuto.IsChecked == true ? CodeSamples.Provider.Auto
            : CodeSamples.Provider.PdfPig;
        _code.Show(CodeSamples.For(provider, _file, Providers.MediaType(_file)), "Program.cs", CodeSamples.Title(provider));
    }
    #endregion

    void ShowPage(int index)
    {
        if (_pages.Count == 0) return;
        _page = Math.Clamp(index, 0, _pages.Count - 1);
        var (img, w, h) = _pages[_page];
        PageImage.Source = img;
        PageHost.Width = Overlay.Width = w;
        PageHost.Height = Overlay.Height = h;
        PageLabel.Text = $"{Path.GetFileName(_file)} · halaman {_page + 1} dari {_pages.Count}";
        PrevPage.IsEnabled = _page > 0;
        NextPage.IsEnabled = _page < _pages.Count - 1;
        DrawOverlay();
    }

    void OnPrevPage(object? sender, RoutedEventArgs e) => ShowPage(_page - 1);
    void OnNextPage(object? sender, RoutedEventArgs e) => ShowPage(_page + 1);
    #endregion

    #region Ekstraksi
    async void OnExtract(object? sender, RoutedEventArgs e)
    {
        if (_file is null) return;
        ExtractButton.IsEnabled = false;
        ClearResults();
        RouteText.Text = "Mengekstrak…";
        var scan = StartScanAnimation();
        try
        {
            // Pilih provider. Semuanya bertipe DocumentExtractionClient, jadi pemanggilannya sama.
            using DocumentExtractionClient client = ProvVision.IsChecked == true ? Providers.Vision()
                : ProvAuto.IsChecked == true ? Providers.Auto()
                : Providers.PdfPig();

            var sw = Stopwatch.StartNew();
            await using var stream = File.OpenRead(_file);
            ExtractionDocument document = await client.ExtractAsync(stream, Path.GetFileName(_file), Providers.MediaType(_file));
            sw.Stop();

            string route = client switch
            {
                ScannedPdfFallback auto => auto.LastRoute,
                _ when ProvVision.IsChecked == true => $"vision model ({Providers.ModelName})",
                _ => "PdfPig (lokal, tanpa OCR)",
            };
            ShowResults(document, $"{route} · {sw.ElapsedMilliseconds:N0} ms");
        }
        catch (Exception ex)
        {
            RouteText.Text = "Gagal: " + ex.Message;
        }
        finally
        {
            scan.Stop();
            ScanLine.IsVisible = false;
            ExtractButton.IsEnabled = true;
        }
    }

    DispatcherTimer StartScanAnimation()
    {
        ScanLine.IsVisible = true;
        double t = 0;
        var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) =>
        {
            t = (t + 0.012) % 1;
            ScanLine.Margin = new Thickness(0, PageHost.Height * t, 0, 0);
        });
        timer.Start();
        return timer;
    }
    #endregion

    #region Menampilkan hasil
    void ClearResults()
    {
        _items = [];
        _markdown = "";
        Outline.Children.Clear();
        TablesPanel.Children.Clear();
        FieldsPanel.Children.Clear();
        Stats.Children.Clear();
        MarkdownBox.Text = "";
        NoCoords.IsVisible = false;
        RouteText.Text = "Pilih provider, lalu tekan Ekstrak (Ctrl+Enter).";
        DrawOverlay();
    }

    void ShowResults(ExtractionDocument document, string route)
    {
        _items = DocText.Flatten(document);
        _markdown = DocText.ToMarkdown(_items);
        RouteText.Text = route;
        MarkdownBox.Text = _markdown;

        // Ringkasan jumlah elemen per jenis
        foreach (var group in _items.GroupBy(i => i.Kind).OrderBy(g => Marks.Keys.ToList().IndexOf(g.Key)))
            Stats.Children.Add(Chip($"{group.Count()} {KindLabel[group.Key]}", Marks[group.Key]));

        // Tab Struktur: satu baris per elemen
        foreach (var item in _items) Outline.Children.Add(OutlineRow(item));
        if (_items.Count == 0)
            Outline.Children.Add(new TextBlock { Text = "Tidak ada teks. Untuk PDF hasil scan, pilih Vision model atau Otomatis.", Foreground = Brush("#8C9AAD"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8) });

        // Tab Tabel
        int n = 0;
        foreach (var item in _items.Where(i => i.Element is ExtractionDocumentTableElement))
            TablesPanel.Children.Add(TableView(++n, item));
        if (n == 0)
            TablesPanel.Children.Add(new TextBlock { Text = "Provider ini tidak mendeteksi tabel. PdfPig hanya membaca blok teks; vision model dan layanan Azure mengenali struktur tabel.", Foreground = Brush("#8C9AAD"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8) });

        NoCoords.IsVisible = _items.Count > 0 && _items.All(i => i.Source is null || i.Source.Polygon.Count < 3);
        DrawOverlay();
    }

    static IBrush Brush(string hex) => new SolidColorBrush(Color.Parse(hex));
    static IBrush Brush(Color c, byte alpha = 255) => new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));

    static Border Chip(string text, Color color) => new()
    {
        Background = Brush(color, 40), BorderBrush = Brush(color, 140), BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(3), Padding = new Thickness(9, 3), Margin = new Thickness(0, 0, 6, 6),
        Child = new TextBlock { Text = text, FontSize = 12, Foreground = Brush(color) },
    };

    Control OutlineRow(Item item)
    {
        var color = Marks[item.Kind];
        string text = item.Element is ExtractionDocumentTableElement t ? $"{t.Cells.RowCount} baris × {t.Cells.ColumnCount} kolom" : item.Text;
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("4,92,*") };
        grid.Children.Add(new Border { Background = Brush(color) });
        grid.Children.Add(new TextBlock
        {
            Text = $"{KindLabel[item.Kind]}\np{item.Page ?? 1}", FontFamily = (FontFamily)this.FindResource("Mono")!, FontSize = 11,
            Foreground = Brush(color), Margin = new Thickness(10, 0), [Grid.ColumnProperty] = 1,
        });
        grid.Children.Add(new TextBlock
        {
            Text = text.ReplaceLineEndings(" "), TextWrapping = TextWrapping.Wrap, MaxLines = 3, TextTrimming = TextTrimming.CharacterEllipsis,
            FontSize = item.Kind == "heading" ? 14 : 13, FontWeight = item.Kind == "heading" ? FontWeight.SemiBold : FontWeight.Normal,
            [Grid.ColumnProperty] = 2,
        });
        var row = new Border { Child = grid, Padding = new Thickness(0, 7), Background = Brushes.Transparent, Cursor = new Cursor(StandardCursorType.Hand) };

        // Hover baris ⇄ sorot polygon di halaman
        row.PointerEntered += (_, _) => { row.Background = Brush(color, 28); Highlight(item, true); };
        row.PointerExited += (_, _) => { row.Background = Brushes.Transparent; Highlight(item, false); };
        row.PointerPressed += (_, _) => { if (item.Page is { } p && p - 1 != _page) ShowPage(p - 1); Highlight(item, true); };
        return row;
    }

    Control TableView(int number, Item item)
    {
        var table = (ExtractionDocumentTableElement)item.Element;
        var c = table.Cells;
        var grid = new Grid();
        var covered = new HashSet<(int, int)>();         // posisi yang tertutup sel gabungan
        for (int i = 0; i < c.ColumnCount; i++) grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        for (int r = 0; r < c.RowCount; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            for (int col = 0; col < c.ColumnCount; col++)
            {
                if (covered.Contains((r, col))) continue;
                var cell = c[r, col];
                if (cell is not null && (cell.RowIndex != r || cell.ColumnIndex != col)) continue;
                for (int dr = 0; dr < (cell?.RowSpan ?? 1); dr++)
                    for (int dc = 0; dc < (cell?.ColumnSpan ?? 1); dc++) covered.Add((r + dr, col + dc));
                bool header = r == 0 || cell?.Role is "columnHeader" or "rowHeader";
                var border = new Border
                {
                    BorderBrush = Brush("#344152"), BorderThickness = new Thickness(0, 0, 1, 1), Padding = new Thickness(8, 5),
                    Background = header ? Brush(Marks["table"], 30) : Brushes.Transparent,
                    Child = new TextBlock { Text = DocText.CellText(table, r, col), FontSize = 12.5, FontWeight = header ? FontWeight.SemiBold : FontWeight.Normal, MaxWidth = 220, TextWrapping = TextWrapping.Wrap },
                };
                Grid.SetRow(border, r); Grid.SetColumn(border, col);
                Grid.SetRowSpan(border, Math.Max(1, cell?.RowSpan ?? 1)); Grid.SetColumnSpan(border, Math.Max(1, cell?.ColumnSpan ?? 1));
                grid.Children.Add(border);
            }
        }
        var stack = new StackPanel { Spacing = 8 };
        stack.Children.Add(new TextBlock { Text = $"TABEL {number} · {c.RowCount}×{c.ColumnCount} · HALAMAN {item.Page ?? 1}", Classes = { "eyebrow" } });
        stack.Children.Add(new Border { Child = grid, BorderBrush = Brush("#344152"), BorderThickness = new Thickness(1, 1, 0, 0), HorizontalAlignment = HorizontalAlignment.Left });
        return stack;
    }
    #endregion

    #region Fitur: sorotan polygon di atas halaman
    /// <summary>
    /// Setiap elemen membawa Sources: nomor halaman + polygon dalam satuan & origin halaman sumbernya
    /// (PdfPig: point, origin kiri-bawah). Kita ubah ke koordinat pratinjau (origin kiri-atas).
    /// </summary>
    void DrawOverlay()
    {
        Overlay.Children.Clear();
        _shapes.Clear();
        if (_pages.Count == 0) return;
        var (_, w, h) = _pages[_page];
        foreach (var item in _items)
        {
            if (item.Source is not { Polygon.Count: >= 3 } src || (item.Page ?? 1) != _page + 1) continue;
            var dims = src.Page.Dimensions;
            double sx = dims is { Width: > 0 } d ? w / d.Width : 1, sy = dims is { Height: > 0 } d2 ? h / d2.Height : 1;
            bool bottomLeft = src.Page.CoordinateOrigin?.ToString() == "BottomLeft";
            var color = Marks[item.Kind];
            var shape = new Polygon
            {
                Points = [.. src.Polygon.Select(p => new Point(p.X * sx, bottomLeft ? h - p.Y * sy : p.Y * sy))],
                Fill = Brush(color, 50), Stroke = Brush(color, 200), StrokeThickness = 1,
            };
            _shapes[item] = shape;
            Overlay.Children.Add(shape);
        }
    }

    void Highlight(Item item, bool on)
    {
        if (!_shapes.TryGetValue(item, out var shape)) return;
        var color = Marks[item.Kind];
        shape.Fill = Brush(color, on ? (byte)130 : (byte)50);
        shape.StrokeThickness = on ? 3 : 1;
    }
    #endregion

    #region Fitur: field terstruktur dengan LLM
    async void OnFields(object? sender, RoutedEventArgs e)
    {
        if (_markdown.Length == 0) { FieldsPanel.Children.Clear(); FieldsPanel.Children.Add(new TextBlock { Text = "Ekstrak dokumen dulu.", Foreground = Brush("#8C9AAD") }); return; }
        FieldsButton.IsEnabled = false;
        FieldsPanel.Children.Clear();
        FieldsPanel.Children.Add(new TextBlock { Text = $"Meminta {Providers.ModelName}…", Foreground = Brush("#8C9AAD") });
        try
        {
            var result = await FieldExtractor.ExtractAsync(_markdown);
            FieldsPanel.Children.Clear();
            FieldsPanel.Children.Add(new TextBlock { Text = result.DocumentType, FontFamily = (FontFamily)this.FindResource("Condensed")!, FontWeight = FontWeight.Bold, FontSize = 22, Margin = new Thickness(0, 0, 0, 8) });
            foreach (var f in result.Fields)
            {
                var g = new Grid { ColumnDefinitions = new ColumnDefinitions("150,*"), Margin = new Thickness(0, 4) };
                g.Children.Add(new TextBlock { Text = f.Label, Foreground = Brush("#8C9AAD"), FontSize = 13, TextWrapping = TextWrapping.Wrap });
                g.Children.Add(new TextBlock { Text = f.Value, FontFamily = (FontFamily)this.FindResource("Mono")!, FontSize = 13, TextWrapping = TextWrapping.Wrap, [Grid.ColumnProperty] = 1 });
                FieldsPanel.Children.Add(new Border { Child = g, BorderBrush = Brush("#344152"), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 2, 0, 6) });
            }
        }
        catch (Exception ex)
        {
            FieldsPanel.Children.Clear();
            FieldsPanel.Children.Add(new TextBlock { Text = "Gagal: " + ex.Message, TextWrapping = TextWrapping.Wrap });
        }
        finally { FieldsButton.IsEnabled = true; }
    }
    #endregion

    #region Snapshot (untuk screenshot README): --snapshot <indeks-file> <pdfpig|vision|auto> <file.png> [tab] [hover-index]
    async Task SnapshotIfRequestedAsync()
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "--snapshot");
        if (i < 0 || args.Length < i + 4) return;
        FileList.SelectedIndex = int.Parse(args[i + 1]);
        (args[i + 2] switch { "vision" => ProvVision, "auto" => ProvAuto, _ => ProvPdfPig }).IsChecked = true;
        OnExtract(null, new RoutedEventArgs());
        await Task.Delay(300);
        while (!ExtractButton.IsEnabled) await Task.Delay(200);
        if (args.Length > i + 4) Tabs.SelectedIndex = int.Parse(args[i + 4]);
        if (args.Length > i + 5 && int.Parse(args[i + 5]) is var hover && hover < _items.Count) Highlight(_items[hover], true);
        if (Tabs.SelectedIndex == 3) { OnFields(null, new RoutedEventArgs()); await Task.Delay(300); while (!FieldsButton.IsEnabled) await Task.Delay(200); }
        await Task.Delay(800);
        using var bmp = new RenderTargetBitmap(new PixelSize((int)Bounds.Width, (int)Bounds.Height));
        bmp.Render(this);
#pragma warning disable CS0618 // API encoder baru belum perlu untuk screenshot README
        using (var file = File.Create(args[i + 3])) bmp.Save(file);
#pragma warning restore CS0618
        Close();
    }
    #endregion
}
