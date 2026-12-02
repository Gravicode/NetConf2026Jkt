# Screenshot aplikasi demo

Semua gambar diambil dari aplikasi yang benar-benar dijalankan dengan model aslinya. Data di dalamnya (nama peserta, faktur, struk, klaim) adalah contoh fiktif. Cara menjalankan ada di [`Demo/README.md`](../../Demo/README.md).

- [Agent harness (console)](#agent-harness-console)
- [Concierge: AG-UI + Blazor](#concierge-ag-ui--blazor)
- [Meja Keputusan: Microsoft-Decision-1.1](#meja-keputusan-microsoft-decision-11)
- [Lab Ekstraksi: DocumentExtraction](#lab-ekstraksi-documentextraction)

## Agent harness (console)

Fiturnya sama di tiga library; setiap gambar menunjukkan fitur yang berbeda.

**[AgentFrameworkHarness](../../Demo/AgentFrameworkHarness): memori dan delegasi ke sub-agent researcher**

![AgentFrameworkHarness: memori dan delegasi ke sub-agent researcher](harness-agent-framework.png)

**[ExtensionsAIHarness](../../Demo/ExtensionsAIHarness): menulis file, lalu menjalankan command setelah disetujui**

![ExtensionsAIHarness: menulis file, lalu menjalankan command setelah disetujui](harness-extensions-ai.png)

**[SemanticKernelHarness](../../Demo/SemanticKernelHarness): status MCP dan pencarian di Microsoft Learn**

![SemanticKernelHarness: status MCP dan pencarian di Microsoft Learn](harness-semantic-kernel.png)

**Daftar slash command**

![Daftar slash command](harness-help.png)

## Concierge: AG-UI + Blazor

Agent di server tampil di halaman Blazor lewat protokol AG-UI. Kode: [`Demo/AguiBlazorDemo`](../../Demo/AguiBlazorDemo)

**Layar awal dengan contoh prompt**

![Layar awal dengan contoh prompt](agui-awal.png)

**Hasil tool get_agenda sebagai tiket**

![Hasil tool get_agenda sebagai tiket](agui-agenda.png)

**Pemesanan kursi menunggu persetujuan panitia**

![Pemesanan kursi menunggu persetujuan panitia](agui-persetujuan.png)

**Setelah disetujui: stempel dan kode tiket**

![Setelah disetujui: stempel dan kode tiket](agui-tiket.png)

**Frontend tool mengisi panel Jadwal saya**

![Frontend tool mengisi panel Jadwal saya](agui-jadwal-saya.png)

**Laci kode dengan source asli aplikasi**

![Laci kode dengan source asli aplikasi](agui-kode.png)

## Meja Keputusan: Microsoft-Decision-1.1

Model memilih, menilai, atau menjawab ya/tidak beserta probabilitasnya. Kode: [`Demo/DecisionDemo`](../../Demo/DecisionDemo)

**Routing tiket CS**

![Routing tiket CS](decision-routing-tiket.png)

**Guardrail balasan AI**

![Guardrail balasan AI](decision-guardrail.png)

**Moderasi komentar**

![Moderasi komentar](decision-moderasi.png)

**Router model dan agent**

![Router model dan agent](decision-router-model.png)

**Klaim paket rusak dengan foto**

![Klaim paket rusak dengan foto](decision-klaim-paket.png)

**Ranking antrean bug**

![Ranking antrean bug](decision-ranking-bug.png)

**Menilai jawaban LLM**

![Menilai jawaban LLM](decision-menilai-jawaban.png)

**Kode C# untuk kasus yang sedang dibuka**

![Kode C# untuk kasus yang sedang dibuka](decision-kode.png)

## Lab Ekstraksi: DocumentExtraction

Membaca PDF, scan, dan foto dengan PdfPig atau vision model. Kode: [`Demo/DocumentExtractionDemo`](../../Demo/DocumentExtractionDemo)

**PdfPig: elemen disorot di atas halaman**

![PdfPig: elemen disorot di atas halaman](extraction-laporan.png)

**Field terstruktur dari faktur**

![Field terstruktur dari faktur](extraction-faktur.png)

**Surat hasil scan: otomatis pindah ke vision model**

![Surat hasil scan: otomatis pindah ke vision model](extraction-scan.png)

**Foto struk belanja**

![Foto struk belanja](extraction-struk.png)

**Tabel dari screenshot**

![Tabel dari screenshot](extraction-jadwal.png)

**Tab Kode**

![Tab Kode](extraction-kode.png)
