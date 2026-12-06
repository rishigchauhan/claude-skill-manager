using System.IO.Compression;
using SkillManager.Core;

namespace SkillManager.Core.Tests;

public sealed class TempDir : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "csm-test-" + Guid.NewGuid().ToString("N"));
    public TempDir() => Directory.CreateDirectory(Path);
    public string Sub(params string[] parts) => System.IO.Path.Combine([Path, .. parts]);
    public void Dispose() { try { FileOps.DeleteFolder(Path); } catch { } }

    public string WriteSkill(string relativeFolder, string name, string description, string extraBody = "")
    {
        var folder = Sub(relativeFolder.Split('/'));
        Directory.CreateDirectory(folder);
        File.WriteAllText(System.IO.Path.Combine(folder, "SKILL.md"),
            $"---\nname: {name}\ndescription: {description}\nlicense: MIT\n---\n\n# {name}\n\nDo things.{extraBody}\n");
        return folder;
    }
}

public class SkillParserTests
{
    [Fact]
    public void Reads_frontmatter()
    {
        var skill = SkillParser.ParseText("---\nname: pdf-tools\ndescription: Work with PDFs\nlicense: Apache-2.0\n---\n# Hi\n", "/x/pdf-tools");
        Assert.Equal("pdf-tools", skill.Name);
        Assert.Equal("Work with PDFs", skill.Description);
        Assert.Equal("Apache-2.0", skill.License);
        Assert.Empty(skill.Warnings);
    }

    [Fact]
    public void Handles_windows_newlines_and_bom()
    {
        var skill = SkillParser.ParseText("﻿---\r\nname: a-b\r\ndescription: \"Quoted: yes\"\r\n---\r\nBody\r\n", "/x/a-b");
        Assert.Equal("a-b", skill.Name);
        Assert.Equal("Quoted: yes", skill.Description);
    }

    [Fact]
    public void Falls_back_to_folder_name_and_first_line()
    {
        var skill = SkillParser.ParseText("# Title line\nMore", "/x/my-skill");
        Assert.Equal("my-skill", skill.Name);
        Assert.Equal("# Title line", skill.Description);
        Assert.NotEmpty(skill.Warnings);
    }

    [Fact]
    public void Warns_on_bad_name_and_folder_mismatch()
    {
        var skill = SkillParser.ParseText("---\nname: My Skill\ndescription: d\n---\n", "/x/other");
        Assert.Contains(skill.Warnings, w => w.Contains("lowercase"));
        Assert.Contains(skill.Warnings, w => w.Contains("differs"));
    }

    [Fact]
    public void Invalid_yaml_is_a_warning_not_a_crash()
    {
        var skill = SkillParser.ParseText("---\nname: [unclosed\n---\nBody", "/x/broken");
        Assert.Equal("broken", skill.Name);
        Assert.Contains(skill.Warnings, w => w.Contains("YAML"));
    }

    [Theory]
    [InlineData("a/b", "a-b")]
    [InlineData("..", "skill")]
    [InlineData("ok-name", "ok-name")]
    public void Safe_folder_names(string input, string expected) => Assert.Equal(expected, SkillParser.SafeFolderName(input));
}

public class GitHubRepoRefTests
{
    [Theory]
    [InlineData("anthropics/skills", "anthropics", "skills", null, null)]
    [InlineData("https://github.com/anthropics/skills", "anthropics", "skills", null, null)]
    [InlineData("https://github.com/anthropics/skills.git", "anthropics", "skills", null, null)]
    [InlineData("anthropics/skills/skills", "anthropics", "skills", null, "skills")]
    [InlineData("anthropics/skills@main/skills/pdf", "anthropics", "skills", "main", "skills/pdf")]
    [InlineData("https://github.com/o/r/tree/dev/a/b", "o", "r", "dev", "a/b")]
    [InlineData("https://github.com/o/r/blob/main/x/SKILL.md", "o", "r", "main", "x")]
    public void Parses(string input, string owner, string repo, string? gitRef, string? sub)
    {
        var r = GitHubRepoRef.Parse(input);
        Assert.Equal(owner, r.Owner);
        Assert.Equal(repo, r.Repo);
        Assert.Equal(gitRef, r.Ref);
        Assert.Equal(sub, r.SubPath);
    }

