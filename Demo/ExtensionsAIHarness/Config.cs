using System.ClientModel;
using System.ClientModel.Primitives;
using System.Configuration;
using Microsoft.Extensions.AI;
using OpenAI;

#region Fitur: Konfigurasi & pilihan model (App.config)
// Semua API key, endpoint, dan daftar model dibaca dari App.config.
// Saat build, App.config otomatis disalin menjadi "<NamaApp>.dll.config" di samping executable.
//
// Ketiga provider (Azure OpenAI, DeepSeek, Anthropic) punya endpoint yang kompatibel dengan OpenAI,
// jadi cukup SATU cara untuk membuat IChatClient: OpenAI SDK + endpoint yang berbeda.
static class Config
{
    public static string Get(string key, string fallback = "") =>
        ConfigurationManager.AppSettings[key] is { Length: > 0 } value ? value : fallback;

    public record ModelInfo(string Provider, string Model)
    {
        public override string ToString() => $"{Provider} / {Model}";
    }

    #region Fitur: Persona / system prompt agent
    // Persona = bagian awal system prompt yang menentukan "karakter" agent.
    // Nilai awal dari App.config (key "Agent.Persona"), bisa diganti saat runtime lewat /persona.
    public const string DefaultPersona =
        "Kamu adalah asisten developer yang ramah dalam demo .NET Conf 2026 Jakarta. Jawab dalam bahasa yang dipakai user, singkat dan jelas.";

    public static string PersonaFromConfig => Get("Agent.Persona", DefaultPersona);

    public static string Persona { get; set; } = PersonaFromConfig;
    #endregion

    static readonly string[] Providers = ["Azure", "DeepSeek", "Anthropic"];

    /// <summary>Daftar semua model dari App.config, misalnya "Azure / gpt-5-mini".</summary>
    public static List<ModelInfo> Models() =>
        Providers.SelectMany(provider => Get($"{provider}.Models")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(model => new ModelInfo(provider, model)))
            .ToList();

    /// <summary>Membuat IChatClient (abstraksi Microsoft.Extensions.AI) untuk model yang dipilih.</summary>
    public static IChatClient CreateChatClient(ModelInfo info) =>
        CreateOpenAIClient(info).GetChatClient(info.Model).AsIChatClient();

    /// <summary>Membuat OpenAIClient yang diarahkan ke endpoint provider (Azure / DeepSeek / Anthropic).</summary>
    public static OpenAIClient CreateOpenAIClient(ModelInfo info)
    {
        var options = new OpenAIClientOptions { Endpoint = new Uri(Get($"{info.Provider}.Endpoint")) };

        // Anthropic: API key yang tidak terikat workspace butuh header tambahan.
        if (Get($"{info.Provider}.WorkspaceId") is { Length: > 0 } workspace)
        {
            var http = new HttpClient();
            http.DefaultRequestHeaders.Add("anthropic-workspace-id", workspace);
            options.Transport = new HttpClientPipelineTransport(http);
        }

        return new OpenAIClient(new ApiKeyCredential(Get($"{info.Provider}.ApiKey")), options);
    }
}
#endregion
