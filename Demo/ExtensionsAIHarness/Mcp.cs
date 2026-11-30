using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Client;
using Spectre.Console;

#region Fitur: MCP (Model Context Protocol) dari mcp.json
// mcp.json diletakkan di samping executable, formatnya sama dengan Claude / VS Code:
// {
//   "mcpServers": {
//     "microsoft-learn": { "url": "https://learn.microsoft.com/api/mcp" },           ← server HTTP
//     "everything":      { "command": "npx", "args": ["-y", "@modelcontextprotocol/server-everything"] }  ← server stdio
//   }
// }
// Tool dari setiap server MCP sudah berupa AIFunction, jadi bisa langsung diberikan ke agent.
static class Mcp
{
    public record Server(string Name, string Type, string Status, McpClient? Client, List<AITool> Tools);

    public static List<Server> Servers { get; } = [];

    public static IEnumerable<AITool> Tools => Servers.SelectMany(s => s.Tools);

    static string ConfigPath => Path.Combine(AppContext.BaseDirectory, "mcp.json");

    static readonly HashSet<string> usedNames = [];

    public static async Task ConnectAllAsync()
    {
        // Putuskan koneksi lama dulu (dipakai juga untuk reconnect).
        foreach (var old in Servers.Where(s => s.Client is not null)) await old.Client!.DisposeAsync();
        Servers.Clear();
        usedNames.Clear();

        if (!File.Exists(ConfigPath)) { Ui.Mcp("mcp.json tidak ditemukan, MCP dilewati."); return; }

        using var json = JsonDocument.Parse(File.ReadAllText(ConfigPath));
        foreach (var entry in json.RootElement.GetProperty("mcpServers").EnumerateObject())
        {
            string name = entry.Name;
            var cfg = entry.Value;
            bool isHttp = cfg.TryGetProperty("url", out var url);
            string type = isHttp ? "http" : "stdio";

            if (cfg.TryGetProperty("disabled", out var disabled) && disabled.GetBoolean())
            {
                Servers.Add(new(name, type, "nonaktif", null, []));
                continue;
            }

            try
            {
                Ui.Mcp($"Menghubungkan MCP '{name}' ({type})...");
                IClientTransport transport = isHttp
                    ? new HttpClientTransport(new() { Name = name, Endpoint = new Uri(url.GetString()!) })
                    : new StdioClientTransport(new()
                    {
                        Name = name,
                        Command = cfg.GetProperty("command").GetString()!,
                        Arguments = cfg.TryGetProperty("args", out var args) ? args.EnumerateArray().Select(a => a.GetString()!).ToList() : [],
                        EnvironmentVariables = cfg.TryGetProperty("env", out var env)
                            ? env.EnumerateObject().ToDictionary(e => e.Name, e => (string?)e.Value.GetString())
                            : new Dictionary<string, string?>(),
                    });

                var client = await McpClient.CreateAsync(transport);
                // Nama tool diberi awalan nama server supaya tidak bentrok antar server / dengan tool bawaan.
                var tools = (await client.ListToolsAsync()).Select(t => t.WithName(SafeToolName(name, t.Name))).ToList();
                Servers.Add(new(name, type, "terhubung", client, [.. tools]));
                Ui.Mcp($"MCP '{name}' terhubung: {tools.Count} tool ({string.Join(", ", tools.Select(t => t.Name))})");
            }
            catch (Exception ex)
            {
                Servers.Add(new(name, type, "gagal: " + Ui.Short(ex.Message, 60), null, []));
                Ui.Error($"MCP '{name}' gagal terhubung: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Membuat nama tool yang aman & unik: "&lt;server&gt;_&lt;tool&gt;".
    /// - Hanya huruf, angka, dan "_" (Semantic Kernel menolak "-" atau "." di nama fungsi).
    /// - Maksimal 64 karakter (batas nama tool di OpenAI).
    /// - Jika masih kembar, ditambah akhiran _2, _3, dst.
    /// </summary>
    static string SafeToolName(string server, string tool)
    {
        string name = Regex.Replace($"{server}_{tool}", "[^A-Za-z0-9_]", "_");
        if (name.Length > 60) name = name[..60];

        string unique = name;
        for (int i = 2; !usedNames.Add(unique); i++) unique = $"{name}_{i}";
        return unique;
    }

    public static void ShowStatus()
    {
        var table = new Table().Border(TableBorder.Rounded).Title("[deepskyblue1]Server MCP[/] [grey](mcp.json)[/]");
        table.AddColumns("Server", "Tipe", "Status", "Tools");
        foreach (var s in Servers)
            table.AddRow(s.Name, s.Type, s.Client is null ? $"[red]{Markup.Escape(s.Status)}[/]" : "[green]terhubung[/]",
                Markup.Escape(string.Join(", ", s.Tools.Select(t => t.Name))));
        AnsiConsole.Write(table);
    }
}
#endregion
