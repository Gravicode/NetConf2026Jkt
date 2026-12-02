using System.Configuration;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DecisionDemo;

#region Hasil keputusan
/// <summary>Satu jawaban dari model. Hanya satu dari Choice / Score / Noul yang terisi, sesuai Type.</summary>
public record Answer(
    string Name,
    string Type,                                // "choice" | "score" | "noul"
    string? Choice,                             // choice: opsi terpilih
    double? Score,                              // score: rata-rata tertimbang indeks level (boleh di antara level)
    double? Noul,                               // noul: probabilitas "benar" (0..1)
    double? Confidence,
    IReadOnlyDictionary<string, double> Probabilities,
    IReadOnlyDictionary<string, string> Legend) // score: indeks level -> label
{
    /// <summary>
    /// score: indeks level terdekat dengan skor. Bukan level berprobabilitas tertinggi, karena
    /// saat model ragu (probabilitas tersebar) level itu bisa jauh dari skor rata-ratanya.
    /// </summary>
    public int Level => Math.Clamp((int)Math.Round(Score ?? 0, MidpointRounding.AwayFromZero), 0, Math.Max(0, Legend.Count - 1));
}

public record DecisionResult(
    IReadOnlyList<Answer> Answers, int InputTokens, int OutputTokens, TimeSpan Elapsed, string RequestJson, string ResponseJson);
#endregion

/// <summary>
/// Klien HTTP minimal untuk Microsoft-Decision-1.1 di Microsoft Foundry.
/// Bukan chat completions: endpoint-nya khusus, yaitu POST {resource}/providers/microsoft/v1/systemone
/// dengan body { model, state, questions, assets? }.
/// </summary>
public sealed class DecisionClient
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };
    static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true };

    readonly string _url, _key, _deployment;

    public DecisionClient(string endpoint, string apiKey, string deployment)
    {
        // Endpoint di portal kadang diakhiri "/models"; API Decision ada di root resource.
        var root = endpoint.TrimEnd('/');
        if (root.EndsWith("/models", StringComparison.OrdinalIgnoreCase)) root = root[..^"/models".Length];
        _url = root + "/providers/microsoft/v1/systemone";
        _key = apiKey;
        _deployment = deployment;
    }

    /// <summary>Membaca Decision.Endpoint, Decision.ApiKey, Decision.Deployment dari App.config.</summary>
    public static DecisionClient FromConfig() => new(
        ConfigurationManager.AppSettings["Decision.Endpoint"] ?? "",
        ConfigurationManager.AppSettings["Decision.ApiKey"] ?? "",
        ConfigurationManager.AppSettings["Decision.Deployment"] ?? "");

    public string Deployment => _deployment;

    /// <param name="state">Input: teks biasa atau objek JSON.</param>
    /// <param name="questions">Objek pertanyaan, dikunci dengan nama pertanyaan.</param>
    /// <param name="images">Gambar opsional: nama aset -> path file. Rujuk di teks sebagai "image:nama".</param>
    public async Task<DecisionResult> DecideAsync(JsonNode state, JsonObject questions,
        IReadOnlyDictionary<string, string>? images = null, CancellationToken ct = default)
    {
        #region Susun request
        var body = new JsonObject
        {
            ["model"] = _deployment,             // nama DEPLOYMENT, bukan nama model
            ["state"] = state.DeepClone(),
            ["questions"] = questions.DeepClone(),
        };
        if (images is { Count: > 0 })
        {
            var assets = new JsonObject();
            foreach (var (name, path) in images)
                assets[name] = new JsonObject
                {
                    ["type"] = "image",
                    ["format"] = Path.GetExtension(path).TrimStart('.').ToLowerInvariant() is "jpg" ? "jpeg" : Path.GetExtension(path).TrimStart('.').ToLowerInvariant(),
                    ["data_base64"] = Convert.ToBase64String(await File.ReadAllBytesAsync(path, ct)), // minimal 280 px per sisi
                };
            body["assets"] = assets;
        }
        #endregion

        #region Kirim
        using var request = new HttpRequestMessage(HttpMethod.Post, _url)
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("api-key", _key);

        var sw = Stopwatch.StartNew();
        using var response = await Http.SendAsync(request, ct);
        var text = await response.Content.ReadAsStringAsync(ct);
        sw.Stop();
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"HTTP {(int)response.StatusCode}: {text}");
        #endregion

        #region Baca jawaban
        var json = JsonNode.Parse(text)!;
        var answers = new List<Answer>();
        foreach (var (name, node) in json["answers"]!.AsObject())
        {
            var a = node!.AsObject();
            answers.Add(new Answer(
                name,
                (string)a["type"]!,
                (string?)a["choice"],
                (double?)a["score"],
                (double?)a["noul"],
                (double?)a["confidence"],
                a["probabilities"]?.AsObject().ToDictionary(p => p.Key, p => (double)p.Value!) ?? [],
                a["legend"]?.AsObject().ToDictionary(p => p.Key, p => (string)p.Value!) ?? []));
        }

        // Urutkan sesuai urutan pertanyaan di request (respons tidak menjamin urutan).
        var order = questions.Select(q => q.Key).ToList();
        answers.Sort((x, y) => order.IndexOf(x.Name).CompareTo(order.IndexOf(y.Name)));

        // Base64 gambar dipotong agar JSON enak dibaca di panel.
        if (body["assets"] is JsonObject shown)
            foreach (var (_, asset) in shown) asset!["data_base64"] = "…";

        return new DecisionResult(answers,
            (int?)json["usage"]?["input_tokens"] ?? 0, (int?)json["usage"]?["output_tokens"] ?? 0,
            sw.Elapsed, body.ToJsonString(Pretty), json.ToJsonString(Pretty));
        #endregion
    }
}
