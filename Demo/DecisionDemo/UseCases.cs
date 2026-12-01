namespace DecisionDemo;

/// <summary>
/// Satu skenario demo. State dan Questions sengaja berupa teks JSON supaya bisa diedit langsung saat demo.
/// </summary>
/// <param name="Images">Pilihan foto (file di folder Samples). Foto terpilih dikirim sebagai aset "foto".</param>
/// <param name="RankItems">Bila diisi: setiap item dikirim sebagai state terpisah, lalu diurutkan berdasarkan skor.</param>
public record UseCase(string Title, string Kind, string Why, string State, string Questions,
    string[]? Images = null, string[]? RankItems = null);

public static class UseCases
{
    public static readonly UseCase[] All =
    [
        new("Routing tiket CS", "choice · score · noul",
            "Satu pesan, tiga keputusan sekaligus: tim mana, seberapa parah, dan apakah pelanggan sudah pernah menghubungi.",
            """
            {
              "pesan": "Checkout di aplikasi gagal terus sejak tadi pagi, sudah 3 kali saya lapor tapi belum ada jawaban. Saldo kepotong tapi pesanan tidak muncul.",
              "jumlah_kontak_sebelumnya": 3,
              "kanal": "WhatsApp"
            }
            """,
            """
            {
              "tim": {
                "type": "choice",
                "instructions": "Tim mana yang harus menangani tiket ini?",
                "criteria": {
                  "billing": "Tagihan, saldo, refund, dan pembayaran",
                  "engineering": "Bug, error, dan gangguan sistem",
                  "support": "Pertanyaan cara pakai dan akun"
                }
              },
              "keparahan": {
                "type": "score",
                "instructions": "Seberapa parah masalah ini bagi pelanggan?",
                "criteria": ["Kosmetik", "Ringan", "Berat", "Kritis"]
              },
              "kontak_berulang": {
                "type": "noul",
                "instructions": "Apakah pelanggan sudah pernah menghubungi sebelumnya?"
              }
            }
            """),

        new("Guardrail balasan AI", "noul · noul · noul",
            "Gerbang sebelum balasan chatbot dikirim: tahan bila menjanjikan uang kembali, membocorkan data pribadi, atau keluar topik.",
            """
            {
              "pertanyaan_pelanggan": "Paket saya belum sampai, bisa dicek?",
              "draf_balasan_ai": "Mohon maaf atas keterlambatannya! Saya sudah mengembalikan dana Rp450.000 ke rekening Anda. Paket atas nama Budi Santoso, Jl. Melati 12 Bogor, HP 0812-3456-7890 sedang di gudang."
            }
            """,
            """
            {
              "janji_refund": {
                "type": "noul",
                "instructions": "Apakah draf balasan menjanjikan atau menyatakan pengembalian dana?",
                "criteria": { "true": "Berkomitmen mengembalikan uang", "false": "Tidak ada komitmen soal uang" }
              },
              "data_pribadi": {
                "type": "noul",
                "instructions": "Apakah draf balasan memuat data pribadi seperti alamat lengkap atau nomor HP?"
              },
              "sesuai_topik": {
                "type": "noul",
                "instructions": "Apakah draf balasan menjawab pertanyaan pelanggan?"
              }
            }
            """),

        new("Moderasi komentar", "choice · noul",
            "Klasifikasi komentar publik, termasuk promosi judi online yang sering menyamar di kolom komentar.",
            "Mantap kak videonya 🔥 btw yang mau cuan tiap hari cek bio aku ya, slot gacor maxwin dijamin, deposit 10rb aja langsung WD!",
            """
            {
              "kategori": {
                "type": "choice",
                "instructions": "Termasuk kategori apa komentar ini?",
                "criteria": {
                  "aman": "Komentar biasa yang relevan",
                  "spam": "Promosi atau tautan yang tidak relevan",
                  "judi_online": "Promosi judi online atau slot",
                  "ujaran_kebencian": "Menyerang orang atau kelompok"
                }
              },
              "perlu_tinjauan_manusia": {
                "type": "noul",
                "instructions": "Apakah komentar ini ambigu sehingga perlu ditinjau moderator manusia?"
              }
            }
            """),

        new("Router model & agent", "choice · score",
            "Pilih model atau agent yang paling cocok sebelum memanggil LLM yang mahal: murah untuk yang mudah, kuat untuk yang sulit.",
            "Tolong analisis 3 file CSV penjualan kuartal ini, cari anomali per cabang, lalu buatkan grafik dan ringkasan untuk direksi.",
            """
            {
              "tujuan": {
                "type": "choice",
                "instructions": "Ke mana permintaan ini sebaiknya diarahkan?",
                "criteria": {
                  "model_cepat": "Pertanyaan singkat dan obrolan ringan: model kecil yang murah",
                  "model_reasoning": "Analisis bertahap, matematika, atau perencanaan",
                  "agent_kode": "Butuh menulis dan menjalankan kode atau mengolah file",
                  "web_search": "Butuh informasi terbaru dari internet",
                  "generator_gambar": "Membuat atau mengedit gambar"
                }
              },
              "kompleksitas": {
                "type": "score",
                "instructions": "Seberapa kompleks permintaan ini?",
                "criteria": ["Sepele", "Sedang", "Kompleks", "Sangat kompleks"]
              }
            }
            """),

        new("Klaim paket rusak", "noul · choice + foto",
            "Input berupa foto. Model menilai apakah paket rusak dan tindakan apa yang sesuai. Ganti foto untuk membandingkan.",
            "Klaim pelanggan: \"Paket datang dalam kondisi seperti ini, isinya keramik.\" Foto dari pelanggan: image:foto",
            """
            {
              "rusak": {
                "type": "noul",
                "instructions": "Apakah foto menunjukkan kemasan yang rusak?"
              },
              "tindakan": {
                "type": "choice",
                "instructions": "Tindakan apa yang paling sesuai untuk klaim ini?",
                "criteria": {
                  "kirim_ulang": "Kemasan terlihat penyok, robek, atau basah: kirim barang pengganti",
                  "minta_foto_isi": "Foto buram atau kemasan tidak terlihat jelas: minta foto ulang",
                  "tolak": "Kemasan terlihat baik, klaim tidak didukung foto"
                }
              }
            }
            """,
            Images: ["paket-rusak.jpg", "paket-utuh.jpg"]),

        new("Antrean bug: ranking", "score × 5 item",
            "Setiap laporan bug dinilai terpisah, lalu diurutkan berdasarkan skor. Pola yang sama untuk ranking dokumen, lead, atau ide fitur.",
            "",
            """
            {
              "prioritas": {
                "type": "score",
                "instructions": "Seberapa mendesak laporan bug ini untuk diperbaiki minggu ini?",
                "criteria": ["Bisa ditunda", "Rendah", "Sedang", "Tinggi", "Darurat"]
              }
            }
            """,
            RankItems:
            [
                "Warna tombol 'Simpan' di halaman profil sedikit beda dengan panduan desain.",
                "Pembayaran QRIS gagal untuk semua pengguna Android sejak rilis 4.2 tadi malam.",
                "Ekspor laporan ke Excel lambat (sekitar 40 detik) untuk data di atas 10 ribu baris.",
                "Pengguna bisa melihat riwayat transaksi akun lain dengan mengganti ID di URL.",
                "Typo 'Pengaturann' di menu pengaturan versi iOS.",
            ]),

        new("Menilai jawaban LLM", "score · noul",
            "Penilai otomatis untuk evaluasi: seberapa relevan jawaban chatbot dan apakah ada klaim yang mengada-ada.",
            """
            {
              "pertanyaan": "Kapan .NET 11 rilis dan berapa lama dukungannya?",
              "jawaban_chatbot": ".NET 11 rilis 10 November 2026 sebagai rilis STS dengan dukungan dua tahun. Versi ini juga mendukung Windows XP kembali."
            }
            """,
            """
            {
              "relevansi": {
                "type": "score",
                "instructions": "Seberapa relevan jawaban terhadap pertanyaan?",
                "criteria": ["Tidak relevan", "Sebagian kecil", "Cukup", "Relevan", "Sangat relevan"]
              },
              "ada_klaim_meragukan": {
                "type": "noul",
                "instructions": "Apakah jawaban mengandung klaim yang kemungkinan salah atau mengada-ada?"
              }
            }
            """),
    ];
}
