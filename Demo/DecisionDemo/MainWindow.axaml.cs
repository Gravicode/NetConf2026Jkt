using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using DemoShared;

namespace DecisionDemo;

public partial class MainWindow : Window
{
    readonly DecisionClient _client = DecisionClient.FromConfig();
    readonly string _samples = Path.Combine(AppContext.BaseDirectory, "Samples");
    string? _photo;

    // Panel kode: tinta gelap seperti layar instrumen, warna diambil dari token aplikasi
    readonly CodeView _code = new(new CodePalette(
        Background: Color.Parse("#17212B"), Header: Color.Parse("#202C38"), Plain: Color.Parse("#E6EAEE"), Muted: Color.Parse("#6F7E8C"),
        Keyword: Color.Parse("#8FB0FF"), Type: Color.Parse("#F5B942"), Method: Color.Parse("#C7D3FF"),
        String: Color.Parse("#7FD1A8"), Number: Color.Parse("#FF9F7A"), Comment: Color.Parse("#7E8C99")),
        new FontFamily("avares://DecisionDemo/Assets/Fonts#JetBrains Mono"), 12);

    public MainWindow()
    {
        InitializeComponent();
        CodeHost.Child = _code;
        StateBox.TextChanged += (_, _) => RefreshCode();
        QuestionsBox.TextChanged += (_, _) => RefreshCode();
        DeploymentText.Text = $"deployment: {_client.Deployment}";
        CaseList.ItemsSource = UseCases.All;
        CaseList.SelectedIndex = 0;
        Opened += async (_, _) => await SnapshotIfRequestedAsync();
    }

    #region Snapshot (untuk screenshot README): DecisionDemo --snapshot <indeks-skenario> <file.png>
    async Task SnapshotIfRequestedAsync()
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "--snapshot");
        if (i < 0 || args.Length < i + 3) return;
        CaseList.SelectedIndex = int.Parse(args[i + 1]);
        if (args.Length > i + 3 && args[i + 3] == "code") { ViewCode.IsChecked = true; await Task.Delay(500); }
        else if (args.Length > i + 3) _photo = args[i + 3];
        OnDecide(null, new RoutedEventArgs());
        while (!DecideButton.IsEnabled || Results.Children.Count == 0) await Task.Delay(200);
        await Task.Delay(800);
        var size = new PixelSize((int)Bounds.Width, (int)Bounds.Height);
        using var bmp = new RenderTargetBitmap(size);
        bmp.Render(this);
#pragma warning disable CS0618 // API encoder baru belum perlu untuk screenshot README
        using (var file = File.Create(args[i + 2])) bmp.Save(file);
