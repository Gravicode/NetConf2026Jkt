# Demo .NET Conf 2026 Jakarta

| Folder | Isi | Tipe |
|---|---|---|
| `AgentFrameworkHarness`, `ExtensionsAIHarness`, `SemanticKernelHarness` | Agent harness dengan fitur sama di tiga library (dijelaskan di bawah) | Console |
| [`AguiBlazorDemo`](AguiBlazorDemo/README.md) | AG-UI + Blazor AI Components: concierge acara dengan typed tool block, frontend tool, dan persetujuan panitia | Blazor Server (.NET 11) |
| [`DocumentExtractionDemo`](DocumentExtractionDemo/README.md) | `Microsoft.Extensions.DocumentExtraction`: PdfPig vs vision model vs fallback, 5 contoh dokumen | Avalonia (.NET 11) |
| [`DecisionDemo`](DecisionDemo/README.md) | Microsoft-Decision-1.1: 7 use case (choice, score, noul, gambar, ranking) | Avalonia (.NET 11) |

Semua API key ada di file lokal yang masuk `.gitignore` (`App.config`, `appsettings.Local.json`). Tiap project menyertakan file `*.example` sebagai contoh.

Screenshot semua aplikasi: [`docs/demo`](../docs/demo/README.md).

# Agent Harness

Tiga console app C# dengan fitur yang **sama persis**, dibangun dengan tiga library berbeda supaya mudah dibandingkan:

| Folder | Library | Konsep "agent" |
|---|---|---|
| `AgentFrameworkHarness` | Microsoft Agent Framework (`Microsoft.Agents.AI`) | `AIAgent`, sub-agent lewat `agent.AsAIFunction()`, middleware `.Use(...)` |
| `ExtensionsAIHarness` | Microsoft.Extensions.AI saja | `IChatClient` + `UseFunctionInvocation()`, sub-agent = `AIFunction` buatan sendiri |
| `SemanticKernelHarness` | Semantic Kernel | `Kernel` + plugins, `FunctionChoiceBehavior.Auto()`, `IAutoFunctionInvocationFilter` |

## Fitur & lokasi kode

Setiap fitur ditandai dengan `#region Fitur: ...` di source code.

| Fitur | File |
|---|---|
| Tool calling ke internet (Tavily) | `Tools.cs` → *Web search* |
| Eksekusi command/shell (dengan konfirmasi) | `Tools.cs` → *Eksekusi script* |
| Operasi file & folder | `Tools.cs` → *Operasi file & folder* |
| Generator gambar (MAI-Image-2.6-Flash) | `Tools.cs` → *Generator gambar* |
| Compaction konteks (batas token bisa diatur) | `Compaction.cs` |
| Sub-agents: researcher, coder, designer | `Program.cs` → *Agent & sub-agents* |
| Memories per session id (`memories/<id>.md`) | `Memory.cs` |
| Skills dari `~/.claude/skills` & `~/.codex/skills` | `Skills.cs` |
| MCP dari `mcp.json` di samping executable (nama tool otomatis jadi `<server>_<tool>` agar tidak bentrok) | `Mcp.cs`, `mcp.json` |
| Log/status (tool call, memory, compaction, sub-agent) | `Ui.cs` (Spectre.Console) |
| Persona / system prompt agent (`Agent.Persona` di App.config, `/persona`) | `Config.cs`, `Program.cs` → `Instructions()` |
| Konfigurasi model & API key | `Config.cs`, `App.config` |

File `Config.cs`, `Ui.cs`, `Tools.cs`, `Memory.cs`, `Skills.cs`, `Mcp.cs` isinya sama di ketiga project. Yang berbeda hanya `Program.cs`, ditambah `Compaction.cs` di versi Semantic Kernel karena memakai `ChatHistory`.

## Menjalankan

```bash
cd AgentFrameworkHarness        # atau ExtensionsAIHarness / SemanticKernelHarness
dotnet run                      # session "default"
dotnet run -- proyek-a          # session "proyek-a": memorinya dimuat ulang
```

`App.config` berisi API key dan sudah masuk `.gitignore`. Untuk mesin lain, salin `App.config.example` ke tiap project lalu isi key-nya.

## Slash commands

| Perintah | Fungsi |
|---|---|
| `/model` atau `/model sonnet` | Pilih model: Azure OpenAI (gpt-5.6-luna, gpt-5-mini), DeepSeek, Anthropic |
| `/mcp`, `/mcp connect` | Cek status / (re)connect server MCP |
| `/session [id]` | Load session id tertentu beserta memorinya |
| `/memory` | Lihat memori session aktif |
| `/skills` | Daftar skill yang dimuat |
| `/compact`, `/maxtokens <n>` | Paksa compaction / atur batas token (compaction otomatis di 80%) |
| `/persona [teks]`, `/persona reset` | Lihat / ganti persona agent, atau kembalikan ke nilai App.config |
| `/clear`, `/help`, `/exit` | Hapus riwayat, bantuan, keluar |

## Contoh prompt untuk demo

- `Nama saya Ibnu, saya suka C#. Ingat ya.` → tool `remember`, lalu `/exit` dan `dotnet run -- default` untuk melihat memori dimuat lagi.
- `Delegasikan: researcher cari fitur baru C# 15, designer buat logo maskot robot ungu.` → beberapa sub-agent sekaligus.
- `Buat console app hello world di folder hello lalu jalankan.` → file ops + shell (minta konfirmasi).
- `Cari di Microsoft Learn cara pakai HybridCache.` → tool dari MCP `microsoft-learn`.
- `/maxtokens 1500` lalu ngobrol beberapa giliran → compaction otomatis terlihat di log.
