# Concierge: AG-UI + Blazor AI Components

Concierge acara .NET Conf 2026 Jakarta. Agent berjalan di server dengan **Microsoft Agent Framework**, diekspos lewat protokol **AG-UI** (`MapAGUIServer`), lalu dipakai halaman **Blazor** lewat `AGUIChatClient` + **Blazor AI Components** (`UIAgent`, `MessageList`, `BlockRenderer`).

![Concierge](docs/concierge.png)

## Kode di balik layar

Klik lapisan di panel **Jalur pesan**, tombol `</> kode` di kartu tool, atau **Lihat kode** di header. Sebuah laci akan terbuka dengan kode untuk bagian itu: typed block, klien AG-UI, endpoint, agent, tool server, frontend tool, dan persetujuan.

Kode di laci adalah **source asli aplikasi ini**. File sumbernya di-embed ke assembly (lihat `AguiBlazorDemo.csproj`) lalu dipotong per `#region Fitur: ...` oleh `Code/SourceSnippets.cs`, lengkap dengan nomor baris aslinya. Jadi yang tampil selalu sama dengan yang berjalan.

![Laci kode](docs/kode.png)

## Jalur pesan

```
Blazor (UIAgent · MessageList · BlockRenderer)
   └─ AGUIChatClient            IChatClient yang bicara AG-UI
        └─ POST /agent          event stream (SSE): teks, tool call, hasil tool
             └─ MapAGUIServer   Microsoft Agent Framework · AIAgent
                  └─ Azure OpenAI (gpt-5-mini) + tool server
```

## Fitur & lokasi kode

| Fitur | Yang terlihat di layar | File |
|---|---|---|
| Agent + endpoint AG-UI | Semua jawaban mengalir lewat `/agent` | `Program.cs` → *agent di server*, *endpoint AG-UI* |
| Tool server | `get_agenda`, `get_speaker` dijalankan agent | `Agent/EventTools.cs` |
| Typed tool block | Hasil `get_agenda` jadi deretan **tiket**, `get_speaker` jadi kartu pembicara (bukan JSON) | `Agent/Blocks.cs` (`[ToolBlock]`, `[ToolResult]`), `Components/Chat/AgendaTickets.razor`, `SpeakerCard.razor` |
| Frontend tool (UI action) | `add_to_my_schedule` mengisi panel **Jadwal saya** | `Components/Pages/Home.razor` → *UI action*, `Components/Chat/UiActionRunner.razor` |
| Human-in-the-loop | `reserve_seat` menunggu panitia menekan **Setujui / Tolak**, lalu stempel + kode tiket | `Agent/BookingDesk.cs`, `Components/Chat/SeatApproval.razor` |
| Klien AG-UI + `UIAgent` | `AGUIChatClient` dibungkus `UIAgent`, block hasil source generator didaftarkan | `Components/Pages/Home.razor` → *klien AG-UI + UIAgent* |
| Tema | Token `--sc-ai-*` bawaan komponen ditimpa | `wwwroot/app.css` |
| Laci kode | Potongan source per `#region`, pewarnaan sintaks, tombol Salin | `Code/SourceSnippets.cs`, `Code/CodeTokens.cs`, `Components/Code/CodeDrawer.razor` |

## Menjalankan

Butuh **.NET 11 SDK**.

```bash
cd AguiBlazorDemo
cp appsettings.Local.example.json appsettings.Local.json   # isi endpoint & API key Azure OpenAI
dotnet run
```

Buka `http://localhost:5283`. `appsettings.Local.json` berisi API key dan masuk `.gitignore`.

## Contoh prompt

Empat kartu di layar awal langsung mengirim prompt ini:

- `Sesi apa saja setelah makan siang?` → typed block, tiket sesi 13.00–16.00
- `Siapa Ichsan Rahardianto?` → kartu pembicara
- `Pesankan kursi untuk sesi Agentic Engineering atas nama Budi Santoso` → kartu persetujuan; klik **Setujui** untuk mendapat kode tiket, atau **Tolak** untuk melihat agent menanggapi penolakan
- `Simpan sesi vibe coding ke jadwal saya` → UI action mengisi panel kanan

## Catatan preview

- Semua paket AI di demo ini masih preview (`Microsoft.AspNetCore.Components.AI 0.1.0-preview`, `Microsoft.Agents.AI.Hosting.AGUI.AspNetCore 1.28.0-preview`).
- Persetujuan dibuat sebagai **frontend tool** yang baru dijalankan setelah tombol Setujui ditekan. Jalur lain, yaitu `ApprovalRequiredAIFunction` di server yang dikirim sebagai *interrupt/resume* AG-UI, sempat dicoba. Di versi paket saat ini jalur itu belum stabil: resume gagal dengan `same key has already been added`, dan model bisa memanggil ulang tool.
- Sesi percakapan tidak disimpan di server. Untuk produksi, tambahkan session store, isolasi per user, dan autentikasi pada endpoint `/agent`.