#pragma warning restore CS0618
        Close();
    }
    #endregion

    UseCase Current => (UseCase)CaseList.SelectedItem!;

    #region Memilih skenario
    void OnCaseChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (CaseList.SelectedItem is not UseCase uc) return;
        CaseTitle.Text = uc.Title;
        CaseWhy.Text = uc.Why;
        bool ranking = uc.RankItems is not null;
        StateLabel.Text = ranking ? "ITEM · SATU BARIS = SATU STATE" : "STATE · TEKS ATAU JSON";
        StateBox.Text = ranking ? string.Join(Environment.NewLine, uc.RankItems!) : uc.State;
        QuestionsBox.Text = uc.Questions;
        QuestionsExpander.IsExpanded = ranking;
        RequestJson.Text = ResponseJson.Text = RunInfo.Text = "";
        BuildPhotoChoices(uc);
        ShowEmpty("Tekan Putuskan (Ctrl+Enter) untuk mengirim kasus ini ke model.");
        RefreshCode();
    }

    void BuildPhotoChoices(UseCase uc)
    {
        PhotoChoices.Children.Clear();
        PhotoPanel.IsVisible = uc.Images is { Length: > 0 };
        _photo = uc.Images?.FirstOrDefault();
        foreach (var file in uc.Images ?? [])
        {
            var frame = new Border
            {
                Child = new Image { Source = new Bitmap(Path.Combine(_samples, file)), Width = 180, Height = 120, Stretch = Stretch.UniformToFill },
                BorderThickness = new Thickness(3), CornerRadius = new CornerRadius(3), ClipToBounds = true,
                BorderBrush = file == _photo ? Ink.Signal : Brushes.Transparent, Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
                Tag = file,
            };
            frame.PointerPressed += (_, _) =>
            {
                _photo = (string)frame.Tag!;
                foreach (var b in PhotoChoices.Children.OfType<Border>()) b.BorderBrush = (string)b.Tag! == _photo ? Ink.Signal : Brushes.Transparent;
                RefreshCode();
            };
            PhotoChoices.Children.Add(frame);
        }
    }
    #endregion

    #region Tampilan kode
    void OnViewChanged(object? sender, RoutedEventArgs e)
    {
        if (CodeHost is null) return;
        bool code = ViewCode.IsChecked == true;
        CodeHost.IsVisible = code;
        CaseView.IsVisible = !code;
        RefreshCode();
    }

    /// <summary>Kode dibuat ulang dari input yang sedang tampil, jadi ikut berubah saat state/pertanyaan/foto diganti.</summary>
    void RefreshCode()
    {
        if (CodeHost is null || !CodeHost.IsVisible || CaseList.SelectedItem is not UseCase uc) return;
        string code = CodeSamples.For(uc, _client.Deployment, StateBox.Text ?? "", QuestionsBox.Text ?? "", _photo);
        _code.Show(code, "Program.cs", uc.RankItems is null ? "HttpClient · dibuat dari input kasus ini" : "HttpClient · item dinilai paralel");
    }
    #endregion

    #region Mengirim ke model
    async void OnDecide(object? sender, RoutedEventArgs e)
    {
        DecideButton.IsEnabled = false;
        ShowEmpty("Menimbang…");
        try
        {
            var questions = JsonNode.Parse(QuestionsBox.Text ?? "")!.AsObject();
            if (Current.RankItems is not null) await RunRankingAsync(questions);
            else await RunSingleAsync(questions);
        }
        catch (Exception ex)
        {
            ShowEmpty("Gagal: " + ex.Message);
        }
        finally { DecideButton.IsEnabled = true; }
    }

    /// <summary>State yang diawali { atau [ dikirim sebagai JSON, selain itu sebagai teks.</summary>
    static JsonNode ParseState(string text) =>
        text.TrimStart() is ['{' or '[', ..] ? JsonNode.Parse(text)! : JsonValue.Create(text.Trim());

    async Task RunSingleAsync(JsonObject questions)
    {
        var images = _photo is null ? null : new Dictionary<string, string> { ["foto"] = Path.Combine(_samples, _photo) };
        var r = await _client.DecideAsync(ParseState(StateBox.Text ?? ""), questions, images);

        Results.Children.Clear();
        foreach (var a in r.Answers) Results.Children.Add(AnswerCard(a));
        RequestJson.Text = r.RequestJson;
        ResponseJson.Text = r.ResponseJson;
        RunInfo.Text = $"{r.Elapsed.TotalMilliseconds:0} ms · {r.InputTokens} token masuk · {r.OutputTokens} token keluar";
    }

    /// <summary>Ranking: setiap baris dikirim paralel sebagai state sendiri, lalu diurutkan dari skor tertinggi.</summary>
    async Task RunRankingAsync(JsonObject questions)
    {
        var items = (StateBox.Text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var started = DateTime.Now;
        var results = await Task.WhenAll(items.Select(async item => (item, r: await _client.DecideAsync(JsonValue.Create(item), questions))));

        Results.Children.Clear();
        int rank = 1;
        foreach (var (item, r) in results.OrderByDescending(x => x.r.Answers[0].Score))
            Results.Children.Add(RankRow(rank++, item, r.Answers[0]));
        RequestJson.Text = results[0].r.RequestJson;
        ResponseJson.Text = results[0].r.ResponseJson;
        RunInfo.Text = $"{items.Length} panggilan paralel · {(DateTime.Now - started).TotalMilliseconds:0} ms · {results.Sum(x => x.r.InputTokens)} token masuk";
    }
    #endregion

    #region Kartu hasil
    void ShowEmpty(string message)
    {
        Results.Children.Clear();
        Results.Children.Add(new TextBlock { Text = message, Foreground = Ink.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 8) });
    }

    static Border Card(params Control[] children)
    {
        var stack = new StackPanel { Spacing = 10 };
        foreach (var c in children) stack.Children.Add(c);
        return new Border
        {
            Background = Brushes.White, CornerRadius = new CornerRadius(4), Padding = new Thickness(20, 16),
            BorderBrush = Ink.Rule, BorderThickness = new Thickness(1), Child = stack,
        };
    }

    static TextBlock Eyebrow(string text) => new()
    {
        Text = text.ToUpperInvariant(), FontFamily = Ink.Mono.FontFamily, FontSize = 11, LetterSpacing = 1.5, Foreground = Ink.Muted,
    };

    static TextBlock Big(string text, IBrush? brush = null) => new()
    {
        Text = text, FontSize = 26, FontWeight = FontWeight.ExtraBold, LetterSpacing = -0.5, Foreground = brush ?? Ink.Text,
    };

    static Control AnswerCard(Answer a) => a.Type switch
    {
        "choice" => ChoiceCard(a),
        "score" => ScoreCard(a),
        _ => NoulCard(a),
    };

    // choice: opsi terpilih + batang probabilitas semua opsi
    static Control ChoiceCard(Answer a)
    {
        var bars = new StackPanel { Spacing = 7 };
        foreach (var (option, p) in a.Probabilities.OrderByDescending(x => x.Value))
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("130,*,58") };
            row.Children.Add(new TextBlock { Text = option, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            var track = new Border { Background = Ink.Track, Height = 10, VerticalAlignment = VerticalAlignment.Center, [Grid.ColumnProperty] = 1 };
            track.Child = new Border { Background = option == a.Choice ? Ink.Signal : Ink.Rule, HorizontalAlignment = HorizontalAlignment.Left };
            track.SizeChanged += (_, e) => ((Border)track.Child!).Width = e.NewSize.Width * p;
            row.Children.Add(track);
            row.Children.Add(new TextBlock { Text = Ink.Pct(p), FontFamily = Ink.Mono.FontFamily, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, [Grid.ColumnProperty] = 2 });
            bars.Children.Add(row);
        }
        return Card(Eyebrow($"{a.Name} · choice"), Big(a.Choice ?? "-", Ink.Signal), bars);
    }

    // score: label level teratas + penggaris dengan jarum
    static Control ScoreCard(Answer a)
    {
        var levels = a.Legend.OrderBy(x => int.Parse(x.Key)).Select(x => x.Value).ToArray();
        var probs = a.Legend.OrderBy(x => int.Parse(x.Key)).Select(x => a.Probabilities.GetValueOrDefault(x.Key)).ToArray();
        var top = levels[Array.IndexOf(probs, probs.Max())];
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        head.Children.Add(Big(top));
        head.Children.Add(new TextBlock
        {
            Text = $"skor {(a.Score ?? 0).ToString("0.00", Ink.Id)} dari {levels.Length - 1}", FontFamily = Ink.Mono.FontFamily, FontSize = 12,
            Foreground = Ink.Muted, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 6),
        });
        return Card(Eyebrow($"{a.Name} · score"), head,
            new ScaleRuler { Levels = levels, Probabilities = probs, Score = a.Score ?? 0 });
    }

    // noul: probabilitas "ya" + ambang yang bisa digeser; verdict ikut berubah
    static Control NoulCard(Answer a)
    {
        double p = a.Noul ?? 0;
        var verdict = Big("");
        var meter = new GateMeter { Probability = p };
        var slider = new Slider { Minimum = 0.05, Maximum = 0.95, Value = 0.5, SmallChange = 0.05 };
        var thresholdText = new TextBlock { FontFamily = Ink.Mono.FontFamily, FontSize = 11, Foreground = Ink.Muted };
        void Update()
        {
            meter.Threshold = slider.Value;
            bool yes = p >= slider.Value;
            verdict.Text = (yes ? "YA" : "TIDAK") + "  " + Ink.Pct(p);
            verdict.Foreground = yes ? Ink.Signal : Ink.Muted;
            thresholdText.Text = $"ambang {slider.Value.ToString("0.00", Ink.Id)} · geser untuk mengatur sensitivitas";
        }
        slider.PropertyChanged += (_, e) => { if (e.Property == Avalonia.Controls.Primitives.RangeBase.ValueProperty) Update(); };
        Update();
        return Card(Eyebrow($"{a.Name} · noul"), verdict, meter, slider, thresholdText);
    }

    // ranking: posisi, teks item, skor & level teratas
    static Control RankRow(int rank, string item, Answer a)
    {
        var levels = a.Legend.OrderBy(x => int.Parse(x.Key)).ToList();
        var topKey = a.Probabilities.MaxBy(x => x.Value).Key;
        double frac = (a.Score ?? 0) / Math.Max(1, levels.Count - 1);

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("44,*") };
        grid.Children.Add(new TextBlock { Text = rank.ToString(), FontSize = 30, FontWeight = FontWeight.ExtraBold, Foreground = rank == 1 ? Ink.Hold : Ink.Rule, VerticalAlignment = VerticalAlignment.Top });
        var body = new StackPanel { Spacing = 6, [Grid.ColumnProperty] = 1 };
        body.Children.Add(new TextBlock { Text = item, TextWrapping = TextWrapping.Wrap, FontSize = 13.5 });
        var bar = new Border { Background = Ink.Track, Height = 8 };
        bar.Child = new Border { Background = Ink.Needle, HorizontalAlignment = HorizontalAlignment.Left };
        bar.SizeChanged += (_, e) => ((Border)bar.Child!).Width = e.NewSize.Width * frac;
        body.Children.Add(bar);
        body.Children.Add(new TextBlock
        {
            Text = $"skor {(a.Score ?? 0).ToString("0.00", Ink.Id)} dari {levels.Count - 1} · {a.Legend.GetValueOrDefault(topKey ?? "", "")}",
            FontFamily = Ink.Mono.FontFamily, FontSize = 11, Foreground = Ink.Muted,
        });
        grid.Children.Add(body);
        return Card(grid);
    }
    #endregion
}
