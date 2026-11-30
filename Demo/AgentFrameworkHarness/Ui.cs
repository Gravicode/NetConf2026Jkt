using System.Text.Json;
using Spectre.Console;

#region Fitur: Tampilan & log status (Spectre.Console)
// Semua output ke layar lewat kelas ini, supaya setiap operasi
// (tool call, memory, compaction, sub-agent, MCP) punya warna & ikon yang konsisten.
static class Ui
{
    /// <summary>Nama-nama sub-agent, supaya log bisa membedakan "panggil tool" vs "delegasi ke sub-agent".</summary>
    public static readonly HashSet<string> SubAgentNames = [];

    static bool midLine; // true jika teks streaming belum diakhiri baris baru

    public static void Banner(string title, string subtitle)
    {
        AnsiConsole.Write(new FigletText(title).Color(Color.MediumPurple1));
        AnsiConsole.Write(new Rule($"[gold1]{subtitle}[/]  [grey]· ketik /help untuk daftar perintah[/]").LeftJustified());
    }

    // ----- Log per jenis operasi -----
    public static void Info(string msg) => Log("grey", "ℹ", msg);
    public static void Error(string msg) => Log("red", "✖", msg);
    public static void Memory(string msg) => Log("springgreen2", "🧠", msg);
    public static void Compaction(string msg) => Log("orange1", "🗜", msg);
    public static void Mcp(string msg) => Log("deepskyblue1", "🔌", msg);
    public static void Skill(string msg) => Log("plum2", "📚", msg);

    public static void Log(string color, string icon, string msg)
    {
        EndLine();
        AnsiConsole.MarkupLine($"[{color}]{icon} {Markup.Escape(msg)}[/]");
    }

    /// <summary>Dipanggil SEBELUM tool / sub-agent dijalankan.</summary>
    public static void ToolCall(string agent, string tool, IDictionary<string, object?>? args)
    {
        string argText = args is null ? "" : string.Join(", ", args.Select(a => $"{a.Key}: {Short(a.Value, 80)}"));
        if (SubAgentNames.Contains(tool))
            Log("mediumpurple1", "🤖", $"[{agent}] delegasi ke sub-agent '{tool}' → {argText}");
        else
            Log("yellow", "🔧", $"[{agent}] tool call: {tool}({argText})");
    }

    /// <summary>Dipanggil SETELAH tool / sub-agent selesai.</summary>
    public static void ToolResult(string tool, object? result, TimeSpan elapsed) =>
        Log("grey", "   ↳", $"{tool} selesai ({elapsed.TotalSeconds:0.0} dtk): {Short(result, 100)}");

    // ----- Streaming jawaban model -----
    public static void Stream(string? text)
    {
        if (string.IsNullOrEmpty(text)) return;
        AnsiConsole.Write(new Text(text));
        midLine = !text.EndsWith('\n');
    }

    public static void EndLine()
    {
        if (midLine) { AnsiConsole.WriteLine(); midLine = false; }
    }

    // ----- Input (juga mendukung input yang di-redirect, misalnya untuk testing) -----
    public static string Ask(string label) =>
        Console.IsInputRedirected
            ? Console.ReadLine() ?? "/exit"
            : AnsiConsole.Prompt(new TextPrompt<string>(label));

    public static bool Confirm(string question)
    {
        EndLine();
        if (!Console.IsInputRedirected) return AnsiConsole.Confirm(question, defaultValue: false);
        AnsiConsole.MarkupLine(question + " [grey](y/n)[/]");
        return Console.ReadLine()?.Trim().ToLower() == "y";
    }

    // ----- Helper teks -----
    public static string Short(object? value, int max)
    {
        string text = value switch
        {
            null => "",
            string s => s,
            JsonElement j => j.ToString(),
            _ => JsonSerializer.Serialize(value),
        };
        text = text.ReplaceLineEndings(" ");
        return text.Length <= max ? text : text[..max] + "…";
    }

    public static string Truncate(string text, int max) =>
        text.Length <= max ? text : text[..max] + $"\n…(dipotong, total {text.Length} karakter)";
}
#endregion
