using System.ClientModel;
using System.Configuration;
using System.Text;
using CommunityToolkit.DocumentExtraction.PdfPig;
using CommunityToolkit.DocumentExtraction.VisionLanguageModel;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DocumentExtraction;
using Microsoft.Extensions.Documents;
using OpenAI;
using UglyToad.PdfPig.DocumentLayoutAnalysis.PageSegmenter;

namespace DocumentExtractionDemo;

#region Fitur: provider DocumentExtractionClient
/// <summary>
/// Semua provider punya tipe dasar yang sama: DocumentExtractionClient.
/// Kode UI tidak peduli provider mana yang dipakai, hanya memanggil ExtractAsync(stream, nama, mediaType).
/// </summary>
public static class Providers
{
    /// <summary>IChatClient (Microsoft.Extensions.AI) ke Azure OpenAI. Modelnya harus bisa membaca gambar.</summary>
    public static readonly IChatClient Chat = new OpenAIClient(
            new ApiKeyCredential(ConfigurationManager.AppSettings["AzureOpenAI.ApiKey"] ?? ""),
            new OpenAIClientOptions { Endpoint = new Uri(ConfigurationManager.AppSettings["AzureOpenAI.Endpoint"] ?? "https://localhost/") })
        .GetChatClient(ConfigurationManager.AppSettings["AzureOpenAI.Model"] ?? "gpt-5-mini")
        .AsIChatClient();

    public static string ModelName => ConfigurationManager.AppSettings["AzureOpenAI.Model"] ?? "gpt-5-mini";

    /// <summary>PdfPig: membaca layer teks PDF secara lokal, lengkap dengan koordinat. Tanpa OCR.</summary>
    public static DocumentExtractionClient PdfPig() => new PdfPigDocumentExtractionClient(
        pageSegmenter: DocstrumBoundingBoxes.Instance,
        // Teks 13 pt ke atas kita tandai sebagai judul.
        roleResolver: block => block.TextLines[0].Words[0].Letters[0].PointSize >= 13 ? "heading" : null);

    /// <summary>Vision model: gambar dibaca LLM. PDF dirender per halaman dulu karena model membaca gambar.</summary>
    public static DocumentExtractionClient Vision() =>
        new PdfPageRasterizer(new StructuredOutputFallback(
            structured: new VisionLanguageModelDocumentExtractionClient(Chat, new() { UseStructuredOutput = true }),    // bisa mendeteksi tabel
            lenient: new VisionLanguageModelDocumentExtractionClient(Chat, new() { UseStructuredOutput = false })));   // selalu berhasil, tanpa tabel

    /// <summary>Otomatis: coba PdfPig dulu; kalau teksnya hampir kosong (PDF hasil scan), lempar ke vision model.</summary>
    public static ScannedPdfFallback Auto() => new(PdfPig(), Vision());

    public static string MediaType(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".pdf" => "application/pdf",
        ".png" => "image/png",
        ".jpg" or ".jpeg" => "image/jpeg",
        _ => "application/octet-stream",
    };
}
#endregion

#region Fitur: middleware (DelegatingDocumentExtractionClient)
/// <summary>
/// Middleware: jalankan provider utama, lalu cek hasilnya. Jika teks &lt;= 100 karakter (PDF hasil scan)
/// atau inputnya gambar, kirim byte yang sama ke provider OCR/vision.
/// </summary>
public sealed class ScannedPdfFallback(DocumentExtractionClient primary, DocumentExtractionClient ocr)
    : DelegatingDocumentExtractionClient(primary)
{
    /// <summary>Jejak keputusan terakhir, untuk ditampilkan di UI.</summary>
    public string LastRoute { get; private set; } = "";

    public override async Task<ExtractionDocument> ExtractAsync(Stream stream, string identifier, string mediaType,
        DocumentExtractionOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (!mediaType.Equals("application/pdf"))
        {
            LastRoute = "gambar → vision model";
            return await ocr.ExtractAsync(stream, identifier, mediaType, options, cancellationToken);
        }

        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        buffer.Position = 0;
        var document = await base.ExtractAsync(buffer, identifier, mediaType, options, cancellationToken);

        int chars = document.EnumerateContent().Sum(e => DocText.Of(e).Length);
        if (chars > 100)
        {
            LastRoute = $"PdfPig ({chars} karakter)";
            return document;
        }

        LastRoute = $"PdfPig hanya {chars} karakter → vision model";
        buffer.Position = 0;
        return await ocr.ExtractAsync(buffer, identifier, mediaType, options, cancellationToken);
    }
}

