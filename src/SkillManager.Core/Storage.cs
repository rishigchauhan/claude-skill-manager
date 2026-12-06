using System.Text.Json;

namespace SkillManager.Core;

public sealed class AppSettings
{
    public List<SkillSource> Sources { get; set; } = [];

    /// <summary>Folder skills are installed into. Null means the personal Claude Code folder (~/.claude/skills).</summary>
    public string? InstallDirectory { get; set; }

    public static AppSettings CreateDefault() => new()
    {
        Sources =
        [
            SkillSource.GitHub("anthropics/skills/skills"),
            SkillSource.GitHub("rishigchauhan/claude-skill-manager/skills"),
        ],
    };
}

/// <summary>What the app remembers about a skill it installed, so it can update it later.</summary>
public sealed record InstallRecord
{
    public required string SkillName { get; init; }
    public required SkillSource Source { get; init; }
    public string RelativePath { get; init; } = "";
    public required string Hash { get; init; }
    public DateTimeOffset InstalledAt { get; init; }
}

/// <summary>Reads and writes small JSON files atomically.</summary>
public static class JsonStore
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public static T Load<T>(string path, Func<T> fallback)
    {
        if (!File.Exists(path)) return fallback();
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options) ?? fallback();
        }
        catch (JsonException)
        {
            // Keep the broken file for the user and start fresh.
            File.Copy(path, path + ".broken", overwrite: true);
            return fallback();
        }
    }

    public static void Save<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(value, Options));
        File.Move(temp, path, overwrite: true);
    }
}
