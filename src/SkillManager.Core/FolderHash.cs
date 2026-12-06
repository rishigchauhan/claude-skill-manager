using System.Security.Cryptography;
using System.Text;

namespace SkillManager.Core;

/// <summary>Content hash of a folder, used to tell whether a skill changed.</summary>
public static class FolderHash
{
    public static string Compute(string folder)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var file in FileOps.EnumerateSkillFiles(folder).OrderBy(f => f.Relative, StringComparer.Ordinal))
        {
            sha.AppendData(Encoding.UTF8.GetBytes(file.Relative + "\n"));
            var bytes = File.ReadAllBytes(file.Full);
            // Ignore Windows vs Unix line endings in text files so a git checkout doesn't look "modified".
            if (IsProbablyText(file.Relative)) bytes = NormalizeNewlines(bytes);
            sha.AppendData(SHA256.HashData(bytes));
        }
        return Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
    }

    private static bool IsProbablyText(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".md" or ".txt" or ".py" or ".js" or ".ts" or ".json" or ".yaml"
            or ".yml" or ".sh" or ".ps1" or ".cs" or ".html" or ".css" or ".xml" or ".csv" or "";

    private static byte[] NormalizeNewlines(byte[] bytes)
    {
        if (Array.IndexOf(bytes, (byte)'\r') < 0) return bytes;
        var output = new List<byte>(bytes.Length);
        for (var i = 0; i < bytes.Length; i++)
        {
            if (bytes[i] == '\r' && i + 1 < bytes.Length && bytes[i + 1] == '\n') continue;
            output.Add(bytes[i]);
        }
        return output.ToArray();
    }
}