    [Theory]
    [InlineData("")]
    [InlineData("justone")]
    [InlineData("o/r/../../etc")]
    [InlineData("bad owner/r")]
    public void Rejects(string input) => Assert.False(GitHubRepoRef.TryParse(input, out _));

    [Fact]
    public void Round_trips() => Assert.Equal("o/r@v1/a", GitHubRepoRef.Parse("o/r@v1/a").ToString());
}

public class ScannerAndZipTests
{
    [Fact]
    public void Finds_nested_skills_and_skips_git()
    {
        using var t = new TempDir();
        t.WriteSkill("writing/blog-post", "blog-post", "Write blog posts");
        t.WriteSkill("dev/code-review", "code-review", "Review code");
        t.WriteSkill(".git/hidden", "hidden", "Should be skipped");
        t.WriteSkill("dev/code-review/inner", "inner", "Inside a skill: skipped");

        var skills = SkillScanner.Scan(t.Path, "src");
        Assert.Equal(["blog-post", "code-review"], skills.Select(s => s.Name));
        Assert.Equal("writing/blog-post", skills[0].RelativePath);
        Assert.All(skills, s => Assert.Equal("src", s.SourceId));
    }

    [Fact]
    public void Zip_has_one_folder_named_after_skill()
    {
        using var t = new TempDir();
        var folder = t.WriteSkill("lib/whatever-folder", "my-skill", "d");
        File.WriteAllText(Path.Combine(folder, "notes.txt"), "x");
        Directory.CreateDirectory(Path.Combine(folder, "scripts"));
        File.WriteAllText(Path.Combine(folder, "scripts", "run.py"), "print(1)");
        File.WriteAllText(Path.Combine(folder, ".DS_Store"), "junk");

        var zip = ZipExporter.Export(SkillParser.Parse(folder), t.Sub("out"));
        using var archive = ZipFile.OpenRead(zip);
        var names = archive.Entries.Select(e => e.FullName).OrderBy(n => n, StringComparer.Ordinal).ToList();
        Assert.Equal(["my-skill/SKILL.md", "my-skill/notes.txt", "my-skill/scripts/run.py"], names);
    }

    [Fact]
    public void SafeExtract_blocks_zip_slip()
    {
        using var t = new TempDir();
        var zipPath = t.Sub("evil.zip");
        using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("../escaped.txt");
            using var w = new StreamWriter(entry.Open());
            w.Write("bad");
        }
        Assert.Throws<InvalidDataException>(() => FileOps.SafeExtract(zipPath, t.Sub("out")));
        Assert.False(File.Exists(t.Sub("escaped.txt")));
    }

    [Fact]
    public void Hash_ignores_line_endings_but_sees_changes()
    {
        using var t = new TempDir();
        var a = t.WriteSkill("a/s", "s", "d");
        var b = t.WriteSkill("b/s", "s", "d");
        var bFile = Path.Combine(b, "SKILL.md");
        File.WriteAllText(bFile, File.ReadAllText(bFile).Replace("\n", "\r\n"));
        Assert.Equal(FolderHash.Compute(a), FolderHash.Compute(b));

        File.AppendAllText(bFile, "change");
        Assert.NotEqual(FolderHash.Compute(a), FolderHash.Compute(b));
    }
}

public class SkillLibraryTests
{
    private static (SkillLibrary lib, TempDir t, SkillSource src) Setup()
    {
        var t = new TempDir();
        var lib = new SkillLibrary(t.Sub("appdata"));
        lib.Settings.Sources.Clear();
        lib.Settings.InstallDirectory = t.Sub("installed");
        Directory.CreateDirectory(t.Sub("library"));
        var src = lib.AddSource(SkillSource.Local(t.Sub("library")));
        return (lib, t, src);
    }

