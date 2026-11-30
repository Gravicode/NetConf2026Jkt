// =====================================================================================
//  Demo Agent Harness #1: Microsoft Agent Framework (Microsoft.Agents.AI)
//
//  Fitur: tool calling (web/Tavily, shell, file & folder, image), sub-agents,
//         memories per session, skills (Claude/Codex), MCP dari mcp.json,
//         compaction konteks, dan slash command (/model, /mcp, /session, ...).
//
//  Jalankan:  dotnet run                → session "default"
//             dotnet run -- proyek-a    → session "proyek-a" (memori dimuat ulang)
// =====================================================================================
using System.Diagnostics;
using System.Text;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Spectre.Console;

Console.OutputEncoding = Encoding.UTF8;
Ui.Banner("Agent Harness", "Microsoft Agent Framework");

#region Startup: model, memori, skills, MCP
var models = Config.Models();
var currentModel = models.FirstOrDefault(m => m.ToString() == Config.Get("DefaultModel")) ?? models[0];

string memory = Memory.Load(args.FirstOrDefault() ?? "default");
Skills.Load();
await Mcp.ConnectAllAsync();

var history = new List<ChatMessage>();   // riwayat chat dikelola sendiri supaya bisa di-compact
IChatClient chatClient = null!;
AIAgent agent = BuildAgent();
#endregion

#region Main loop: baca input → slash command atau kirim ke agent
while (true)
{
    AnsiConsole.WriteLine();
    string input = Ui.Ask($"[bold green]{Memory.SessionId}[/] [grey]({currentModel})[/] ›").Trim();
    if (input.Length == 0) continue;

    if (input.StartsWith('/'))
    {
        if (!await HandleCommandAsync(input)) break;
        continue;
    }

    // Ringkas riwayat dulu jika konteks hampir penuh.
    await Compaction.CompactIfNeededAsync(history, chatClient);
    history.Add(new ChatMessage(ChatRole.User, input));

    try
    {
        // Streaming jawaban; tool call / sub-agent tercatat oleh middleware LogToolCallAsync.
        AnsiConsole.Markup("[bold mediumpurple1]Agent ›[/] ");
        var updates = new List<AgentResponseUpdate>();
        await foreach (var update in agent.RunStreamingAsync(history))
        {
            Ui.Stream(update.Text);
            updates.Add(update);
        }
        Ui.EndLine();

        // Simpan semua pesan (termasuk tool call & hasilnya) ke riwayat.
        history.AddRange(updates.ToAgentResponse().Messages);
        Ui.Info($"konteks ≈{Compaction.EstimateTokens(history)} / {Compaction.MaxTokens} token");
    }
    catch (Exception ex)
    {
        history.RemoveAt(history.Count - 1);
        Ui.Error(ex.Message);
    }
}
#endregion

#region Fitur: Agent & sub-agents (Microsoft Agent Framework)
AIAgent BuildAgent()
{
    chatClient = Config.CreateChatClient(currentModel);

    // Sub-agent = agent biasa dengan instruksi & tool sendiri.
    // .AsAIFunction() mengubah agent menjadi "tool" yang bisa dipanggil agent utama → delegasi tugas.
    AIAgent researcher = CreateAgent("researcher",
        "Sub-agent peneliti: mencari & merangkum informasi terbaru dari internet.",
        "Kamu peneliti. Cari di internet, bandingkan beberapa sumber, lalu tulis rangkuman singkat beserta URL sumber.",
        Tools.Web());

    AIAgent coder = CreateAgent("coder",
        "Sub-agent programmer: menulis kode, mengelola file/folder, dan menjalankan command.",
        "Kamu programmer .NET senior. Kerjakan tugas coding memakai tool file & terminal, lalu laporkan hasilnya dengan singkat.",
        [.. Tools.Files(), .. Tools.Shell()]);

    AIAgent designer = CreateAgent("designer",
        "Sub-agent desainer: membuat gambar dari deskripsi.",
        "Kamu desainer visual. Ubah permintaan menjadi prompt gambar bahasa Inggris yang detail, buat gambarnya, lalu laporkan lokasi file.",
        Tools.Image());

    Ui.SubAgentNames.Clear();
    Ui.SubAgentNames.UnionWith(["researcher", "coder", "designer"]);

    List<AITool> tools =
    [
        .. Tools.Web(), .. Tools.Shell(), .. Tools.Files(), .. Tools.Image(),
        Memory.Tool, Skills.Tool, .. Mcp.Tools,
        researcher.AsAIFunction(), coder.AsAIFunction(), designer.AsAIFunction(),
    ];

    return CreateAgent("main", "Agent utama", Instructions(), tools);
}

AIAgent CreateAgent(string name, string description, string instructions, List<AITool> tools) =>
    chatClient
        .AsAIAgent(instructions: instructions, name: name, description: description, tools: tools)
        .AsBuilder()
        .Use(LogToolCallAsync)   // middleware: dipanggil setiap kali agent memanggil tool
        .Build();

// Middleware function-calling: log sebelum & sesudah tool / sub-agent dijalankan.
async ValueTask<object?> LogToolCallAsync(AIAgent caller, FunctionInvocationContext context,
    Func<FunctionInvocationContext, CancellationToken, ValueTask<object?>> next, CancellationToken ct)
{
    Ui.ToolCall(caller.Name ?? "agent", context.Function.Name, context.Arguments);
    var stopwatch = Stopwatch.StartNew();
    object? result = await next(context, ct);
    Ui.ToolResult(context.Function.Name, result, stopwatch.Elapsed);
    return result;
}

