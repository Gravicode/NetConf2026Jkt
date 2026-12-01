using System.Collections.Concurrent;

namespace AguiBlazorDemo.Code;

/// <summary>Satu potongan source: file, nama region, teks, dan nomor baris aslinya.</summary>
public record SourcePart(string File, string Region, string Text, int FirstLine);

/// <summary>Satu topik di laci kode, terdiri dari satu atau beberapa potongan.</summary>
public record Snippet(string Key, string Title, string Lead, (string File, string Region)[] Parts);

/// <summary>
/// Kode yang tampil di UI diambil dari source aplikasi ini sendiri. File-file sumber ikut di-embed ke assembly
/// (lihat csproj), lalu dipotong per <c>#region Fitur: ...</c>, jadi yang terlihat selalu sama dengan yang berjalan.
/// </summary>
public static class SourceSnippets
{
    public static readonly Snippet[] All =
    [
        new("typed-block", "Typed tool block",
            "Hasil tool dipetakan ke kelas C# oleh source generator, lalu dirender dengan komponen sendiri.",
            [("Agent/Blocks.cs", "typed tool block (Blazor AI Components)"), ("Components/Pages/Home.razor", "render block")]),
        new("client", "Klien AG-UI + UIAgent",
            "AGUIChatClient adalah IChatClient biasa yang berbicara AG-UI. UIAgent mengubah stream-nya menjadi block UI.",
            [("Components/Pages/Home.razor", "klien AG-UI + UIAgent")]),
        new("endpoint", "Endpoint AG-UI",
            "Dua baris di server: daftarkan layanan AG-UI, lalu petakan agent ke POST /agent (Server-Sent Events).",
            [("Program.cs", "endpoint AG-UI"), ("Program.cs", "endpoint AG-UI (map)")]),
        new("agent", "Agent di server",
            "IChatClient ke Azure OpenAI dijadikan AIAgent (Microsoft Agent Framework) dengan instruksi dan tool server.",
            [("Program.cs", "agent di server (Microsoft Agent Framework)")]),
        new("tools", "Tool server",
            "Metode C# biasa. AIFunctionFactory membaca [Description] untuk membuat skema tool bagi model.",
            [("Agent/EventTools.cs", "metode tool server")]),
        new("ui-action", "Frontend tool (UI action)",
            "Tool yang dideklarasikan klien. Agent memanggilnya lewat AG-UI, tetapi fungsinya berjalan di UI.",
            [("Components/Pages/Home.razor", "UI action (frontend tool)"), ("Components/Chat/UiActionRunner.razor", "menjalankan UI action")]),
        new("approval", "Persetujuan panitia",
            "reserve_seat juga frontend tool, tetapi baru dijalankan setelah tombol Setujui ditekan. Penolakan dikirim ke agent sebagai hasil tool.",
            [("Agent/BookingDesk.cs", "human-in-the-loop lewat frontend tool"), ("Components/Chat/SeatApproval.razor", "tombol setujui / tolak")]),
    ];

    public static Snippet Get(string key) => All.FirstOrDefault(s => s.Key == key) ?? All[0];

    static readonly ConcurrentDictionary<string, string[]> Files = new();

    public static IEnumerable<SourcePart> Parts(Snippet snippet) =>
        snippet.Parts.Select(p => Extract(p.File, p.Region));

    /// <summary>Ambil isi region (boleh bersarang; penanda region di dalamnya dibuang) lalu rapikan indentasinya.</summary>
    static SourcePart Extract(string file, string region)
    {
        var lines = Files.GetOrAdd(file, Load);
        int start = Array.FindIndex(lines, l => Marker(l) == "#region Fitur: " + region);
        if (start < 0) return new(file, region, $"// region \"{region}\" tidak ditemukan di {file}", 1);

        var body = new List<string>();
        int depth = 1;
        for (int i = start + 1; i < lines.Length && depth > 0; i++)
        {
            string m = Marker(lines[i]);
            if (m.StartsWith("#region")) { depth++; continue; }
            if (m.StartsWith("#endregion")) { depth--; continue; }
            body.Add(lines[i]);
        }
        int indent = body.Where(l => l.Trim().Length > 0).Select(l => l.Length - l.TrimStart().Length).DefaultIfEmpty(0).Min();
        var text = string.Join("\n", body.Select(l => l.Length >= indent ? l[indent..] : l.TrimStart())).Trim('\n');
        return new(file, region, text, start + 2);
    }

    /// <summary>Penanda region C# (#region) atau Razor (@* #region *@), tanpa spasi dan pembungkus komentar.</summary>
    static string Marker(string line)
    {
        var t = line.Trim();
        if (t.StartsWith("@*") && t.EndsWith("*@")) t = t[2..^2].Trim();
        return t;
    }

    static string[] Load(string file)
    {
        using var stream = typeof(SourceSnippets).Assembly.GetManifestResourceStream("src/" + file)
            ?? throw new FileNotFoundException("Source tidak di-embed: " + file);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().ReplaceLineEndings("\n").Split('\n');
    }
}

/// <summary>Status laci kode (scoped per sesi Blazor). Kartu tool dan panel jalur pesan membuka laci lewat sini.</summary>
public sealed class CodeDrawerState
{
    public string? OpenKey { get; private set; }
    public event Action? Changed;

    public void Open(string key) { OpenKey = key; Changed?.Invoke(); }
    public void Close() { OpenKey = null; Changed?.Invoke(); }
}