    [Fact]
    public async Task Install_update_and_remove_flow()
    {
        var (lib, t, src) = Setup();
        using var _ = t;
        var folder = t.WriteSkill("library/dev/code-review", "code-review", "Review code");

        var scan = await lib.ScanSourceAsync(src, refresh: false);
        Assert.Null(scan.Error);
        var skill = Assert.Single(scan.Skills);

        lib.Install(skill);
        Assert.True(File.Exists(t.Sub("installed", "code-review", "SKILL.md")));
        Assert.Throws<SkillExistsException>(() => lib.Install(skill));

        var checkedList = await lib.CheckForUpdatesAsync();
        Assert.Equal(InstallStatus.UpToDate, Assert.Single(checkedList).Status);

        // Change the library copy: an update should show up.
        File.AppendAllText(Path.Combine(folder, "SKILL.md"), "\nNew step.");
        checkedList = await lib.CheckForUpdatesAsync();
        var item = Assert.Single(checkedList);
        Assert.Equal(InstallStatus.UpdateAvailable, item.Status);

        lib.Update(item);
        Assert.Contains("New step.", File.ReadAllText(t.Sub("installed", "code-review", "SKILL.md")));
        Assert.Equal(InstallStatus.UpToDate, Assert.Single(await lib.CheckForUpdatesAsync()).Status);

        // Edit the installed copy: it should be flagged as modified, not as an update.
        File.AppendAllText(t.Sub("installed", "code-review", "SKILL.md"), "\nMy local tweak.");
        Assert.Equal(InstallStatus.ModifiedLocally, Assert.Single(await lib.CheckForUpdatesAsync()).Status);

        // Remove moves it to the backup folder.
        var backup = lib.Remove(lib.GetInstalled().Single());
        Assert.False(Directory.Exists(t.Sub("installed", "code-review")));
        Assert.True(File.Exists(Path.Combine(backup, "SKILL.md")));
        Assert.Empty(lib.GetInstalled());
    }

    [Fact]
    public async Task Skills_installed_by_hand_show_as_unmanaged()
    {
        var (lib, t, _) = Setup();
        using var __ = t;
        t.WriteSkill("installed/manual", "manual", "Copied by hand");
        Assert.Equal(InstallStatus.Unmanaged, Assert.Single(await lib.CheckForUpdatesAsync()).Status);
    }

    [Fact]
    public async Task Missing_source_skill_is_reported()
    {
        var (lib, t, src) = Setup();
        using var _ = t;
        var folder = t.WriteSkill("library/gone", "gone", "d");
        lib.Install((await lib.ScanSourceAsync(src, false)).Skills.Single());
        FileOps.DeleteFolder(folder);
        Assert.Equal(InstallStatus.SourceMissing, Assert.Single(await lib.CheckForUpdatesAsync()).Status);
    }

    [Fact]
    public void Settings_persist_and_duplicates_are_rejected()
    {
        var (lib, t, src) = Setup();
        using var _ = t;
        Assert.Throws<InvalidOperationException>(() => lib.AddSource(SkillSource.Local(src.Location)));
        lib.SaveSettings();
        var again = new SkillLibrary(t.Sub("appdata"));
        Assert.Contains(again.Settings.Sources, s => s.Id == src.Id);
        Assert.Equal(t.Sub("installed"), again.InstallDirectory);
    }

    [Fact]
    public void Csv_export_escapes_and_blocks_formulas()
    {
        var (lib, t, _) = Setup();
        using var __ = t;
        t.WriteSkill("installed/x", "x", "=HYPERLINK(\"evil\")");
        var path = t.Sub("out.csv");
        lib.ExportCsv(lib.GetInstalled(), path);
        var text = File.ReadAllText(path);
        Assert.Contains("\"'=HYPERLINK(\"\"evil\"\")\"", text);
        Assert.StartsWith("Name,", text.TrimStart('﻿'));
    }
}
