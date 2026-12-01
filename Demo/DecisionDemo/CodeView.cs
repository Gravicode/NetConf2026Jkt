using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;

namespace DemoShared;

/// <summary>Palet pewarnaan kode. Tiap demo memakai warnanya sendiri.</summary>
public sealed record CodePalette(
    Color Background, Color Header, Color Plain, Color Muted,
    Color Keyword, Color Type, Color Method, Color String, Color Number, Color Comment);

/// <summary>
/// Panel kode: strip judul (nama file + catatan + tombol Salin), nomor baris, dan kode berwarna yang bisa diseleksi.
/// File ini sama di kedua demo Avalonia.
/// </summary>
public sealed class CodeView : Border
{
    readonly CodePalette _p;
    readonly TextBlock _file = new(), _note = new(), _gutter = new();
    readonly SelectableTextBlock _code = new();
    readonly Button _copy = new() { Content = "Salin" };
    string _text = "";

    public CodeView(CodePalette palette, FontFamily mono, double fontSize = 12.5)
    {
        _p = palette;
        Background = new SolidColorBrush(palette.Background);
        CornerRadius = new CornerRadius(4);
        ClipToBounds = true;

        double lineHeight = Math.Round(fontSize * 1.55);
        foreach (var t in new TextBlock[] { _gutter, _code })
        {
            t.FontFamily = mono;
            t.FontSize = fontSize;
            t.LineHeight = lineHeight;
        }
        _gutter.Foreground = new SolidColorBrush(palette.Muted);
        _gutter.TextAlignment = TextAlignment.Right;
        _gutter.Margin = new Thickness(0, 0, 16, 0);
        _code.Foreground = new SolidColorBrush(palette.Plain);
        _code.SelectionBrush = new SolidColorBrush(palette.Keyword, 0.35);

        _file.FontFamily = mono;
        _file.FontSize = 11.5;
        _file.Foreground = new SolidColorBrush(palette.Plain);
        _file.VerticalAlignment = VerticalAlignment.Center;
        _note.FontSize = 11.5;
        _note.Foreground = new SolidColorBrush(palette.Muted);
        _note.VerticalAlignment = VerticalAlignment.Center;
        _note.TextTrimming = TextTrimming.CharacterEllipsis;
        _note.Margin = new Thickness(12, 0, 12, 0);

        _copy.FontFamily = mono;
        _copy.FontSize = 11;
        _copy.Padding = new Thickness(10, 3);
        _copy.Foreground = new SolidColorBrush(palette.Plain);
        _copy.Background = new SolidColorBrush(palette.Background);
        _copy.BorderBrush = new SolidColorBrush(palette.Muted);
        _copy.BorderThickness = new Thickness(1);
        _copy.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
            {
                await clipboard.SetTextAsync(_text);
                _copy.Content = "Tersalin ✓";
                await Task.Delay(1400);
                _copy.Content = "Salin";
            }
        };

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        header.Children.Add(_file);
        _note[Grid.ColumnProperty] = 1;
        header.Children.Add(_note);
        _copy[Grid.ColumnProperty] = 2;
        header.Children.Add(_copy);

        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Margin = new Thickness(14, 14, 20, 18) };
        body.Children.Add(_gutter);
        _code[Grid.ColumnProperty] = 1;
        body.Children.Add(_code);

        var layout = new DockPanel();
        var headerBar = new Border
        {
            Background = new SolidColorBrush(palette.Header), Padding = new Thickness(14, 8), Child = header,
            [DockPanel.DockProperty] = Dock.Top,
        };
        layout.Children.Add(headerBar);
        layout.Children.Add(new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            Content = body,
        });
        Child = layout;
    }

    /// <summary>Tampilkan kode. <paramref name="file"/> muncul di strip judul, <paramref name="note"/> di sebelahnya.</summary>
    public void Show(string code, string file, string note = "")
    {
        _text = code.ReplaceLineEndings("\n").TrimEnd() + "\n";
        _file.Text = file;
        _note.Text = note;

        int lines = _text.Count(ch => ch == '\n');
        _gutter.Text = string.Join("\n", Enumerable.Range(1, lines));

        _code.Inlines ??= new InlineCollection();
        _code.Inlines.Clear();
        foreach (var (text, kind) in CodeTokens.Tokenize(_text.TrimEnd('\n')))
        {
            var run = new Run(text) { Foreground = new SolidColorBrush(ColorOf(kind)) };
            if (kind == TokenKind.Comment) run.FontStyle = FontStyle.Italic;
            _code.Inlines.Add(run);
        }
    }

    Color ColorOf(TokenKind kind) => kind switch
    {
        TokenKind.Keyword => _p.Keyword,
        TokenKind.Type => _p.Type,
        TokenKind.Method => _p.Method,
        TokenKind.String => _p.String,
        TokenKind.Number => _p.Number,
        TokenKind.Comment => _p.Comment,
        _ => _p.Plain,
    };
}
