using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DecisionDemo;

/// <summary>
/// Membuat contoh kode C# (HttpClient biasa, tanpa SDK) dari input kasus yang sedang tampil:
/// state, pertanyaan, foto, atau daftar item ranking. Endpoint dan key dibaca dari environment variable.
/// </summary>
public static class CodeSamples
{
    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        IndentSize = 2,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,   // teks Indonesia & tanda kutip tetap terbaca
    };

    public static string For(UseCase uc, string deployment, string stateText, string questionsText, string? photo)
    {
        JsonObject? questions;
        try { questions = JsonNode.Parse(questionsText)?.AsObject(); }
        catch (JsonException) { questions = null; }
        if (questions is null) return "// Pertanyaan belum berupa JSON yang valid. Perbaiki dulu di tab Kasus.";

        var sb = new StringBuilder();
        sb.AppendLine($"// {uc.Title} · Microsoft-Decision-1.1");
        sb.AppendLine("using System.Text;");
        sb.AppendLine("using System.Text.Json;");
        if (uc.RankItems is not null) sb.AppendLine("using System.Text.Json.Nodes;");
        sb.AppendLine();
        sb.AppendLine("// DECISION_ENDPOINT = https://<resource>.services.ai.azure.com (tanpa /models)");
        sb.AppendLine("var endpoint = Environment.GetEnvironmentVariable(\"DECISION_ENDPOINT\");");
        sb.AppendLine("var apiKey = Environment.GetEnvironmentVariable(\"DECISION_API_KEY\");");
        sb.AppendLine();
        sb.AppendLine("using var http = new HttpClient();");
        sb.AppendLine("http.DefaultRequestHeaders.Add(\"api-key\", apiKey);");
        sb.AppendLine("var url = $\"{endpoint}/providers/microsoft/v1/systemone\";   // bukan chat completions");
        sb.AppendLine();

        if (uc.RankItems is not null) Ranking(sb, deployment, stateText, questions);
        else Single(sb, deployment, stateText, questions, photo);
        return sb.ToString();
    }

    #region Satu keputusan
    static void Single(StringBuilder sb, string deployment, string stateText, JsonObject questions, string? photo)
    {
        var body = new JsonObject
        {
            ["model"] = deployment,
            ["state"] = ParseState(stateText),
            ["questions"] = questions.DeepClone(),
        };
        if (photo is not null)
        {
            sb.AppendLine("// Gambar dikirim sebagai aset, lalu dirujuk di state sebagai \"image:foto\" (min. 280 px per sisi)");
            sb.AppendLine($"var foto = Convert.ToBase64String(File.ReadAllBytes(\"{photo}\"));");
            sb.AppendLine();
            body["assets"] = new JsonObject
            {
                ["foto"] = new JsonObject { ["type"] = "image", ["format"] = Format(photo), ["data_base64"] = "{{foto}}" },
            };
        }

        sb.AppendLine("// \"model\" berisi nama DEPLOYMENT Anda, bukan nama model");
        sb.AppendLine(photo is null ? "var body = \"\"\"" : "var body = $$\"\"\"");
        sb.AppendLine(body.ToJsonString(Json));
        sb.AppendLine("\"\"\";");
        sb.AppendLine();
        sb.AppendLine("var response = await http.PostAsync(url, new StringContent(body, Encoding.UTF8, \"application/json\"));");
        sb.AppendLine("response.EnsureSuccessStatusCode();");
        sb.AppendLine();
        sb.AppendLine("using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());");
        sb.AppendLine("var answers = json.RootElement.GetProperty(\"answers\");");

        foreach (var (name, q) in questions)
        {
            string type = q?["type"]?.GetValue<string>() ?? "";
            string v = Identifier(name);
            sb.AppendLine();
            switch (type)
            {
                case "choice":
                    sb.AppendLine("// choice: satu opsi terpilih, plus \"probabilities\" untuk setiap opsi");
                    sb.AppendLine($"var {v} = answers.GetProperty(\"{name}\");");
                    sb.AppendLine($"Console.WriteLine($\"{name}: {{{v}.GetProperty(\"choice\").GetString()}} ({{{v}.GetProperty(\"confidence\").GetDouble():P0}})\");");
                    break;
                case "score":
                    sb.AppendLine($"// score: rata-rata tertimbang indeks level ({Legend(q)})");
                    sb.AppendLine($"var {v} = answers.GetProperty(\"{name}\");");
                    sb.AppendLine($"Console.WriteLine($\"{name}: skor {{{v}.GetProperty(\"score\").GetDouble():0.00}}\");");
                    break;
                default:
                    sb.AppendLine("// noul: probabilitas \"ya\" (0..1); ambangnya ditentukan aplikasi Anda");
                    sb.AppendLine($"var {v} = answers.GetProperty(\"{name}\").GetProperty(\"noul\").GetDouble();");
                    sb.AppendLine($"Console.WriteLine($\"{name}: {{({v} >= 0.5 ? \"YA\" : \"TIDAK\")}} ({{{v}:P0}})\");");
                    break;
            }
        }
    }
    #endregion

    #region Ranking: banyak state, dinilai paralel
    static void Ranking(StringBuilder sb, string deployment, string stateText, JsonObject questions)
    {
        var items = stateText.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        string scoreQuestion = questions.FirstOrDefault(kv => kv.Value?["type"]?.GetValue<string>() == "score").Key ?? questions.First().Key;

        sb.AppendLine("// Tiap item dikirim sebagai state sendiri, lalu diurutkan dari skor tertinggi");
        sb.AppendLine("string[] items =");
        sb.AppendLine("[");
        foreach (var item in items) sb.AppendLine($"    \"{item.Replace("\\", "\\\\").Replace("\"", "\\\"")}\",");
        sb.AppendLine("];");
        sb.AppendLine();
        sb.AppendLine("var questions = JsonNode.Parse(\"\"\"");
        sb.AppendLine(questions.ToJsonString(Json));
        sb.AppendLine("\"\"\")!;");
        sb.AppendLine();
        sb.AppendLine("async Task<double> ScoreAsync(string item)");
        sb.AppendLine("{");
        sb.AppendLine("    var body = new JsonObject");
        sb.AppendLine("    {");
        sb.AppendLine($"        [\"model\"] = \"{deployment}\",   // nama deployment");
        sb.AppendLine("        [\"state\"] = item,");
        sb.AppendLine("        [\"questions\"] = questions.DeepClone(),");
        sb.AppendLine("    };");
        sb.AppendLine("    var response = await http.PostAsync(url, new StringContent(body.ToJsonString(), Encoding.UTF8, \"application/json\"));");
        sb.AppendLine("    response.EnsureSuccessStatusCode();");
        sb.AppendLine("    using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());");
        sb.AppendLine($"    return json.RootElement.GetProperty(\"answers\").GetProperty(\"{scoreQuestion}\").GetProperty(\"score\").GetDouble();");
        sb.AppendLine("}");
        sb.AppendLine();
        sb.AppendLine("var ranked = await Task.WhenAll(items.Select(async item => (item, score: await ScoreAsync(item))));");
        sb.AppendLine("foreach (var (item, score) in ranked.OrderByDescending(x => x.score))");
        sb.AppendLine("    Console.WriteLine($\"{score:0.00}  {item}\");");
    }
    #endregion

    static JsonNode ParseState(string text) =>
        text.TrimStart() is ['{' or '[', ..] && TryParse(text) is { } node ? node : JsonValue.Create(text.Trim());

    static JsonNode? TryParse(string text)
    {
        try { return JsonNode.Parse(text); } catch (JsonException) { return null; }
    }

    static string Format(string file) => Path.GetExtension(file).TrimStart('.').ToLowerInvariant() is "jpg" ? "jpeg" : Path.GetExtension(file).TrimStart('.').ToLowerInvariant();

    static string Legend(JsonNode? q) => q?["criteria"] is JsonArray levels && levels.Count > 0
        ? $"0 = {levels[0]} … {levels.Count - 1} = {levels[^1]}"
        : "0 = terendah";

    /// <summary>snake_case → camelCase, aman sebagai nama variabel C#.</summary>
    static string Identifier(string name)
    {
        var parts = name.Split(['_', '-', ' '], StringSplitOptions.RemoveEmptyEntries);
        var id = string.Concat(parts.Select((p, i) => i == 0 ? p.ToLowerInvariant() : char.ToUpperInvariant(p[0]) + p[1..]));
        if (id.Length == 0 || !char.IsLetter(id[0])) id = "q" + id;
        return id is "string" or "int" or "double" or "class" or "new" or "base" or "object" or "event" ? id + "Answer" : id;
    }
}
