using System.ClientModel;
using AguiBlazorDemo.Agent;
using AguiBlazorDemo.Components;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.Extensions.AI;
using OpenAI;

var builder = WebApplication.CreateBuilder(args);

// API key ada di appsettings.Local.json (tidak ikut ke git). Contoh: appsettings.Local.example.json
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true);

builder.Services.AddRazorComponents().AddInteractiveServerComponents();

#region Fitur: agent di server (Microsoft Agent Framework)
// IChatClient ke Azure OpenAI (endpoint /openai/v1/ kompatibel OpenAI).
var ai = builder.Configuration.GetSection("AzureOpenAI");
IChatClient chatClient = new OpenAIClient(
        new ApiKeyCredential(ai["ApiKey"] ?? ""),
        new OpenAIClientOptions { Endpoint = new Uri(ai["Endpoint"] ?? "https://localhost/") })
    .GetChatClient(ai["Model"] ?? "gpt-5-mini")
    .AsIChatClient();

AIAgent concierge = chatClient.AsAIAgent(
    name: "concierge",
    instructions: $"""
        Kamu concierge .NET Conf 2026 Jakarta ({EventTools.Date}, {EventTools.Venue}).
        Jawab singkat dalam bahasa Indonesia yang ramah.
        - Untuk pertanyaan jadwal atau sesi, SELALU panggil get_agenda; UI akan menampilkan hasilnya sebagai tiket, jadi jangan ulangi daftar lengkapnya dalam teks.
        - Untuk pertanyaan tentang pembicara, panggil get_speaker.
        - Untuk memesan kursi, panggil reserve_seat dengan id sesi (S1..S7). Tool ini dijalankan di UI setelah panitia menyetujui; panggil sekali saja.
        - Jika user ingin menyimpan sesi ke jadwalnya, panggil add_to_my_schedule (tool ini berjalan di UI user).
        """,
    // Tool server: dijalankan agent di sini. Tool frontend (reserve_seat, add_to_my_schedule)
    // dikirim klien lewat AG-UI pada setiap run dan dijalankan di sisi UI.
    tools:
    [
        AIFunctionFactory.Create(EventTools.GetAgenda, "get_agenda"),
        AIFunctionFactory.Create(EventTools.GetSpeaker, "get_speaker"),
    ]);
#endregion

#region Fitur: endpoint AG-UI
// Agent diekspos lewat protokol AG-UI (HTTP + Server-Sent Events) di /agent.
// Klien apa pun yang paham AG-UI (Blazor, React/CopilotKit, dll.) bisa memakainya.
builder.Services.AddAGUIServer();
#endregion

builder.Services.AddHttpClient();
builder.Services.AddScoped<BookingDesk>();
builder.Services.AddScoped<AguiBlazorDemo.Code.CodeDrawerState>();   // laci "Kode" di UI

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();

app.MapStaticAssets();
#region Fitur: endpoint AG-UI (map)
app.MapAGUIServer("/agent", concierge);   // POST /agent → event stream AG-UI
#endregion
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();
