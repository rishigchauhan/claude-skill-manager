using System.IO.Compression;

namespace SkillManager.Core;

public static class FileOps
{
    private static readonly HashSet<string> IgnoredNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git", ".DS_Store", "Thumbs.db", "desktop.ini", "__pycache__",
    };

    public sealed record SkillFile(string Full, string Relative);

    /// <summary>All files in a skill folder, minus junk such as .git and .DS_Store. Links are not followed.</summary>
    public static IEnumerable<SkillFile> EnumerateSkillFiles(string folder)
    {
        var stack = new Stack<string>();
        stack.Push(folder);
        while (stack.Count > 0)
        {
            var dir = stack.Pop();
            foreach (var file in Directory.EnumerateFiles(dir))
            {
                var info = new FileInfo(file);
                if (IgnoredNames.Contains(info.Name) || info.LinkTarget is not null) continue;
                yield return new SkillFile(file, Path.GetRelativePath(folder, file).Replace('\\', '/'));
            }
            foreach (var sub in Directory.EnumerateDirectories(dir))
            {
                var info = new DirectoryInfo(sub);
                if (IgnoredNames.Contains(info.Name) || info.LinkTarget is not null) continue;
                stack.Push(sub);
            }
        }
    }

    public static void CopySkillFolder(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in EnumerateSkillFiles(source))
        {
            var target = Path.Combine(destination, file.Relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file.Full, target, overwrite: true);
        }
    }

    /// <summary>Extracts a zip, refusing entries that would land outside the target folder.</summary>
    public static void SafeExtract(string zipPath, string destination)
    {
        var root = Path.GetFullPath(destination);
        var rootWithSep = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(root);

        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries)
        {
            var target = Path.GetFullPath(Path.Combine(root, entry.FullName));
            if (!target.StartsWith(rootWithSep, StringComparison.Ordinal) && target != root)
                throw new InvalidDataException($"Unsafe path in zip: {entry.FullName}");

            if (entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\'))
            {
                Directory.CreateDirectory(target);
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, overwrite: true);
        }
    }

    /// <summary>Deletes a folder, clearing read-only flags first (git checkouts on Windows have them).</summary>
    public static void DeleteFolder(string folder)
    {
        if (!Directory.Exists(folder)) return;
        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            try { File.SetAttributes(file, FileAttributes.Normal); } catch (IOException) { }
        }
        Directory.Delete(folder, recursive: true);
    }

    /// <summary>Moves a folder, falling back to copy + delete when it crosses drives.</summary>
    public static void MoveFolder(string source, string destination)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        try
        {
            Directory.Move(source, destination);
        }
        catch (IOException)
        {
            CopyAll(source, destination);
            DeleteFolder(source);
        }
    }

    private static void CopyAll(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source))
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), overwrite: true);
        foreach (var dir in Directory.EnumerateDirectories(source))
            CopyAll(dir, Path.Combine(destination, Path.GetFileName(dir)));
    }
}
