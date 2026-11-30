// =====================================================================================
//  Demo Agent Harness #2: Microsoft.Extensions.AI (tanpa framework agent)
//
//  Fitur sama dengan demo #1, tapi semuanya dibangun langsung di atas IChatClient:
//  - "agent"      = IChatClient + system prompt + daftar tools
//  - tool calling = ChatClientBuilder.UseFunctionInvocation()
//  - sub-agent    = AIFunction yang di dalamnya memanggil IChatClient lain
//
//  Jalankan:  dotnet run                → session "default"
//             dotnet run -- proyek-a    → session "proyek-a" (memori dimuat ulang)
// =====================================================================================
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.AI;
using Spectre.Console;

Console.OutputEncoding = Encoding.UTF8;
Ui.Banner("Agent Harness", "Microsoft.Extensions.AI");

#region Startup: model, memori, skills, MCP
var models = Config.Models();
var currentModel = models.FirstOrDefault(m => m.ToString() == Config.Get("DefaultModel")) ?? models[0];

string memory = Memory.Load(args.FirstOrDefault() ?? "default");
Skills.Load();
await Mcp.ConnectAllAsync();

var history = new List<ChatMessage>();   // riwayat chat (tanpa system prompt) supaya bisa di-compact
IChatClient chatClient = null!;          // client "polos", dipakai untuk compaction
IChatClient agent = null!;               // client + tool calling = agent utama
ChatOptions agentOptions = null!;        // daftar tools untuk agent utama
BuildAgent();
#endregion

#region Main loop: baca input → slash command atau kirim ke model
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
        // System prompt + riwayat → model. Tool dipanggil otomatis oleh FunctionInvokingChatClient.
        List<ChatMessage> messages = [new(ChatRole.System, Instructions()), .. history];

        AnsiConsole.Markup("[bold mediumpurple1]Agent ›[/] ");
        var updates = new List<ChatResponseUpdate>();
        await foreach (var update in agent.GetStreamingResponseAsync(messages, agentOptions))
        {
            Ui.Stream(update.Text);
            updates.Add(update);
        }
        Ui.EndLine();

        // Simpan semua pesan (termasuk tool call & hasilnya) ke riwayat.
        history.AddMessages(updates);
        Ui.Info($"konteks ≈{Compaction.EstimateTokens(history)} / {Compaction.MaxTokens} token");
    }
    catch (Exception ex)
    {
        history.RemoveAt(history.Count - 1);
        Ui.Error(ex.Message);
    }
}
#endregion

#region Fitur: Agent & sub-agents (Microsoft.Extensions.AI)
void BuildAgent()
{
    chatClient = Config.CreateChatClient(currentModel);
    agent = WithToolCalling(chatClient, "main");

    // Sub-agent = fungsi biasa yang di dalamnya menjalankan "chat" terpisah
    // dengan instruksi & tools sendiri. Agent utama melihatnya sebagai tool.
    AIFunction researcher = CreateSubAgent("researcher",
        "Sub-agent peneliti: mencari & merangkum informasi terbaru dari internet.",
        "Kamu peneliti. Cari di internet, bandingkan beberapa sumber, lalu tulis rangkuman singkat beserta URL sumber.",
        Tools.Web());

    AIFunction coder = CreateSubAgent("coder",
        "Sub-agent programmer: menulis kode, mengelola file/folder, dan menjalankan command.",
        "Kamu programmer .NET senior. Kerjakan tugas coding memakai tool file & terminal, lalu laporkan hasilnya dengan singkat.",
        [.. Tools.Files(), .. Tools.Shell()]);

    AIFunction designer = CreateSubAgent("designer",
        "Sub-agent desainer: membuat gambar dari deskripsi.",
        "Kamu desainer visual. Ubah permintaan menjadi prompt gambar bahasa Inggris yang detail, buat gambarnya, lalu laporkan lokasi file.",
        Tools.Image());

    Ui.SubAgentNames.Clear();
    Ui.SubAgentNames.UnionWith(["researcher", "coder", "designer"]);

    agentOptions = new ChatOptions
    {
        Tools =
        [
            .. Tools.Web(), .. Tools.Shell(), .. Tools.Files(), .. Tools.Image(),
            Memory.Tool, Skills.Tool, .. Mcp.Tools,
            researcher, coder, designer,
        ],
    };
}

// Membungkus IChatClient dengan FunctionInvokingChatClient (tool calling otomatis).
// FunctionInvoker dipakai sebagai "middleware" untuk mencatat setiap pemanggilan tool.
IChatClient WithToolCalling(IChatClient inner, string agentName) =>
    new ChatClientBuilder(inner)
        .UseFunctionInvocation(configure: f => f.FunctionInvoker = (context, ct) => LogToolCallAsync(agentName, context, ct))
        .Build();

AIFunction CreateSubAgent(string name, string description, string instructions, List<AITool> tools)
{
    IChatClient subAgent = WithToolCalling(chatClient, name);

    return AIFunctionFactory.Create(
        async ([Description("Tugas lengkap & jelas untuk sub-agent")] string task, CancellationToken ct) =>
        {
            var response = await subAgent.GetResponseAsync(
                [new(ChatRole.System, instructions), new(ChatRole.User, task)],
                new ChatOptions { Tools = tools }, ct);
            return response.Text;
        },
        name, description);
}

async ValueTask<object?> LogToolCallAsync(string agentName, FunctionInvocationContext context, CancellationToken ct)
{
    Ui.ToolCall(agentName, context.Function.Name, context.Arguments);
    var stopwatch = Stopwatch.StartNew();
    object? result = await context.Function.InvokeAsync(context.Arguments, ct);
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
            BuildAgent();
            Ui.Info($"Model aktif: {currentModel}");
            break;

        case "/mcp":
            if (arg == "connect")
            {
                await Mcp.ConnectAllAsync();
                BuildAgent();   // tools dibuat ulang supaya memakai tool MCP terbaru
            }
            Mcp.ShowStatus();
            break;

        case "/session":
            string id = arg.Length > 0 ? arg : AnsiConsole.Prompt(new TextPrompt<string>("Session id:")
                .DefaultValue(Memory.SessionId));
            memory = Memory.Load(id);
            history.Clear();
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
            // tidak perlu rebuild: Instructions() dibaca ulang setiap kali mengirim pesan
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
