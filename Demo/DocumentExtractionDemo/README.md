# Lab Ekstraksi: Microsoft.Extensions.DocumentExtraction

Aplikasi desktop **Avalonia** untuk membandingkan provider `DocumentExtractionClient` (preview .NET 11) pada beberapa jenis dokumen. Elemen hasil ekstraksi (judul, teks, tabel, gambar) disorot di atas halaman seperti stabilo. Arahkan kursor ke baris di panel kanan untuk melihat lokasinya.

![PdfPig pada laporan](docs/pdfpig-laporan.png)

## Provider

| Pilihan | Provider | Karakter |
|---|---|---|
| **PdfPig · lokal** | `CommunityToolkit.DocumentExtraction.PdfPig` | Cepat, offline, memberi **koordinat polygon**. Tidak bisa OCR. |
| **Vision model** | `CommunityToolkit.DocumentExtraction.VisionLanguageModel` + `IChatClient` | Membaca gambar/scan dan mendeteksi tabel. Hanya memberi nomor halaman. PDF dirasterisasi dulu dengan PDFtoImage. |
| **Otomatis · fallback** | Middleware `DelegatingDocumentExtractionClient` | Coba PdfPig dulu. Jika teksnya ≤ 100 karakter (scan), alihkan ke vision model. Rutenya tampil di inspector. |

![Fallback untuk dokumen scan](docs/fallback-scan.png)

## Contoh dokumen (`Samples/`)

Semua data fiktif, dibuat dengan `Samples/make_samples.py`:

| File | Jenis | Yang menarik |
|---|---|---|
| `faktur-kopi-digital.pdf` | PDF teks | Tabel item & total, cocok untuk tab **Field (LLM)** |
| `laporan-komunitas.pdf` | PDF teks 2 halaman | Hierarki judul, tabel, polygon PdfPig |
| `surat-undangan-scan.pdf` | PDF tanpa layer teks | PdfPig menghasilkan 0 karakter → fallback ke vision |
| `foto-struk.jpg` | Foto | Struk miring di atas meja |
| `jadwal-sesi.png` | Screenshot | Tabel di dalam gambar |

Tombol **Buka file…** menerima PDF/JPG/PNG Anda sendiri.

## Inspector

- **Struktur**: daftar elemen beserta jenis dan halamannya.
- **Tabel**: render tabel, termasuk sel gabungan (row/col span).
- **Markdown**: dokumen yang siap dipakai untuk RAG.
- **Field (LLM)**: `GetResponseAsync<DocumentFields>` mengubah markdown menjadi field terstruktur (jenis dokumen, nomor, tanggal, total, …).
- **Kode**: program C# yang setara dengan provider dan file yang sedang dipilih. Isinya pembuatan client, `ExtractAsync`, cara membaca elemen, dan `GetResponseAsync<T>`. Pada mode Otomatis, kelas middleware fallback ikut ditampilkan. Semua varian sudah dicek bisa dikompilasi; PdfPig pada faktur dan Otomatis pada surat scan juga sudah dijalankan.

![Tab Kode](docs/kode.png)

## Lokasi kode

| File | Isi |
|---|---|
| `Extraction.cs` | Pembuatan provider dan tiga middleware: `ScannedPdfFallback`, `StructuredOutputFallback` (vision: coba structured output dulu agar tabel terdeteksi; bila output tidak sesuai skema, pakai mode tanpa skema), `PdfPageRasterizer`. Juga konversi ke markdown dan `FieldExtractor` |
| `CodeSamples.cs` | Generator kode untuk tab **Kode** |
| `CodeView.cs`, `CodeTokens.cs` | Panel kode dengan nomor baris, pewarnaan sintaks, dan tombol Salin |
| `MainWindow.axaml(.cs)` | Viewer halaman + overlay polygon (konversi origin kiri-bawah), inspector, mode `--snapshot` |

## Menjalankan

Butuh **.NET 11 SDK**. Provider PdfPig jalan tanpa API key. Vision model dan Field (LLM) butuh model Azure OpenAI yang bisa membaca gambar.

```bash
cd DocumentExtractionDemo
cp App.config.example App.config    # isi endpoint & API key Azure OpenAI
dotnet run
```

`App.config` masuk `.gitignore`. Screenshot tanpa jendela: `dotnet run -- --snapshot 1 pdfpig out.png`.
