using Microsoft.Extensions.AI;

#region Fitur: Compaction (meringkas riwayat chat saat konteks hampir penuh)
// Cara kerjanya sederhana:
// 1. Perkirakan jumlah token riwayat chat (±4 karakter = 1 token).
// 2. Jika melewati 80% dari MaxTokens, pesan-pesan lama diringkas oleh model.
// 3. Pesan lama diganti dengan SATU pesan ringkasan; percakapan terakhir tetap utuh.
static class Compaction
{
    public static int MaxTokens { get; set; } = int.Parse(Config.Get("Context.MaxTokens", "12000"));

    public static int EstimateTokens(IEnumerable<ChatMessage> messages) =>
        messages.Sum(m => m.Contents.Sum(c => c switch
        {
            TextContent t => t.Text.Length,
            FunctionCallContent call => call.Name.Length + Ui.Short(call.Arguments, int.MaxValue).Length,
            FunctionResultContent result => Ui.Short(result.Result, int.MaxValue).Length,
            _ => 100,
        })) / 4;

    public static async Task CompactIfNeededAsync(List<ChatMessage> history, IChatClient chatClient, bool force = false)
    {
        int before = EstimateTokens(history);
        if (!force && before < MaxTokens * 0.8) return;

        // Pertahankan giliran terakhir (mulai dari pesan user terakhir) supaya pasangan
        // tool-call / tool-result tidak terpotong. Sisanya diringkas.
        int keepFrom = history.FindLastIndex(m => m.Role == ChatRole.User);
        if (keepFrom <= 0) keepFrom = history.Count;
        var oldMessages = history.Take(keepFrom).ToList();
        if (oldMessages.Count < 2) { Ui.Compaction("Belum ada yang bisa diringkas."); return; }

        Ui.Compaction($"Compaction dimulai: konteks ≈{before} token (batas {MaxTokens}), meringkas {oldMessages.Count} pesan lama...");

        string transcript = string.Join("\n", oldMessages.Select(m =>
            $"{m.Role}: {Ui.Short(string.Join(" ", m.Contents.Select(Describe)), 2000)}"));

        var summary = await chatClient.GetResponseAsync(
        [
            new(ChatRole.System, "Ringkas percakapan berikut secara padat. Pertahankan fakta penting, keputusan, nama file/path, hasil tool, dan tugas yang belum selesai."),
            new(ChatRole.User, transcript),
        ]);

        history.RemoveRange(0, keepFrom);
        history.Insert(0, new ChatMessage(ChatRole.System, "Ringkasan percakapan sebelumnya:\n" + summary.Text));

        Ui.Compaction($"Compaction selesai: ≈{before} → ≈{EstimateTokens(history)} token.");
    }

    static string Describe(AIContent content) => content switch
    {
        TextContent t => t.Text,
        FunctionCallContent call => $"[memanggil {call.Name}({Ui.Short(call.Arguments, 300)})]",
        FunctionResultContent result => $"[hasil: {Ui.Short(result.Result, 500)}]",
        _ => "",
    };
}
#endregion
