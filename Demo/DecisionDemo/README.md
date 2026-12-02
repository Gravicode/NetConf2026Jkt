# Meja Keputusan: Microsoft-Decision-1.1

Aplikasi desktop **Avalonia** untuk mencoba model **Microsoft-Decision-1.1** di Microsoft Foundry. Model ini tidak menulis jawaban. Ia **memilih** (`choice`), **menilai** (`score`), atau menjawab **ya/tidak** (`noul`), lengkap dengan probabilitas yang bisa Anda beri ambang sendiri.

![Klaim paket rusak](docs/klaim-paket.png)

## Skenario

| Skenario | Jenis pertanyaan | Inti demo |
|---|---|---|
| Routing tiket CS | choice · score · noul | Arahkan tiket ke tim, nilai tingkat urgensi, deteksi pelanggan ingin berhenti |
| Guardrail balasan AI | noul × 3 | Cek balasan chatbot: menjanjikan refund? membocorkan data pribadi? |
| Moderasi komentar | choice · noul | Klasifikasi komentar, termasuk promosi judi online |
| Router model & agent | choice · score | Pilih model/agent yang tepat dan perkirakan kompleksitas |
| Klaim paket rusak + foto | noul · choice + **gambar** | Foto dikirim sebagai aset `image:foto`; ganti foto rusak ↔ utuh untuk membandingkan |
| Antrean bug: ranking | score × 5 item | Lima laporan bug dinilai paralel lalu diurutkan |
| Menilai jawaban LLM | score · noul | Decision model sebagai *judge* untuk jawaban LLM lain |

Tiap kartu hasil menampilkan probabilitas per opsi. Untuk `noul`, slider **ambang** langsung mengubah verdict YA/TIDAK tanpa memanggil model lagi.

## Kode C# untuk tiap kasus

Toggle **Kasus | Kode C#** di kartu tengah mengganti input dengan program C# yang setara. Isinya `HttpClient` biasa tanpa SDK, dengan endpoint dan key dibaca dari `DECISION_ENDPOINT` dan `DECISION_API_KEY`. Kode ini dibuat ulang dari input yang sedang tampil: mengubah state, pertanyaan, atau foto langsung mengubah kodenya. Isinya mencakup:

- body request lengkap (foto dikirim sebagai aset base64),
- cara membaca jawaban `choice`, `score`, dan `noul` (dengan ambang),
- untuk ranking, `Task.WhenAll` atas semua item lalu diurutkan.

Kode untuk ketujuh kasus sudah dicek bisa dikompilasi. Tiga di antaranya (routing tiket, klaim paket, ranking) juga sudah dijalankan terhadap API.

![Kode C#](docs/kode-csharp.png)

## Lokasi kode

| File | Isi |
|---|---|
| `DecisionClient.cs` | Panggilan REST `POST {resource}/providers/microsoft/v1/systemone` (header `api-key`), parsing `answers` + `usage` |
| `UseCases.cs` | Ketujuh skenario: `state`, `questions` (instructions + criteria), aset gambar |
| `CodeSamples.cs` | Generator kode C# untuk toggle **Kode C#** |
| `CodeView.cs`, `CodeTokens.cs` | Panel kode dengan nomor baris, pewarnaan sintaks, dan tombol Salin (sama dengan demo DocumentExtraction) |
| `Visuals.cs` | Kontrol custom: `ScaleRuler` (penggaris skor + jarum) dan `GateMeter` (ambang) |
| `MainWindow.axaml(.cs)` | Tata letak 3 kolom, kartu hasil, mode `--snapshot` |

## Menjalankan

Butuh **.NET 11 SDK** dan deployment Microsoft-Decision-1.1 di Foundry.

```bash
cd DecisionDemo
cp App.config.example App.config    # isi endpoint, API key, dan NAMA DEPLOYMENT
dotnet run
```

- `Decision.Deployment` harus berisi **nama deployment** Anda, bukan nama model.
- Endpoint boleh diakhiri `/models`; akhiran itu dibuang otomatis.
- Gambar minimal berukuran 280 px per sisi.
- `App.config` masuk `.gitignore`.

Screenshot tanpa membuka jendela: `dotnet run -- --snapshot 4 out.png`.
