# .NET Conf 2026 Jakarta

Materi acara **.NET Conf 2026 Jakarta: The .NET 11 Launch**, bertema *"User, Integrator, or Creator? Your Place in the AI Ecosystem"*.

- **Tanggal:** Selasa, 1 Desember 2026 · 09.00–16.00 WIB
- **Tempat:** DANA Indonesia, Capital Place Lt. 17 (Keraton Training Room), Jakarta
- **Penyelenggara:** Buitenzorg Makers Club · **Sponsor:** DANA Indonesia · **Didukung oleh:** Microsoft
- **Pendaftaran:** [Dicoding Event](https://events.dicoding.com/9690-net-conf-2026-e1835f)
- **Hashtag:** `#NetConf2026Jkt`

## Isi repo

```
├── NET Conf Jakarta 2026 — .NET 11 & Vibe Coderz.pptx     ← deck sesi + lampiran galeri project
├── NET Conf Jakarta 2026 — ... (backup tanpa lampiran).pptx
├── poster.png                                               ← poster resmi awal (sumber logo)
├── docs/                                                    ← materi publikasi & cetak
│   ├── NET Conf 2026 Jakarta - Opening MC.pptx
│   ├── poster-*.png
│   ├── xbanner-60x160cm.pdf / .png
│   ├── demo/                                                ← screenshot semua aplikasi demo
│   └── nametag/
└── Demo/                                                    ← source code demo agent harness (C#)
```

### Slide deck

| File | Keterangan |
|---|---|
| `NET Conf Jakarta 2026 — .NET 11 & Vibe Coderz.pptx` | Deck sesi *Intro to the .NET Vibe Coding Community*. Lampirannya berisi galeri project dari [github.com/DotNetVibeCoderz](https://github.com/DotNetVibeCoderz), dikelompokkan per kategori, dengan tangkapan layar, deskripsi, dan link ke setiap project. |
| `docs/NET Conf 2026 Jakarta - Opening MC.pptx` | Deck pembukaan untuk MC: sambutan, tema, agenda, tata tertib, konsumsi, fasilitas (toilet, musala, Wi-Fi), keselamatan, ajakan posting dengan `#NetConf2026Jkt`, profil pembicara, slide Q&A & ISHOMA, dan penutup. Naskah MC ada di *speaker notes*. Teks kuning `[isi ...]` diisi panitia sebelum hari H. |

### Poster media sosial (`docs/`)

| File | Format |
|---|---|
| `poster-1-keyvisual-1x1.png` | Key visual, 1:1 (feed Instagram) |
| `poster-2-rundown-story.png` | Rundown acara, 9:16 (story) |
| `poster-3-banner-linkedin-x.png` | Banner LinkedIn / X, landscape |
| `poster-4-sold-out-1x1.png` | Pengumuman kuota penuh, 1:1 |
| `poster-5` s.d. `poster-10` | Varian gaya desain kekinian (gaya Anthropic, OpenAI, Meta) dalam 1:1 dan 9:16 |

### Materi cetak

| File | Keterangan |
|---|---|
| `docs/xbanner-60x160cm.pdf` / `.png` | X-Banner 60 × 160 cm (150 dpi): rundown lengkap dengan jabatan pembicara dan QR code ke halaman event. Scan QR sebelum dicetak. |
| `docs/nametag/nametag-speaker-*.png` | Name tag per pembicara, 9 × 13 cm (300 dpi) |
| `docs/nametag/nametag-panitia-template.png` | Template name tag panitia, nama & divisi dikosongkan untuk ditulis tangan |
| `docs/nametag/nametag-print-A4.pdf` | Semua name tag dalam lembar A4 (4 per halaman) dengan tanda potong. Cetak di skala 100%. |

### Screenshot demo (`docs/demo/`)

| Agent harness | Concierge (AG-UI) |
|---|---|
| ![Agent harness](docs/demo/harness-agent-framework.png) | ![Concierge](docs/demo/agui-tiket.png) |
| **Meja Keputusan** | **Lab Ekstraksi** |
| ![Meja Keputusan](docs/demo/decision-klaim-paket.png) | ![Lab Ekstraksi](docs/demo/extraction-faktur.png) |

Galeri lengkap: [`docs/demo/README.md`](docs/demo/README.md)

### Demo agent harness (`Demo/`)

Tiga console app C# dengan fitur yang sama, dibangun dengan tiga library berbeda supaya mudah dibandingkan:

| Project | Library |
|---|---|
| `Demo/AgentFrameworkHarness` | Microsoft Agent Framework |
| `Demo/ExtensionsAIHarness` | Microsoft.Extensions.AI |
| `Demo/SemanticKernelHarness` | Semantic Kernel |

Fiturnya: tool calling (web search Tavily, shell, file & folder, generator gambar), sub-agents, memories per session, skills dari folder Claude/Codex, MCP dari `mcp.json`, compaction konteks, slash command (`/model`, `/mcp`, `/session`, ...), dan log status dengan Spectre.Console.

Cara menjalankan dan penjelasan lengkapnya ada di [`Demo/README.md`](Demo/README.md).

> API key **tidak** disimpan di repo. Salin `Demo/App.config.example` menjadi `App.config` di tiap project lalu isi key-nya. `App.config` sudah masuk `.gitignore`.

### Demo fitur AI .NET 11 (`Demo/`)

| Project | Isi |
|---|---|
| [`Demo/AguiBlazorDemo`](Demo/AguiBlazorDemo) | Concierge acara: agent Microsoft Agent Framework diekspos lewat **AG-UI**, UI dengan **Blazor AI Components** (typed tool block, frontend tool, persetujuan panitia) |
| [`Demo/DocumentExtractionDemo`](Demo/DocumentExtractionDemo) | Lab ekstraksi dokumen (Avalonia): `DocumentExtractionClient` dengan PdfPig, vision model, dan fallback otomatis untuk scan; 5 contoh dokumen |
| [`Demo/DecisionDemo`](Demo/DecisionDemo) | Meja keputusan (Avalonia): **Microsoft-Decision-1.1** untuk routing, guardrail, moderasi, klaim dengan foto, ranking, dan LLM judge |

## Pembicara

| Waktu | Sesi | Pembicara |
|---|---|---|
| 09.00 | Opening | Norman Sasono, CTO DANA Indonesia |
| 09.35 | Agentic AI and Frontier Transformation | Irving Hutagalung, Customer Success Director Microsoft |
| 10.05 | DevSecOps in the AI Era | Fuady Rosma Hidayat, CEO Vioren Informatika Teknologi |
| 11.05 | Building Modern .NET with Azure Board and AI | Ridi Ferdiana, Microsoft MVP – Dev Tech |
| 12.00 | ISHOMA | |
| 13.00 | From Coder to Architect: Five Mental Models to Handle Difficult Client | Choirul Amri, SEA Data Analytics Engineer Google Cloud |
| 14.00 | Agentic Engineering in Practice | Ichsan Rahardianto, Customer Solutions Consultant Google Cloud |
| 15.00 | Intro to the .NET Vibe Coding Community | Ibnu Fadhil, Founder Gravicode Studios |

Setiap sesi ditutup dengan Q&A 5–10 menit.