string Instructions() => $"""
    {Config.Persona}

    Waktu sekarang: {DateTime.Now:dddd, dd MMMM yyyy HH:mm}. Folder kerja: {Environment.CurrentDirectory}

    - Gunakan tool bila perlu (web_search, run_command, file & folder, generate_image).
    - Untuk tugas besar, delegasikan ke sub-agent: researcher (riset internet), coder (kode/file/terminal), designer (gambar).
      Tugas yang tidak saling bergantung boleh didelegasikan ke beberapa sub-agent.
    - Simpan hal penting (preferensi user, fakta proyek, keputusan) dengan tool remember.
    - Jika tugas cocok dengan salah satu skill di bawah, panggil load_skill dulu untuk membaca instruksinya.

    ## Skills tersedia
    {Skills.Catalog()}

    ## Memori dari sesi '{Memory.SessionId}'
    {(memory.Length > 0 ? memory : "(kosong)")}
    """;
#endregion

#region Fitur: Slash commands
async Task<bool> HandleCommandAsync(string input)
{
    string[] parts = input.Split(' ', 2, StringSplitOptions.TrimEntries);
    string arg = parts.Length > 1 ? parts[1] : "";

    switch (parts[0].ToLower())
    {
        case "/help":
            var help = new Table().Border(TableBorder.Rounded).AddColumns("Perintah", "Keterangan");
            help.AddRow("/model [[nama]]", "Pilih model (Azure OpenAI, DeepSeek, Anthropic)");
            help.AddRow("/mcp", "Cek status server MCP · [grey]/mcp connect[/] untuk (re)connect");
            help.AddRow("/session [[id]]", "Pindah / load session id tertentu beserta memorinya");
            help.AddRow("/memory", "Tampilkan memori session saat ini");
            help.AddRow("/skills", "Daftar skill yang dimuat");
            help.AddRow("/compact", "Paksa compaction riwayat chat sekarang");
            help.AddRow("/maxtokens <n>", "Atur batas token konteks untuk compaction");
            help.AddRow("/persona [[teks]]", "Lihat / ganti persona (system prompt) agent · [grey]/persona reset[/] kembali ke App.config");
            help.AddRow("/clear", "Hapus riwayat chat (memori tetap)");
            help.AddRow("/exit", "Keluar");
            AnsiConsole.Write(help);
            break;

        case "/model":
            // "/model" → menu pilihan, "/model sonnet" → langsung pilih model yang namanya cocok
            currentModel = arg.Length > 0
                ? models.FirstOrDefault(m => m.ToString().Contains(arg, StringComparison.OrdinalIgnoreCase)) ?? currentModel
                : AnsiConsole.Prompt(new SelectionPrompt<Config.ModelInfo>().Title("Pilih [gold1]model[/]:").AddChoices(models));
            agent = BuildAgent();
            Ui.Info($"Model aktif: {currentModel}");
            break;

        case "/mcp":
            if (arg == "connect")
            {
                await Mcp.ConnectAllAsync();
                agent = BuildAgent();   // agent dibuat ulang supaya memakai tool MCP terbaru
            }
            Mcp.ShowStatus();
            break;

        case "/session":
            string id = arg.Length > 0 ? arg : AnsiConsole.Prompt(new TextPrompt<string>("Session id:")
                .DefaultValue(Memory.SessionId));
            memory = Memory.Load(id);
            history.Clear();
            agent = BuildAgent();
            Ui.Info($"Session aktif: {id} (sesi tersimpan: {string.Join(", ", Memory.AllSessions())})");
            break;

        case "/memory":
            AnsiConsole.Write(new Panel(Markup.Escape(Memory.Read() is { Length: > 0 } m ? m : "(kosong)"))
                .Header($"Memori: {Memory.SessionId}").BorderColor(Color.SpringGreen2));
            break;

        case "/skills":
            var table = new Table().Border(TableBorder.Rounded).AddColumns("Skill", "Deskripsi");
            foreach (var s in Skills.All) table.AddRow(Markup.Escape(s.Name), Markup.Escape(Ui.Short(s.Description, 90)));
            AnsiConsole.Write(table);
            break;

        case "/compact":
            await Compaction.CompactIfNeededAsync(history, chatClient, force: true);
            break;

        case "/maxtokens":
            if (int.TryParse(arg, out int max)) Compaction.MaxTokens = max;
            Ui.Info($"Batas konteks: {Compaction.MaxTokens} token (compaction otomatis di 80%)");
            break;

        case "/persona":
            // "/persona" → tampilkan, "/persona <teks>" → ganti, "/persona reset" → kembali ke App.config
            if (arg.Equals("reset", StringComparison.OrdinalIgnoreCase)) Config.Persona = Config.PersonaFromConfig;
            else if (arg.Length > 0) Config.Persona = arg;
            agent = BuildAgent();   // instruksi agent dibuat ulang dengan persona baru
            AnsiConsole.Write(new Panel(Markup.Escape(Config.Persona)).Header("Persona agent").BorderColor(Color.Plum2));
            break;

        case "/clear":
            history.Clear();
            Ui.Info("Riwayat chat dihapus.");
            break;

        case "/exit":
            return false;

        default:
            Ui.Error("Perintah tidak dikenal. Ketik /help.");
            break;
    }
    return true;
}
#endregion
