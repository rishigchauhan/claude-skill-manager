namespace SkillManager.Core;

/// <summary>A skill folder that contains a SKILL.md file.</summary>
public sealed record SkillInfo
{
    /// <summary>Skill name from the frontmatter, or the folder name when the frontmatter has none.</summary>
    public required string Name { get; init; }

    public string Description { get; init; } = "";

    /// <summary>Full path of the folder that holds SKILL.md.</summary>
    public required string FolderPath { get; init; }

    /// <summary>The license field from the frontmatter, if any.</summary>
    public string? License { get; init; }

    /// <summary>Id of the source this skill was found in (empty for installed skills).</summary>
    public string SourceId { get; init; } = "";

    /// <summary>Path of the skill folder relative to the root of its source.</summary>
    public string RelativePath { get; init; } = "";

    /// <summary>Problems found in SKILL.md. Empty means it looks fine.</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];

    public string SkillFilePath => Path.Combine(FolderPath, SkillParser.SkillFileName);
}
