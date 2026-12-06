namespace SkillManager.Core;

/// <summary>Finds skill folders (folders with a SKILL.md) under a root folder.</summary>
public static class SkillScanner
{
    private static readonly HashSet<string> SkippedFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git", "node_modules", "bin", "obj", ".venv", "venv", "__pycache__", ".idea", ".vs",
    };

    public const int MaxDepth = 8;

    public static IReadOnlyList<SkillInfo> Scan(string root, string sourceId = "", CancellationToken ct = default)
    {
        var results = new List<SkillInfo>();
        if (!Directory.Exists(root)) return results;
        Walk(root, root, 0, sourceId, results, ct);
        return results.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static void Walk(string root, string dir, int depth, string sourceId, List<SkillInfo> results, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        if (SkillParser.FindSkillFile(dir) is not null)
        {
            var relative = Path.GetRelativePath(root, dir).Replace('\\', '/');
            try
            {
                results.Add(SkillParser.Parse(dir, sourceId, relative == "." ? "" : relative));
            }
            catch (IOException) { /* unreadable file: skip it */ }
            catch (UnauthorizedAccessException) { }
            // A skill folder can hold helper folders; don't look for skills inside it.
            return;
        }

        if (depth >= MaxDepth) return;

        IEnumerable<string> children;
        try
        {
            children = Directory.EnumerateDirectories(dir);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (var child in children.OrderBy(c => c, StringComparer.OrdinalIgnoreCase))
        {
            var info = new DirectoryInfo(child);
            if (SkippedFolders.Contains(info.Name)) continue;
            if (info.LinkTarget is not null) continue; // don't follow links out of the source
            Walk(root, child, depth + 1, sourceId, results, ct);
        }
    }
}
