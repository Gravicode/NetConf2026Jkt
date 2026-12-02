using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace DecisionDemo;

/// <summary>Warna & font yang sama dengan App.axaml, dipakai saat menggambar manual.</summary>
static class Ink
{
    public static readonly IBrush Text = Brush.Parse("#17212B"), Muted = Brush.Parse("#5D6B78"), Rule = Brush.Parse("#CBD3DB"),
        Signal = Brush.Parse("#2B59C3"), Go = Brush.Parse("#1E8E5A"), Hold = Brush.Parse("#D9480F"), Needle = Brush.Parse("#F59F00"),
        Track = Brush.Parse("#EEF1F4");
    public static readonly Typeface Body = new(new FontFamily("avares://DecisionDemo/Assets/Fonts#Archivo"));
    public static readonly Typeface Mono = new(new FontFamily("avares://DecisionDemo/Assets/Fonts#JetBrains Mono"));
    public static readonly CultureInfo Id = new("id-ID");
    public static string Pct(double p) => (p * 100).ToString(p is > 0.995 or < 0.005 ? "0.0" : "0", Id) + "%";

    public static FormattedText Label(string s, double size, IBrush brush, Typeface? face = null) =>
        new(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, face ?? Body, size, brush);
}

#region Fitur: score → penggaris dengan jarum
/// <summary>
/// Skala bertingkat (mis. Kosmetik..Kritis). Batang abu = probabilitas tiap level,
/// jarum kuning = skor kontinu (rata-rata tertimbang), jadi bisa jatuh di antara dua level.
/// </summary>
public sealed class ScaleRuler : Control
{
    public string[] Levels { get; init; } = [];
    public double[] Probabilities { get; init; } = [];
    public double Score { get; init; }
    public int Level { get; init; }   // level yang disorot

    protected override Size MeasureOverride(Size available) => new(available.Width, 156);

    public override void Render(DrawingContext g)
    {
        double w = Bounds.Width, pad = 18, top = 40, baseY = 110, n = Levels.Length;
        if (n < 2) return;
        double X(double i) => pad + i * (w - 2 * pad) / (n - 1);

        // Batang probabilitas per level
        for (int i = 0; i < n; i++)
        {
            double h = (baseY - top - 22) * Probabilities[i], bw = Math.Min(46, (w - 2 * pad) / n * 0.55);
            g.FillRectangle(i == Level ? Ink.Text : Ink.Rule, new Rect(X(i) - bw / 2, baseY - h, bw, h));
            var pt = Ink.Label(Ink.Pct(Probabilities[i]), 10.5, Ink.Muted, Ink.Mono);
            g.DrawText(pt, new Point(X(i) - pt.Width / 2, baseY - h - 15));
        }

        // Garis dasar + tick + label level
        g.DrawLine(new Pen(Ink.Text, 2), new Point(pad - 6, baseY), new Point(w - pad + 6, baseY));
        for (int i = 0; i < n; i++)
        {
            g.DrawLine(new Pen(Ink.Text, 2), new Point(X(i), baseY), new Point(X(i), baseY + 8));
            var lt = Ink.Label(Levels[i], 12, Ink.Text);
            double lx = Math.Clamp(X(i) - lt.Width / 2, 0, w - lt.Width);
            g.DrawText(lt, new Point(lx, baseY + 14));
            var it = Ink.Label(i.ToString(), 10, Ink.Muted, Ink.Mono);
            g.DrawText(it, new Point(X(i) - it.Width / 2, baseY + 31));
        }

        // Jarum skor
        double sx = X(Math.Clamp(Score, 0, n - 1));
        g.DrawLine(new Pen(Ink.Needle, 3), new Point(sx, top - 6), new Point(sx, baseY + 4));
        var tri = new StreamGeometry();
        using (var c = tri.Open())
        {
            c.BeginFigure(new Point(sx - 7, top - 18), true);
            c.LineTo(new Point(sx + 7, top - 18)); c.LineTo(new Point(sx, top - 6)); c.EndFigure(true);
        }
        g.DrawGeometry(Ink.Needle, null, tri);
    }
}
#endregion

#region Fitur: noul → meter probabilitas dengan ambang
/// <summary>Bar 0..1 untuk probabilitas "ya", dengan garis ambang yang bisa digeser.</summary>
public sealed class GateMeter : Control
{
    public double Probability { get; init; }

    public static readonly StyledProperty<double> ThresholdProperty = AvaloniaProperty.Register<GateMeter, double>(nameof(Threshold), 0.5);
    public double Threshold { get => GetValue(ThresholdProperty); set => SetValue(ThresholdProperty, value); }
    static GateMeter() => AffectsRender<GateMeter>(ThresholdProperty);

    protected override Size MeasureOverride(Size available) => new(available.Width, 34);

    public override void Render(DrawingContext g)
    {
        double w = Bounds.Width, y = 10, h = 14;
        g.FillRectangle(Ink.Track, new Rect(0, y, w, h));
        g.FillRectangle(Probability >= Threshold ? Ink.Signal : Ink.Muted, new Rect(0, y, w * Probability, h));
        double tx = w * Threshold;
        g.DrawLine(new Pen(Ink.Needle, 3), new Point(tx, 2), new Point(tx, y + h + 8));
    }
}
#endregion
