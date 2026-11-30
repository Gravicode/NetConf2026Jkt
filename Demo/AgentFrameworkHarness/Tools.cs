using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.AI;

// Tools = fungsi C# biasa yang boleh dipanggil oleh model.
// AIFunctionFactory.Create() membaca nama parameter + [Description] lalu
// membuat JSON schema-nya, sehingga model tahu cara memanggilnya.
static class Tools
{
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromMinutes(3) };

    // Body JSON untuk request HTTP (StringContent juga mengirim header Content-Length).
    static StringContent Json(object body) => new(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

    #region Tool: Web search ke internet (Tavily)
    public static List<AITool> Web() => [AIFunctionFactory.Create(WebSearch, "web_search")];

    [Description("Mencari informasi terbaru di internet. Mengembalikan ringkasan jawaban dan daftar sumber (judul, url, isi).")]
    static async Task<string> WebSearch([Description("Kata kunci / pertanyaan pencarian")] string query)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "https://api.tavily.com/search")
        {
            Content = Json(new { query, max_results = 5, include_answer = true }),
        };
        request.Headers.Add("Authorization", "Bearer " + Config.Get("Tavily.ApiKey"));

        var response = await http.SendAsync(request);
        return Ui.Truncate(await response.Content.ReadAsStringAsync(), 8000);
    }
    #endregion

    #region Tool: Eksekusi script / command / shell di terminal
    public static List<AITool> Shell() => [AIFunctionFactory.Create(RunCommand, "run_command")];

    [Description("Menjalankan perintah di terminal (cmd di Windows, bash di Linux/macOS) dan mengembalikan output-nya. Bisa untuk dotnet, git, python, dll.")]
    static async Task<string> RunCommand([Description("Perintah yang akan dijalankan")] string command)
    {
        // Keamanan: user harus menyetujui setiap perintah (bisa dimatikan di App.config).
        if (Config.Get("Shell.RequireApproval", "true") == "true" &&
            !Ui.Confirm($"[yellow]Izinkan menjalankan perintah[/] [bold]{Spectre.Console.Markup.Escape(command)}[/]?"))
            return "Perintah ditolak oleh user.";

        bool windows = OperatingSystem.IsWindows();
        var psi = new ProcessStartInfo(windows ? "cmd.exe" : "/bin/bash")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = Environment.CurrentDirectory,
        };
        psi.ArgumentList.Add(windows ? "/c" : "-c");
        psi.ArgumentList.Add(command);

        using var process = Process.Start(psi)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(120));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { process.Kill(entireProcessTree: true); return "Timeout 120 detik, proses dihentikan."; }

        return Ui.Truncate($"exit code: {process.ExitCode}\n{await stdout}\n{await stderr}", 8000);
    }
    #endregion

    #region Tool: Operasi file & folder
    public static List<AITool> Files() =>
    [
        AIFunctionFactory.Create(ReadFile, "read_file"),
        AIFunctionFactory.Create(WriteFile, "write_file"),
        AIFunctionFactory.Create(ListFolder, "list_folder"),
        AIFunctionFactory.Create(CreateFolder, "create_folder"),
        AIFunctionFactory.Create(DeletePath, "delete_path"),
    ];

    [Description("Membaca isi file teks.")]
    static string ReadFile([Description("Path file")] string path) =>
        File.Exists(path) ? Ui.Truncate(File.ReadAllText(path), 20000) : $"File tidak ditemukan: {path}";

    [Description("Menulis (membuat / menimpa) file teks. Folder induk dibuat otomatis.")]
    static string WriteFile([Description("Path file")] string path, [Description("Isi file")] string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, content);
        return $"Tersimpan: {Path.GetFullPath(path)} ({content.Length} karakter)";
    }

    [Description("Menampilkan isi folder (subfolder dan file).")]
    static string ListFolder([Description("Path folder, default folder kerja saat ini")] string path = ".")
    {
        if (!Directory.Exists(path)) return $"Folder tidak ditemukan: {path}";
        var folders = Directory.GetDirectories(path).Select(d => "[DIR]  " + Path.GetFileName(d));
        var files = Directory.GetFiles(path).Select(f => $"[FILE] {Path.GetFileName(f)} ({new FileInfo(f).Length} byte)");
        return $"{Path.GetFullPath(path)}\n" + string.Join("\n", folders.Concat(files));
    }

    [Description("Membuat folder baru (termasuk folder induknya).")]
    static string CreateFolder([Description("Path folder")] string path) =>
        $"Folder dibuat: {Directory.CreateDirectory(path).FullName}";

    [Description("Menghapus file atau folder (beserta isinya).")]
    static string DeletePath([Description("Path file / folder")] string path)
    {
        if (!Ui.Confirm($"[red]Hapus[/] [bold]{Spectre.Console.Markup.Escape(Path.GetFullPath(path))}[/]?"))
            return "Penghapusan ditolak oleh user.";
        if (File.Exists(path)) File.Delete(path);
        else if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
        else return $"Tidak ditemukan: {path}";
        return $"Dihapus: {path}";
    }
    #endregion

    #region Tool: Generator gambar (MAI-Image)
    public static List<AITool> Image() => [AIFunctionFactory.Create(GenerateImage, "generate_image")];

    [Description("Membuat gambar dari deskripsi teks. Mengembalikan lokasi file PNG yang dihasilkan.")]
    static async Task<string> GenerateImage(
        [Description("Deskripsi gambar, sebaiknya dalam bahasa Inggris dan detail")] string prompt,
        [Description("Lebar piksel, misal 1024")] int width = 1024,
        [Description("Tinggi piksel, misal 1024")] int height = 1024)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Config.Get("Image.Endpoint"))
        {
            Content = Json(new { prompt, width, height, n = 1, model = Config.Get("Image.Model") }),
        };
        request.Headers.Add("api-key", Config.Get("Image.ApiKey"));

        var response = await http.SendAsync(request);
        string json = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode) return $"Gagal membuat gambar ({(int)response.StatusCode}): {Ui.Short(json, 500)}";

        // Respons berisi gambar dalam base64 → simpan sebagai PNG.
        string base64 = JsonDocument.Parse(json).RootElement.GetProperty("data")[0].GetProperty("b64_json").GetString()!;
        string file = Path.GetFullPath(Path.Combine("images", $"image-{DateTime.Now:yyyyMMdd-HHmmss}.png"));
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        await File.WriteAllBytesAsync(file, Convert.FromBase64String(base64));
        return $"Gambar disimpan di: {file}";
    }
    #endregion
}