/// <summary>
/// Middleware: output terstruktur dari LLM sesekali tidak sesuai skema (mis. "tables: must be an array").
/// Coba mode structured output (yang bisa mendeteksi tabel) sampai 2 kali; bila tetap gagal, pakai mode
/// tanpa skema yang selalu berhasil tetapi hanya menghasilkan teks. Stream disalin ke memori agar bisa dibaca ulang.
/// </summary>
public sealed class StructuredOutputFallback(DocumentExtractionClient structured, DocumentExtractionClient lenient, int attempts = 2)
    : DelegatingDocumentExtractionClient(structured)
{
    public override async Task<ExtractionDocument> ExtractAsync(Stream stream, string identifier, string mediaType,
        DocumentExtractionOptions? options = null, CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        for (int i = 0; i < attempts; i++)
        {
            buffer.Position = 0;
            try { return await base.ExtractAsync(buffer, identifier, mediaType, options, cancellationToken); }
            catch (Exception) when (!cancellationToken.IsCancellationRequested) { }
        }
        buffer.Position = 0;
        return await lenient.ExtractAsync(buffer, identifier, mediaType, options, cancellationToken);
    }
}

/// <summary>Middleware: PDF → PNG per halaman (150 dpi) → provider vision → digabung lagi jadi satu dokumen.</summary>
public sealed class PdfPageRasterizer(DocumentExtractionClient inner) : DelegatingDocumentExtractionClient(inner)
{
    public override async Task<ExtractionDocument> ExtractAsync(Stream stream, string identifier, string mediaType,
        DocumentExtractionOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (mediaType != "application/pdf")
            return await base.ExtractAsync(stream, identifier, mediaType, options, cancellationToken);

        using var pdf = new MemoryStream();
        await stream.CopyToAsync(pdf, cancellationToken);
        byte[] bytes = pdf.ToArray();

        var result = new ExtractionDocument(identifier, new TextContent(""));
        for (int i = 0; i < PDFtoImage.Conversion.GetPageCount(bytes); i++)
        {
            using var png = new MemoryStream();
            PDFtoImage.Conversion.SavePng(png, bytes, i, options: new(Dpi: 150));
            png.Position = 0;
            var page = await base.ExtractAsync(png, $"{identifier}#page={i + 1}", "image/png", options, cancellationToken);

            // Beri nomor halaman pada section hasil vision model, karena model hanya melihat satu gambar.
            var sourcePage = new ExtractionDocumentSourcePage($"page-{i + 1}", i + 1, null, null, null);
            foreach (var section in page.Sections)
            {
                if (section.Sources.Count == 0) section.Sources.Add(new ExtractionDocumentSourceReference(sourcePage, [], null));
                result.Sections.Add(section);
            }
        }
        return result;
    }
}
#endregion

#region Membaca hasil: daftar elemen datar + Markdown
/// <summary>Satu elemen yang ditampilkan di UI.</summary>
public record Item(ExtractionDocumentElement Element, string Kind, int? Page, string Text, ExtractionDocumentSourceReference? Source);

public static class DocText
{
    /// <summary>Teks dari elemen apa pun (section dan sel tabel berisi elemen lain).</summary>
    public static string Of(ExtractionDocumentElement e) => e switch
    {
        ExtractionDocumentSection s => string.Join(" ", s.Elements.Select(Of).Where(t => t.Length > 0)),
        ExtractionDocumentTableElement t => string.Join(" ", t.Cells.Where(c => c?.Content is not null).Select(c => Of(c!.Content!))),
        ExtractionDocumentImageElement img => img.Text ?? img.AlternativeText ?? "",
        { Content: TextContent tc } => tc.Text,
        _ => "",
    };

