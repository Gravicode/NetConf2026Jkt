using Microsoft.AspNetCore.Components.AI;

namespace AguiBlazorDemo.Agent;

#region Fitur: typed tool block (Blazor AI Components)
// [ToolBlock] menghubungkan panggilan tool dengan kelas C#. Source generator mengisi properti
// dari argumen ([ToolParameter]) dan hasil tool ([ToolResult]), lalu UI merendernya
// dengan <BlockRenderer TBlock="AgendaBlock">, bukan sebagai teks JSON.

[ToolBlock("get_agenda")]
public partial class AgendaBlock : FunctionInvocationContentBlock
{
    [ToolParameter(Name = "fromTime")] public string? FromTime { get; set; }
    [ToolResult(Name = "date")] public string? Date { get; set; }
    [ToolResult(Name = "venue")] public string? Venue { get; set; }
    [ToolResult(Name = "sessions")] public List<SessionInfo>? Sessions { get; set; }
}

[ToolBlock("get_speaker")]
public partial class SpeakerBlock : FunctionInvocationContentBlock
{
    [ToolParameter(Name = "name")] public string? Query { get; set; }
    [ToolResult(Name = "name")] public string? Name { get; set; }
    [ToolResult(Name = "role")] public string? SpeakerRole { get; set; }
    [ToolResult(Name = "sessionTime")] public string? SessionTime { get; set; }
    [ToolResult(Name = "sessionTitle")] public string? SessionTitle { get; set; }
}
#endregion
