using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;

#region Fitur: Compaction (meringkas ChatHistory saat konteks hampir penuh)
// Versi Semantic Kernel: logikanya sama dengan demo lain, hanya tipe datanya ChatHistory.
// 1. Perkirakan jumlah token riwayat chat (±4 karakter = 1 token).
// 2. Jika melewati 80% dari MaxTokens, pesan-pesan lama diringkas oleh model.
// 3. Pesan lama diganti dengan SATU pesan ringkasan; percakapan terakhir tetap utuh.
static class Compaction
{
    public static int MaxTokens { get; set; } = int.Parse(Config.Get("Context.MaxTokens", "12000"));

    public static int EstimateTokens(ChatHistory history) =>
        history.Sum(m => m.Items.Sum(item => Describe(item).Length)) / 4;

    public static async Task CompactIfNeededAsync(ChatHistory history, IChatCompletionService chat, bool force = false)
    {
        int before = EstimateTokens(history);
        if (!force && before < MaxTokens * 0.8) return;

        // Pertahankan giliran terakhir (mulai dari pesan user terakhir) supaya pasangan
        // tool-call / tool-result tidak terpotong. Sisanya diringkas.
        int keepFrom = history.ToList().FindLastIndex(m => m.Role == AuthorRole.User);
        if (keepFrom <= 0) keepFrom = history.Count;
        var oldMessages = history.Take(keepFrom).ToList();
        if (oldMessages.Count < 2) { Ui.Compaction("Belum ada yang bisa diringkas."); return; }

        Ui.Compaction($"Compaction dimulai: konteks ≈{before} token (batas {MaxTokens}), meringkas {oldMessages.Count} pesan lama...");

        string transcript = string.Join("\n", oldMessages.Select(m =>
            $"{m.Role}: {Ui.Short(string.Join(" ", m.Items.Select(Describe)), 2000)}"));

        var request = new ChatHistory("Ringkas percakapan berikut secara padat. Pertahankan fakta penting, keputusan, nama file/path, hasil tool, dan tugas yang belum selesai.");
        request.AddUserMessage(transcript);
        var summary = await chat.GetChatMessageContentAsync(request);

        history.RemoveRange(0, keepFrom);
        history.Insert(0, new ChatMessageContent(AuthorRole.System, "Ringkasan percakapan sebelumnya:\n" + summary.Content));

        Ui.Compaction($"Compaction selesai: ≈{before} → ≈{EstimateTokens(history)} token.");
    }

    static string Describe(KernelContent content) => content switch
    {
        TextContent t => t.Text ?? "",
        FunctionCallContent call => $"[memanggil {call.FunctionName}({Ui.Short(call.Arguments, 300)})]",
        FunctionResultContent result => $"[hasil: {Ui.Short(result.Result, 500)}]",
        _ => "",
    };
}
#endregion
