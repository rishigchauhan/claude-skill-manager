using System.Net.Http.Headers;

namespace SkillManager.Core;

/// <summary>Turns a source into a folder on disk, downloading GitHub repos into a cache.</summary>
public sealed class SourceResolver
{
    private readonly HttpClient _http;
    private readonly string _cacheDir;

    public SourceResolver(string cacheDir, HttpClient? http = null)
    {
        _cacheDir = cacheDir;
        _http = http ?? CreateClient();
    }

    public static HttpClient CreateClient()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("ClaudeSkillManager", AppInfo.Version));
        http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        // Optional: a token raises GitHub's rate limit and allows private repos. Never stored by the app.
        var token = Environment.GetEnvironmentVariable("GITHUB_TOKEN");
        if (!string.IsNullOrWhiteSpace(token))
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Trim());
        return http;
    }

    /// <summary>Returns the folder to scan for this source.</summary>
    public async Task<string> GetRootAsync(SkillSource source, bool refresh, CancellationToken ct = default)
    {
        if (source.Kind == SourceKind.LocalFolder)
        {
            if (!Directory.Exists(source.Location))
                throw new DirectoryNotFoundException($"Folder not found: {source.Location}");
            return source.Location;
        }

        var repo = GitHubRepoRef.Parse(source.Location);
        var repoDir = Path.Combine(_cacheDir, "github", Safe(repo.Owner), Safe(repo.Repo) + (repo.Ref is null ? "" : "@" + Safe(repo.Ref)));
        var contentDir = Path.Combine(repoDir, "content");

        if (refresh || !Directory.Exists(contentDir))
            await DownloadAsync(repo, repoDir, ct);

        var root = Directory.EnumerateDirectories(contentDir).FirstOrDefault()
                   ?? throw new InvalidDataException($"Download of {repo} was empty.");
        if (repo.SubPath is null) return root;

        var sub = Path.Combine(root, repo.SubPath.Replace('/', Path.DirectorySeparatorChar));
        if (!Directory.Exists(sub)) throw new DirectoryNotFoundException($"Folder '{repo.SubPath}' not found in {repo.Owner}/{repo.Repo}.");
        return sub;
    }

    private async Task DownloadAsync(GitHubRepoRef repo, string repoDir, CancellationToken ct)
    {
        Directory.CreateDirectory(repoDir);
        var zipPath = Path.Combine(repoDir, "download.zip");
        var tempDir = Path.Combine(repoDir, "content.tmp");
        var contentDir = Path.Combine(repoDir, "content");

        using (var response = await _http.GetAsync(repo.ZipballUri, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            if (!response.IsSuccessStatusCode)
            {
                var hint = (int)response.StatusCode switch
                {
                    404 => " Check the name. Private repos need a GITHUB_TOKEN environment variable.",
                    403 or 429 => " GitHub's rate limit was hit. Wait a while, or set a GITHUB_TOKEN environment variable.",
                    _ => "",
                };
                throw new HttpRequestException($"Could not download {repo} (HTTP {(int)response.StatusCode}).{hint}");
            }
            await using var file = File.Create(zipPath);
            await response.Content.CopyToAsync(file, ct);
        }

        FileOps.DeleteFolder(tempDir);
        FileOps.SafeExtract(zipPath, tempDir);
        FileOps.DeleteFolder(contentDir);
        Directory.Move(tempDir, contentDir);
        File.Delete(zipPath);
    }

    private static string Safe(string s) => SkillParser.SafeFolderName(s);
}
