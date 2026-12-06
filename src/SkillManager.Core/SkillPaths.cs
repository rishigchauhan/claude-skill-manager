namespace SkillManager.Core;

public static class SkillPaths
{
    /// <summary>
    /// Personal skills folder that Claude Code loads in every project:
    /// ~/.claude/skills (on Windows, %USERPROFILE%\.claude\skills).
    /// </summary>
    public static string PersonalSkillsDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "skills");

    /// <summary>Where this app keeps its settings, cache and removed-skill backups.</summary>
    public static string AppDataDir
    {
        get
        {
            var overridden = Environment.GetEnvironmentVariable("SKILL_MANAGER_HOME");
            if (!string.IsNullOrWhiteSpace(overridden)) return overridden;
            var baseDir = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create);
            return Path.Combine(baseDir, "ClaudeSkillManager");
        }
    }
}
