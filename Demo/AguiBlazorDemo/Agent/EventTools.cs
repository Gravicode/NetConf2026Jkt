using System.ComponentModel;
using System.Text.Json.Serialization;

namespace AguiBlazorDemo.Agent;

// Nama JSON camelCase dibuat eksplisit agar typed block di UI bisa membaca hasil tool apa adanya.
public record SessionInfo(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("time")] string Time,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("speaker")] string Speaker,
    [property: JsonPropertyName("role")] string Role);
public record AgendaResult(string Date, string Venue, List<SessionInfo> Sessions);
public record SpeakerResult(string Name, string Role, string SessionTime, string SessionTitle);
public record SeatResult(string TicketCode, string SessionId, string SessionTitle, string Time, string AttendeeName);

#region Fitur: tool di sisi server (dijalankan agent, hasilnya dikirim ke UI lewat AG-UI)
/// <summary>Data acara .NET Conf 2026 Jakarta. Tool-tool ini dipanggil model di server.</summary>
public static class EventTools
{
    public const string Date = "Selasa, 1 Desember 2026";
    public const string Venue = "DANA Indonesia, Capital Place Lt. 17 · Keraton Training Room";

    static readonly List<SessionInfo> Sessions =
    [
        new("S1", "09.00", "Opening", "Norman Sasono", "CTO, DANA Indonesia"),
        new("S2", "09.35", "Agentic AI and Frontier Transformation", "Irving Hutagalung", "Customer Success Director, Microsoft"),
        new("S3", "10.05", "DevSecOps in the AI Era", "Fuady Rosma Hidayat", "CEO, Vioren Informatika Teknologi"),
        new("S4", "11.05", "Building Modern .NET with Azure Board and AI", "Ridi Ferdiana", "Microsoft MVP – Dev Tech"),
        new("BRK", "12.00", "ISHOMA: istirahat, salat, makan siang", "-", "-"),
        new("S5", "13.00", "From Coder to Architect: Five Mental Models to Handle Difficult Client", "Choirul Amri", "SEA Data Analytics Engineer, Google Cloud"),
        new("S6", "14.00", "Agentic Engineering in Practice", "Ichsan Rahardianto", "Customer Solutions Consultant, Google Cloud"),
        new("S7", "15.00", "Intro to the .NET Vibe Coding Community (and the crazy stuff we've made)", "Ibnu Fadhil", "Founder, Gravicode Studios"),
        new("END", "16.00", "Penutupan & foto bersama", "-", "-"),
    ];

    #region Fitur: metode tool server
    [Description("Mengambil agenda .NET Conf 2026 Jakarta. Bisa difilter jam mulai minimum (format HH.mm) dan kata kunci judul/pembicara.")]
    public static AgendaResult GetAgenda(
        [Description("Jam mulai minimum, misalnya 13.00. Kosongkan untuk semua sesi.")] string? fromTime = null,
        [Description("Kata kunci judul atau nama pembicara. Kosongkan untuk semua.")] string? keyword = null)
    {
        var list = Sessions
            .Where(s => string.IsNullOrWhiteSpace(fromTime) || string.CompareOrdinal(s.Time, fromTime.Replace(':', '.')) >= 0)
            .Where(s => string.IsNullOrWhiteSpace(keyword)
                        || s.Title.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                        || s.Speaker.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            .ToList();
        return new AgendaResult(Date, Venue, list);
    }

    [Description("Mencari profil pembicara berdasarkan nama (boleh sebagian).")]
    public static SpeakerResult? GetSpeaker([Description("Nama pembicara")] string name) =>
        Sessions.Where(s => s.Speaker.Contains(name, StringComparison.OrdinalIgnoreCase))
            .Select(s => new SpeakerResult(s.Speaker, s.Role, s.Time, s.Title)).FirstOrDefault();

    #endregion

    /// <summary>Dipanggil BookingDesk (frontend tool) setelah panitia menekan Setujui.</summary>
    [Description("Memesan kursi untuk peserta pada satu sesi. Mengembalikan kode tiket.")]
    public static SeatResult ReserveSeat(
        [Description("Id sesi, misalnya S6")] string sessionId,
        [Description("Nama peserta")] string attendeeName)
    {
        var s = Sessions.FirstOrDefault(x => x.Id.Equals(sessionId, StringComparison.OrdinalIgnoreCase))
                ?? throw new ArgumentException($"Sesi {sessionId} tidak ditemukan.");
        var code = $"NC26-{s.Id}-{Random.Shared.Next(1000, 9999)}";
        return new SeatResult(code, s.Id, s.Title, s.Time, attendeeName);
    }
}
#endregion
