using System.Text;

namespace DocumentExtractionDemo;

/// <summary>
/// Contoh kode yang setara dengan pilihan di layar: provider (PdfPig, vision, otomatis) dan file yang sedang dibuka.
/// Kodenya adalah program utuh yang bisa dikompilasi (dicek saat pengembangan demo).
/// </summary>
public static class CodeSamples
{
    public enum Provider { PdfPig, Vision, Auto }

    public static string For(Provider provider, string file, string mediaType)
    {
        string name = Path.GetFileName(file);
        bool pdf = mediaType == "application/pdf";
        bool needsChat = provider != Provider.PdfPig;
        var sb = new StringBuilder();

        sb.AppendLine($"// {Title(provider)} · {name}");
        if (provider != Provider.Vision) sb.AppendLine("using CommunityToolkit.DocumentExtraction.PdfPig;");
        if (needsChat) sb.AppendLine("using CommunityToolkit.DocumentExtraction.VisionLanguageModel;");
        sb.AppendLine("using Microsoft.Extensions.AI;");
        sb.AppendLine("using Microsoft.Extensions.DocumentExtraction;");
        sb.AppendLine("using Microsoft.Extensions.Documents;");
        sb.AppendLine("using OpenAI;");
        sb.AppendLine("using System.ClientModel;");
        sb.AppendLine();

        // IChatClient dipakai provider vision dan untuk mengambil field (structured output)
        sb.AppendLine("// Model yang bisa membaca gambar, lewat Microsoft.Extensions.AI");
        sb.AppendLine("IChatClient chat = new OpenAIClient(");
        sb.AppendLine("        new ApiKeyCredential(Environment.GetEnvironmentVariable(\"AOAI_API_KEY\")!),");
        sb.AppendLine("        new OpenAIClientOptions { Endpoint = new Uri(Environment.GetEnvironmentVariable(\"AOAI_ENDPOINT\")!) })");
        sb.AppendLine("    .GetChatClient(\"gpt-5-mini\")");
        sb.AppendLine("    .AsIChatClient();");
        sb.AppendLine();

        switch (provider)
        {
            case Provider.PdfPig:
                sb.AppendLine("// PdfPig: membaca layer teks PDF secara lokal, lengkap dengan koordinat. Tanpa OCR.");
                sb.AppendLine("using DocumentExtractionClient client = new PdfPigDocumentExtractionClient();");
                if (!pdf) sb.AppendLine("// Catatan: file ini gambar. PdfPig hanya membaca PDF; pakai provider vision untuk gambar.");
                break;
            case Provider.Vision:
                sb.AppendLine("// Vision model: LLM membaca halaman sebagai gambar. Mendeteksi tabel, tanpa koordinat.");
                sb.AppendLine("using DocumentExtractionClient client =");
                sb.AppendLine("    new VisionLanguageModelDocumentExtractionClient(chat, new() { UseStructuredOutput = true });");
                if (pdf) sb.AppendLine("// Di aplikasi ini PDF dirender per halaman dulu (PdfPageRasterizer) agar tiap bagian punya nomor halaman.");
                break;
            case Provider.Auto:
                sb.AppendLine("// Otomatis: PdfPig dulu; jika teksnya hampir kosong (hasil scan), pakai vision model.");
                sb.AppendLine("using DocumentExtractionClient client = new ScannedPdfFallback(");
                sb.AppendLine("    primary: new PdfPigDocumentExtractionClient(),");
                sb.AppendLine("    ocr: new VisionLanguageModelDocumentExtractionClient(chat, new() { UseStructuredOutput = true }));");
                break;
        }
        sb.AppendLine();
        sb.AppendLine($"await using var stream = File.OpenRead(\"{name}\");");
        sb.AppendLine($"ExtractionDocument doc = await client.ExtractAsync(stream, \"{name}\", \"{mediaType}\");");
        sb.AppendLine();
        sb.AppendLine("// Semua provider menghasilkan model dokumen yang sama: section → elemen teks, tabel, gambar");
        sb.AppendLine("var markdown = new System.Text.StringBuilder();");
        sb.AppendLine("foreach (var element in doc.EnumerateContent())");
        sb.AppendLine("{");
        if (provider == Provider.PdfPig)
            sb.AppendLine("    var source = element.Sources.FirstOrDefault();   // halaman + polygon (point, origin kiri-bawah)");
        else
            sb.AppendLine("    var source = element.Sources.FirstOrDefault();   // nomor halaman");
        sb.AppendLine("    switch (element)");
        sb.AppendLine("    {");
        sb.AppendLine("        case ExtractionDocumentTextElement { Content: TextContent text } t:");
        sb.AppendLine("            Console.WriteLine($\"[{t.Role ?? \"teks\"}] hal. {source?.Page.PageNumber}: {text.Text}\");");
        sb.AppendLine("            markdown.AppendLine(t.Role == \"heading\" ? \"## \" + text.Text : text.Text);");
        sb.AppendLine("            break;");
        sb.AppendLine("        case ExtractionDocumentTableElement table:");
        sb.AppendLine("            Console.WriteLine($\"[tabel] {table.Cells.RowCount} baris × {table.Cells.ColumnCount} kolom\");");
        sb.AppendLine("            break;");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        sb.AppendLine();
        sb.AppendLine("// Dari dokumen ke data terstruktur: GetResponseAsync<T> mengisi tipe C# langsung");
        sb.AppendLine("var fields = await chat.GetResponseAsync<DocumentFields>(");
        sb.AppendLine("    \"Tentukan jenis dokumen dan ambil field terpenting beserta nilainya:\\n\\n\" + markdown);");
        sb.AppendLine("foreach (var f in fields.Result.Fields) Console.WriteLine($\"{f.Label}: {f.Value}\");");
        sb.AppendLine();
        sb.AppendLine("record Field(string Label, string Value);");
        sb.AppendLine("record DocumentFields(string DocumentType, List<Field> Fields);");

        if (provider == Provider.Auto)
        {
            sb.AppendLine();
            sb.AppendLine("// Middleware: turunan DelegatingDocumentExtractionClient, seperti DelegatingHandler di HttpClient");
            sb.AppendLine("sealed class ScannedPdfFallback(DocumentExtractionClient primary, DocumentExtractionClient ocr)");
            sb.AppendLine("    : DelegatingDocumentExtractionClient(primary)");
            sb.AppendLine("{");
            sb.AppendLine("    public override async Task<ExtractionDocument> ExtractAsync(Stream stream, string identifier, string mediaType,");
            sb.AppendLine("        DocumentExtractionOptions? options = null, CancellationToken cancellationToken = default)");
            sb.AppendLine("    {");
            sb.AppendLine("        using var buffer = new MemoryStream();");
            sb.AppendLine("        await stream.CopyToAsync(buffer, cancellationToken);");
            sb.AppendLine("        buffer.Position = 0;");
            sb.AppendLine("        var doc = await base.ExtractAsync(buffer, identifier, mediaType, options, cancellationToken);");
            sb.AppendLine();
            sb.AppendLine("        int chars = doc.EnumerateContent().Sum(e => e.Content is TextContent t ? t.Text.Length : 0);");
            sb.AppendLine("        if (chars > 100) return doc;          // PDF punya layer teks: selesai");
            sb.AppendLine();
            sb.AppendLine("        buffer.Position = 0;                  // PDF hasil scan: kirim byte yang sama ke vision model");
            sb.AppendLine("        return await ocr.ExtractAsync(buffer, identifier, mediaType, options, cancellationToken);");
            sb.AppendLine("    }");
            sb.AppendLine("}");
        }
        return sb.ToString();
    }

    public static string Title(Provider p) => p switch
    {
        Provider.PdfPig => "PdfPig (lokal)",
        Provider.Vision => "Vision model",
        _ => "Otomatis: PdfPig + fallback vision",
    };
}
