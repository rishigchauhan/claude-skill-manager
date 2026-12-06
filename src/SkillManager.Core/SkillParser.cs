using System.Text.RegularExpressions;
using YamlDotNet.Serialization;

namespace SkillManager.Core;

/// <summary>Reads the YAML frontmatter of a SKILL.md file.</summary>
public static partial class SkillParser
{
    public const string SkillFileName = "SKILL.md";

    // Limits used by the Claude app's skill upload (name up to 64 chars, description up to 1024).
    public const int MaxNameLength = 64;
    public const int MaxDescriptionLength = 1024;

    private static readonly IDeserializer Yaml = new DeserializerBuilder().Build();

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex RecommendedName();

    /// <summary>Finds the SKILL.md file in a folder, whatever its letter case.</summary>
    public static string? FindSkillFile(string folder)
    {
        if (!Directory.Exists(folder)) return null;
        var exact = Path.Combine(folder, SkillFileName);
        if (File.Exists(exact)) return exact;
        return Directory.EnumerateFiles(folder)
            .FirstOrDefault(f => string.Equals(Path.GetFileName(f), SkillFileName, StringComparison.OrdinalIgnoreCase));
    }

    public static SkillInfo Parse(string folder, string sourceId = "", string relativePath = "")
    {
        var file = FindSkillFile(folder) ?? throw new FileNotFoundException($"No {SkillFileName} in {folder}");
        return ParseText(File.ReadAllText(file), folder, sourceId, relativePath);
    }

    public static SkillInfo ParseText(string text, string folder, string sourceId = "", string relativePath = "")
    {
        var warnings = new List<string>();
        var folderName = Path.GetFileName(Path.TrimEndingDirectorySeparator(folder));
        var fields = ReadFrontmatter(text, warnings, out var body);

        var name = GetString(fields, "name");
        var description = GetString(fields, "description");
        var license = GetString(fields, "license");

        if (string.IsNullOrWhiteSpace(name))
        {
            warnings.Add("No 'name' in the frontmatter, so the folder name is used.");
            name = folderName;
        }
        name = name.Trim();

        if (string.IsNullOrWhiteSpace(description))
        {
            warnings.Add("No 'description' in the frontmatter. Claude uses it to decide when to use the skill.");
            description = body.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? "";
        }
        description = description.Trim();

        if (name.Length > MaxNameLength)
            warnings.Add($"Name is longer than {MaxNameLength} characters; the Claude app may reject it.");
        if (!RecommendedName().IsMatch(name))
            warnings.Add("Name should use only lowercase letters, numbers and hyphens.");
        if (description.Length > MaxDescriptionLength)
            warnings.Add($"Description is longer than {MaxDescriptionLength} characters; the Claude app may reject it.");
        if (name.Contains('<') || name.Contains('>') || description.Contains('<') || description.Contains('>'))
            warnings.Add("Name or description contains < or >, which the Claude app may reject.");
        if (!string.Equals(name, folderName, StringComparison.Ordinal))
            warnings.Add($"Folder name '{folderName}' differs from skill name '{name}'. It is installed as '{SafeFolderName(name)}'.");

        return new SkillInfo
        {
            Name = name,
            Description = description,
            License = string.IsNullOrWhiteSpace(license) ? null : license.Trim(),
            FolderPath = folder,
            SourceId = sourceId,
            RelativePath = relativePath,
            Warnings = warnings,
        };
    }

    /// <summary>Turns a skill name into a folder name that is safe on Windows, macOS and Linux.</summary>
    public static string SafeFolderName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars().Concat(['<', '>', ':', '"', '/', '\\', '|', '?', '*']).ToHashSet();
        var chars = name.Trim().Select(c => invalid.Contains(c) || char.IsControl(c) ? '-' : c).ToArray();
        var result = new string(chars).Trim('.', ' ');
        if (result.Length == 0 || result is "." or "..") result = "skill";
        return result;
    }

    private static Dictionary<string, object?> ReadFrontmatter(string text, List<string> warnings, out string body)
    {
        text = text.TrimStart('﻿').Replace("\r\n", "\n");
        body = text;
        if (!text.StartsWith("---\n", StringComparison.Ordinal) && text.TrimEnd() != "---")
        {
            warnings.Add("SKILL.md does not start with a '---' frontmatter block.");
            return [];
        }

        var end = text.IndexOf("\n---", 3, StringComparison.Ordinal);
        if (end < 0)
        {
            warnings.Add("The frontmatter block is not closed with '---'.");
            return [];
        }

        var yaml = text[4..end];
        var afterMarker = text.IndexOf('\n', end + 4);
        body = afterMarker < 0 ? "" : text[(afterMarker + 1)..];

        try
        {
            var parsed = Yaml.Deserialize<Dictionary<string, object?>>(yaml);
            return parsed ?? [];
        }
        catch (Exception ex)
        {
            warnings.Add($"The frontmatter is not valid YAML: {ex.Message}");
            return [];
        }
    }

    private static string GetString(Dictionary<string, object?> fields, string key) =>
        fields.TryGetValue(key, out var value) && value is not null ? value.ToString() ?? "" : "";
}
