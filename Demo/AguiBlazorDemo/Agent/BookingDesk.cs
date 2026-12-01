using System.ComponentModel;

namespace AguiBlazorDemo.Agent;

#region Fitur: human-in-the-loop lewat frontend tool
/// <summary>
/// Meja panitia per sesi Blazor (scoped per circuit). Tool <c>reserve_seat</c> dijalankan di sisi UI:
/// agent hanya bisa meminta, panitia yang menekan Setujui atau Tolak, lalu hasilnya dikirim balik
/// ke agent lewat AG-UI sebagai hasil tool.
/// </summary>
public sealed class BookingDesk
{
    /// <summary>Keputusan panitia untuk panggilan yang sedang dijalankan.</summary>
    public bool Approved { get; set; }

    [Description("Memesan kursi untuk peserta pada satu sesi. Panitia harus menyetujui di layar sebelum kursi dipesan.")]
    public object ReserveSeat(
        [Description("Id sesi, misalnya S6")] string sessionId,
        [Description("Nama peserta")] string attendeeName) =>
        Approved
            ? EventTools.ReserveSeat(sessionId, attendeeName)
            : "Ditolak panitia. Kursi tidak dipesan; jangan coba memesan ulang kecuali user memintanya.";
}
#endregion
