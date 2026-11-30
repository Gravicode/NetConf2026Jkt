// =====================================================================================
//  Demo Agent Harness #3: Semantic Kernel
//
//  Fitur sama dengan demo #1 & #2, dengan konsep khas Semantic Kernel:
//  - Kernel                         = "wadah" berisi chat service + plugins (tools)
//  - FunctionChoiceBehavior.Auto()  = model boleh memanggil fungsi kernel secara otomatis
//  - IAutoFunctionInvocationFilter  = "middleware" untuk mencatat setiap tool call
//  - Sub-agent                      = KernelFunction yang menjalankan Kernel lain
//
//  Jalankan:  dotnet run                → session "default"
//             dotnet run -- proyek-a    → session "proyek-a" (memori dimuat ulang)
// =====================================================================================
using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.AI;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using Spectre.Console;

Console.OutputEncoding = Encoding.UTF8;
Ui.Banner("Agent Harness", "Semantic Kernel");

#region Startup: model, memori, skills, MCP
var models = Config.Models();
var currentModel = models.FirstOrDefault(m => m.ToString() == Config.Get("DefaultModel")) ?? models[0];

string memory = Memory.Load(args.FirstOrDefault() ?? "default");
Skills.Load();
await Mcp.ConnectAllAsync();

var history = new ChatHistory();   // riwayat chat (tanpa system prompt) supaya bisa di-compact
Kernel kernel = null!;
IChatCompletionService chat = null!;

// Izinkan model memanggil fungsi (tools) di kernel secara otomatis.
var settings = new OpenAIPromptExecutionSettings { FunctionChoiceBehavior = FunctionChoiceBehavior.Auto() };
BuildAgent();
#endregion

#region Main loop: baca input → slash command atau kirim ke kernel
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
    await Compaction.CompactIfNeededAsync(history, chat);
    history.AddUserMessage(input);

    try
    {
        // System prompt + riwayat. Selama berjalan, SK menambahkan pesan tool call & hasilnya ke "messages".
        var messages = new ChatHistory(Instructions());
        messages.AddRange(history);

        AnsiConsole.Markup("[bold mediumpurple1]Agent ›[/] ");
        var answer = new StringBuilder();
        await foreach (var chunk in chat.GetStreamingChatMessageContentsAsync(messages, settings, kernel))
        {
            Ui.Stream(chunk.Content);
            answer.Append(chunk.Content);
        }
        Ui.EndLine();

        // Simpan pesan baru (tool call, hasil tool) + jawaban akhir ke riwayat.
        history.AddRange(messages.Skip(1 + history.Count));
        history.AddAssistantMessage(answer.ToString());
        Ui.Info($"konteks ≈{Compaction.EstimateTokens(history)} / {Compaction.MaxTokens} token");
    }
    catch (Exception ex)
    {
        history.RemoveAt(history.Count - 1);
        Ui.Error(ex.Message);
    }
}
#endregion

#region Fitur: Kernel, plugins & sub-agents (Semantic Kernel)
void BuildAgent()
{
    // Sub-agent = KernelFunction yang di dalamnya menjalankan Kernel lain
    // dengan instruksi & tools sendiri. Kernel utama melihatnya sebagai fungsi biasa.
    KernelFunction researcher = CreateSubAgent("researcher",
        "Sub-agent peneliti: mencari & merangkum informasi terbaru dari internet.",
        "Kamu peneliti. Cari di internet, bandingkan beberapa sumber, lalu tulis rangkuman singkat beserta URL sumber.",
        Tools.Web());

    KernelFunction coder = CreateSubAgent("coder",
        "Sub-agent programmer: menulis kode, mengelola file/folder, dan menjalankan command.",
        "Kamu programmer .NET senior. Kerjakan tugas coding memakai tool file & terminal, lalu laporkan hasilnya dengan singkat.",
        [.. Tools.Files(), .. Tools.Shell()]);

    KernelFunction designer = CreateSubAgent("designer",
        "Sub-agent desainer: membuat gambar dari deskripsi.",
        "Kamu desainer visual. Ubah permintaan menjadi prompt gambar bahasa Inggris yang detail, buat gambarnya, lalu laporkan lokasi file.",
        Tools.Image());

    Ui.SubAgentNames.Clear();
    Ui.SubAgentNames.UnionWith(["researcher", "coder", "designer"]);

    kernel = CreateKernel("main",
        [.. Tools.Web(), .. Tools.Shell(), .. Tools.Files(), .. Tools.Image(), Memory.Tool, Skills.Tool, .. Mcp.Tools]);
    kernel.Plugins.AddFromFunctions("agents", [researcher, coder, designer]);
    chat = kernel.GetRequiredService<IChatCompletionService>();
}

Kernel CreateKernel(string agentName, IEnumerable<AITool> tools)
{
    var builder = Kernel.CreateBuilder();
    builder.AddOpenAIChatCompletion(currentModel.Model, Config.CreateOpenAIClient(currentModel));
    Kernel k = builder.Build();

    // Tool dari file bersama (Tools.cs, MCP, dll.) berupa AIFunction → ubah jadi KernelFunction.
    k.Plugins.AddFromFunctions("tools", tools.OfType<AIFunction>().Select(f => f.AsKernelFunction()));

    // Filter = middleware SK: dipanggil setiap kali model memanggil fungsi.
    k.AutoFunctionInvocationFilters.Add(new ToolLogFilter(agentName));
    return k;
}

KernelFunction CreateSubAgent(string name, string description, string instructions, List<AITool> tools)
{
    Kernel subKernel = CreateKernel(name, tools);
    var subChat = subKernel.GetRequiredService<IChatCompletionService>();

    return KernelFunctionFactory.CreateFromMethod(
        async (string task) =>
        {
            var subHistory = new ChatHistory(instructions);
            subHistory.AddUserMessage(task);
            var result = await subChat.GetChatMessageContentAsync(subHistory, settings, subKernel);
            return result.Content ?? "";
        },
        functionName: name, description: description);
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
                BuildAgent();   // kernel dibuat ulang supaya memakai tool MCP terbaru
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
            await Compaction.CompactIfNeededAsync(history, chat, force: true);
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

#region Fitur: Log tool call (IAutoFunctionInvocationFilter)
// Dipanggil SK setiap kali model memanggil fungsi: log sebelum & sesudah fungsi dijalankan.
class ToolLogFilter(string agentName) : IAutoFunctionInvocationFilter
{
    public async Task OnAutoFunctionInvocationAsync(AutoFunctionInvocationContext context, Func<AutoFunctionInvocationContext, Task> next)
    {
        Ui.ToolCall(agentName, context.Function.Name, context.Arguments);
        var stopwatch = Stopwatch.StartNew();
        await next(context);
        Ui.ToolResult(context.Function.Name, context.Result.GetValue<object>(), stopwatch.Elapsed);
    }
}
#endregion