    public static string KindOf(ExtractionDocumentElement e) => e switch
    {
        ExtractionDocumentTextElement { HeadingLevel: not null } or ExtractionDocumentTextElement { Role: "heading" or "title" } => "heading",
        ExtractionDocumentTextElement { Role: "pageHeader" or "pageFooter" or "pageNumber" } => "furniture",
        ExtractionDocumentTextElement => "text",
        ExtractionDocumentTableElement => "table",
        ExtractionDocumentImageElement => "image",
        _ => "text",
    };

    /// <summary>Isi dokumen (tanpa section) dalam urutan baca, dengan halaman dari elemen atau section induknya.</summary>
    public static List<Item> Flatten(ExtractionDocument doc)
    {
        var items = new List<Item>();
        void Walk(ExtractionDocumentElement e, ExtractionDocumentSourceReference? inherited)
        {
            var src = e.Sources.FirstOrDefault() ?? inherited;
            if (e is ExtractionDocumentSection s) { foreach (var child in s.Elements) Walk(child, src); return; }
            items.Add(new Item(e, KindOf(e), src?.Page.PageNumber, Of(e), src));
        }
        foreach (var section in doc.Sections) Walk(section, null);
        return items;
    }

    public static string ToMarkdown(IEnumerable<Item> items)
    {
        var sb = new StringBuilder();
        foreach (var item in items)
        {
            switch (item.Element)
            {
                case ExtractionDocumentTableElement table: sb.AppendLine(TableMarkdown(table)); break;
                case ExtractionDocumentImageElement img: sb.AppendLine($"![{img.AlternativeText ?? "gambar"}]()").AppendLine(); break;
                default:
                    if (item.Kind == "furniture") continue;
                    sb.AppendLine(item.Kind == "heading" ? "## " + item.Text : item.Text).AppendLine();
                    break;
            }
        }
        return sb.ToString();
    }

    public static string TableMarkdown(ExtractionDocumentTableElement table)
    {
        var c = table.Cells;
        var sb = new StringBuilder();
        for (int r = 0; r < c.RowCount; r++)
        {
            sb.Append('|');
            for (int col = 0; col < c.ColumnCount; col++) sb.Append(' ').Append(CellText(table, r, col).Replace("|", "\\|")).Append(" |");
            sb.AppendLine();
            if (r == 0) sb.Append('|').AppendJoin("", Enumerable.Repeat(" --- |", c.ColumnCount)).AppendLine();
        }
        return sb.ToString();
    }

    /// <summary>Teks sel; sel gabungan hanya muncul di posisi kiri-atasnya.</summary>
    public static string CellText(ExtractionDocumentTableElement table, int row, int col) =>
        table.Cells[row, col] is { } cell && cell.RowIndex == row && cell.ColumnIndex == col && cell.Content is not null
            ? Of(cell.Content).ReplaceLineEndings(" ") : "";
}
#endregion

#region Fitur: dari dokumen ke data terstruktur (LLM + Microsoft.Extensions.AI)
public record Field(string Label, string Value);
public record DocumentFields(string DocumentType, List<Field> Fields);

public static class FieldExtractor
{
    /// <summary>GetResponseAsync&lt;T&gt; meminta model mengisi tipe C# langsung (structured output).</summary>
    public static async Task<DocumentFields> ExtractAsync(string markdown, CancellationToken ct = default)
    {
        var response = await Providers.Chat.GetResponseAsync<DocumentFields>(
            "Berikut isi dokumen hasil ekstraksi (Markdown). Tentukan jenis dokumennya, lalu ambil paling banyak 10 field " +
            "terpenting beserta nilainya. Gunakan label dalam bahasa Indonesia dan salin nilai persis dari dokumen.\n\n" + markdown,
            cancellationToken: ct);
        return response.Result;
    }
}
#endregion
