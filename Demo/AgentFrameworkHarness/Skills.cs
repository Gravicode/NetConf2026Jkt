using System.ComponentModel;
using Microsoft.Extensions.AI;

#region Fitur: Skills (dari folder default Claude / Codex)
// Skill = folder berisi SKILL.md (format Claude Code / Codex):
//   ---
//   name: pdf
//   description: Kapan skill ini dipakai...
//   ---
//   (instruksi lengkap)
//
// Agar hemat token, hanya NAMA + DESKRIPSI yang masuk ke instruksi agent.
// Isi lengkap baru dibaca saat agent memanggil tool "load_skill".
static class Skills
{
    public record Skill(string Name, string Description, string FilePath);

    public static List<Skill> All { get; private set; } = [];

    public static void Load()
    {
        All = [];
        foreach (string folder in Config.Get("Skills.Folders").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            string path = Environment.ExpandEnvironmentVariables(folder.Trim());
            if (!Directory.Exists(path)) continue;

            foreach (string file in Directory.EnumerateFiles(path, "SKILL.md", SearchOption.AllDirectories))
            {
                var header = ReadFrontMatter(file);
                string name = header.GetValueOrDefault("name", Path.GetFileName(Path.GetDirectoryName(file))!);
                if (All.Any(s => s.Name == name)) continue; // abaikan duplikat
                All.Add(new Skill(name, header.GetValueOrDefault("description", ""), file));
            }
        }
        Ui.Skill($"{All.Count} skill ditemukan di {Config.Get("Skills.Folders")}");
    }

    /// <summary>Teks ringkas daftar skill untuk dimasukkan ke instruksi agent.</summary>
    public static string Catalog() =>
        string.Join("\n", All.Select(s => $"- {s.Name}: {Ui.Short(s.Description, 200)}"));

    public static AITool Tool => AIFunctionFactory.Create(LoadSkill, "load_skill");

    [Description("Membaca instruksi lengkap sebuah skill. Panggil sebelum mengerjakan tugas yang cocok dengan skill tersebut.")]
    static string LoadSkill([Description("Nama skill")] string name)
    {
        var skill = All.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (skill is null) return $"Skill '{name}' tidak ditemukan.";

        Ui.Skill($"Load skill '{skill.Name}' dari {skill.FilePath}");
        return $"Folder skill: {Path.GetDirectoryName(skill.FilePath)}\n\n{File.ReadAllText(skill.FilePath)}";
    }

    /// <summary>Membaca blok "--- key: value ---" di awal SKILL.md.</summary>
    static Dictionary<string, string> ReadFrontMatter(string file)
    {
        var result = new Dictionary<string, string>();
        var lines = File.ReadLines(file).Take(40).ToList();
        if (lines.Count == 0 || lines[0].Trim() != "---") return result;

        foreach (string line in lines.Skip(1).TakeWhile(l => l.Trim() != "---"))
        {
            int colon = line.IndexOf(':');
            if (colon > 0 && !char.IsWhiteSpace(line[0]))
                result[line[..colon].Trim()] = line[(colon + 1)..].Trim().Trim('"', '\'');
        }
        return result;
    }
}
#endregion
