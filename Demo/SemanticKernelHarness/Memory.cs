using System.ComponentModel;
using Microsoft.Extensions.AI;

#region Fitur: Memories (catatan penting per session id)
// Setiap session punya file teks sendiri: memories/<sessionId>.md
// - Agent menyimpan hal penting dengan tool "remember".
// - Saat aplikasi dijalankan dengan session id tertentu (atau /session <id>),
//   isi file dibaca lagi dan dimasukkan ke instruksi agent.
static class Memory
{
    public static string SessionId { get; private set; } = "default";

    static string Folder => Path.Combine(AppContext.BaseDirectory, "memories");
    static string FilePath => Path.Combine(Folder, SessionId + ".md");

    /// <summary>Memuat (retrieve) memori untuk session id tertentu.</summary>
    public static string Load(string sessionId)
    {
        SessionId = sessionId;
        if (!File.Exists(FilePath))
        {
            Ui.Memory($"Session '{sessionId}' baru, belum ada memori.");
            return "";
        }

        string text = File.ReadAllText(FilePath);
        int count = text.Split('\n').Count(line => line.StartsWith("- "));
        Ui.Memory($"Retrieve memory: {count} catatan dimuat dari memories/{sessionId}.md");
        return text;
    }

    public static string Read() => File.Exists(FilePath) ? File.ReadAllText(FilePath) : "";

    public static IEnumerable<string> AllSessions() =>
        Directory.Exists(Folder) ? Directory.GetFiles(Folder, "*.md").Select(f => Path.GetFileNameWithoutExtension(f)) : [];

    public static AITool Tool => AIFunctionFactory.Create(Remember, "remember");

    [Description("Menyimpan hal penting ke memori jangka panjang (preferensi user, fakta proyek, keputusan, to-do) agar diingat di sesi berikutnya.")]
    static string Remember([Description("Catatan singkat yang perlu diingat")] string note)
    {
        Directory.CreateDirectory(Folder);
        File.AppendAllText(FilePath, $"- [{DateTime.Now:yyyy-MM-dd HH:mm}] {note.ReplaceLineEndings(" ")}\n");
        Ui.Memory($"Memori disimpan ke memories/{SessionId}.md: {note}");
        return "Tersimpan di memori.";
    }
}
#endregion
