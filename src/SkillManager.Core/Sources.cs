using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace SkillManager.Core;

[JsonConverter(typeof(JsonStringEnumConverter<SourceKind>))]
public enum SourceKind
{
    LocalFolder,
    GitHub,
}

/// <summary>A place skills come from: a folder on disk or a GitHub repository.</summary>
public sealed record SkillSource(SourceKind Kind, string Location)
{
    [JsonIgnore]
    public string Id => Kind switch
    {
        SourceKind.GitHub => "github:" + GitHubRepoRef.Parse(Location).ToString().ToLowerInvariant(),
        _ => "local:" + Path.GetFullPath(Location),
    };

    [JsonIgnore]
    public string DisplayName => Kind switch
    {
        SourceKind.GitHub => GitHubRepoRef.Parse(Location).ToString(),
        _ => Location,
    };

    public static SkillSource Local(string path) => new(SourceKind.LocalFolder, path);

    public static SkillSource GitHub(string spec) => new(SourceKind.GitHub, GitHubRepoRef.Parse(spec).ToString());
}

/// <summary>
/// A GitHub repository, optionally pinned to a branch/tag and a sub-folder.
/// Accepts "owner/repo", "owner/repo/sub/folder", "owner/repo@branch",
/// "https://github.com/owner/repo" and "https://github.com/owner/repo/tree/branch/sub/folder".
/// </summary>
public sealed partial record GitHubRepoRef(string Owner, string Repo, string? Ref = null, string? SubPath = null)
{
    [GeneratedRegex("^[A-Za-z0-9](?:[A-Za-z0-9-]{0,38})$")]
    private static partial Regex OwnerPattern();

    [GeneratedRegex("^[A-Za-z0-9._-]{1,100}$")]
    private static partial Regex RepoPattern();

    public static bool TryParse(string? input, out GitHubRepoRef? result)
    {
        try
        {
            result = Parse(input ?? "");
            return true;
        }
        catch (FormatException)
        {
            result = null;
            return false;
        }
    }

    public static GitHubRepoRef Parse(string input)
    {
        var text = input.Trim();
        foreach (var prefix in new[] { "https://github.com/", "http://github.com/", "github.com/", "www.github.com/", "https://www.github.com/" })
        {
            if (text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                text = text[prefix.Length..];
                break;
            }
        }
        text = text.Split('?', '#')[0].Trim('/');

        var parts = text.Split('/', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (parts.Count < 2) throw new FormatException("Use the form owner/repo, for example anthropics/skills.");

        var owner = parts[0];
        var repo = parts[1];
        string? gitRef = null;

        var at = repo.IndexOf('@');
        if (at > 0)
        {
            gitRef = repo[(at + 1)..];
            repo = repo[..at];
        }
        if (repo.EndsWith(".git", StringComparison.OrdinalIgnoreCase)) repo = repo[..^4];

        var rest = parts.Skip(2).ToList();
        if (rest.Count >= 2 && rest[0] is "tree" or "blob")
        {
            gitRef = rest[1];
            rest = rest.Skip(2).ToList();
        }
        if (rest.Count > 0 && rest[^1].Equals(SkillParser.SkillFileName, StringComparison.OrdinalIgnoreCase))
            rest.RemoveAt(rest.Count - 1);
        if (rest.Any(p => p is "." or ".."))
            throw new FormatException("The folder path can't contain '.' or '..'.");

        if (!OwnerPattern().IsMatch(owner)) throw new FormatException($"'{owner}' is not a valid GitHub user or organization name.");
        if (!RepoPattern().IsMatch(repo) || repo is "." or "..") throw new FormatException($"'{repo}' is not a valid repository name.");
        if (gitRef is not null && (gitRef.Length == 0 || gitRef.Contains("..") || gitRef.Any(char.IsWhiteSpace)))
            throw new FormatException($"'{gitRef}' is not a valid branch or tag.");

        return new GitHubRepoRef(owner, repo, gitRef, rest.Count > 0 ? string.Join('/', rest) : null);
    }

    public override string ToString()
    {
        var s = $"{Owner}/{Repo}";
        if (Ref is not null) s += "@" + Ref;
        if (SubPath is not null) s += "/" + SubPath;
        return s;
    }

    public string WebUrl => $"https://github.com/{Owner}/{Repo}";

    public Uri ZipballUri => new($"https://api.github.com/repos/{Owner}/{Repo}/zipball" + (Ref is null ? "" : "/" + Uri.EscapeDataString(Ref)));
}
