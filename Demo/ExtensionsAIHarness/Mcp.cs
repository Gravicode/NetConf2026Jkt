using System.Text.Json;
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

    public static async Task ConnectAllAsync()
    {
        // Putuskan koneksi lama dulu (dipakai juga untuk reconnect).
        foreach (var old in Servers.Where(s => s.Client is not null)) await old.Client!.DisposeAsync();
        Servers.Clear();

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
                var tools = await client.ListToolsAsync();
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
