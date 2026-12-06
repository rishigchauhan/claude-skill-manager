using SkillManager.Core;

namespace SkillManager.Core.Tests;

/// <summary>Runs only when RUN_NETWORK_TESTS=1 (CI sets it), because it downloads from GitHub.</summary>
public sealed class NetworkFactAttribute : FactAttribute
{
    public NetworkFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("RUN_NETWORK_TESTS") != "1")
            Skip = "Set RUN_NETWORK_TESTS=1 to run tests that download from GitHub.";
    }
}

public class NetworkTests
{
    [NetworkFact]
    public async Task Downloads_and_installs_from_a_real_github_repo()
    {
        using var t = new TempDir();
        var lib = new SkillLibrary(t.Sub("appdata"));
        lib.Settings.InstallDirectory = t.Sub("installed");

        var source = lib.Settings.Sources.Single(); // default: anthropics/skills/skills
        var scan = await lib.ScanSourceAsync(source, refresh: true);
        Assert.Null(scan.Error);
        Assert.True(scan.Skills.Count >= 5, $"Expected several skills, found {scan.Skills.Count}");

        var skill = scan.Skills.First();
        lib.Install(skill);
        var status = (await lib.CheckForUpdatesAsync(refresh: false)).Single().Status;
        Assert.Equal(InstallStatus.UpToDate, status);
    }
}
