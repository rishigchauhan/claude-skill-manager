using System.IO.Compression;

namespace SkillManager.Core;

/// <summary>
/// Packs a skill as a ZIP for the Claude app (Customize &gt; Skills &gt; Upload a skill).
/// The ZIP holds one folder named after the skill, with SKILL.md inside it.
/// </summary>
public static class ZipExporter
{
    public static string Export(SkillInfo skill, string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        var folderName = SkillParser.SafeFolderName(skill.Name);
        var zipPath = Path.Combine(outputDirectory, folderName + ".zip");
        if (File.Exists(zipPath)) File.Delete(zipPath);

        using var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create);
        foreach (var file in FileOps.EnumerateSkillFiles(skill.FolderPath))
        {
            var relative = file.Relative;
            // Make sure the main file is called exactly SKILL.md inside the zip.
            if (string.Equals(relative, SkillParser.SkillFileName, StringComparison.OrdinalIgnoreCase))
                relative = SkillParser.SkillFileName;
            archive.CreateEntryFromFile(file.Full, $"{folderName}/{relative}", CompressionLevel.Optimal);
        }
        return zipPath;
    }
}
