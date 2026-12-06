// Renders the main window off-screen with sample data and saves PNG screenshots.
// Usage: dotnet run --project tools/Screenshot -- <output-folder>
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using SkillManager.App.ViewModels;
using SkillManager.App.Views;
using SkillManager.Core;

var output = Path.GetFullPath(args.Length > 0 ? args[0] : "screenshots");
Directory.CreateDirectory(output);

var home = Path.Combine(Path.GetTempPath(), "demo");
if (Directory.Exists(home)) FileOps.DeleteFolder(home);
var library = Path.Combine(home, "my-skills-library");
var install = Path.Combine(home, ".claude", "skills");

void Skill(string root, string rel, string name, string desc, string license = "MIT")
{
    var dir = Path.Combine(root, rel);
    Directory.CreateDirectory(dir);
    File.WriteAllText(Path.Combine(dir, "SKILL.md"),
        $"---\nname: {name}\ndescription: {desc}\nlicense: {license}\n---\n\n# {name}\n\n## When to use\n\n{desc}\n\n## Steps\n\n1. Read the request carefully.\n2. Follow the checklist in this file.\n3. Show the result to the user.\n");
}

Skill(library, "development/code-review", "code-review", "Review a pull request for bugs, security problems and readability, and give clear, kind feedback.");
Skill(library, "development/dotnet-testing", "dotnet-testing", "Write xUnit tests for .NET code with good names, arrange/act/assert layout and no flaky timing.");
Skill(library, "development/angular-components", "angular-components", "Build Angular standalone components with signals, typed forms and accessible markup.");
Skill(library, "writing/release-notes", "release-notes", "Turn a list of merged pull requests into friendly release notes grouped by feature, fix and breaking change.");
Skill(library, "writing/blog-post", "blog-post", "Draft a clear technical blog post with a hook, examples and a short summary.");
Skill(library, "data/excel-reports", "excel-reports", "Build Excel reports with tables, charts and a summary sheet from CSV data.");
Skill(library, "data/sql-helper", "sql-helper", "Write and explain SQL queries for SQL Server and PostgreSQL, and spot slow joins.");

Environment.SetEnvironmentVariable("SKILL_MANAGER_HOME", Path.Combine(home, "appdata"));

var lib = new SkillLibrary(Path.Combine(home, "appdata"));
lib.Settings.Sources.Clear();
lib.Settings.InstallDirectory = install;
var src = lib.AddSource(SkillSource.Local(library));
lib.SaveSettings();
var scan = await lib.ScanSourceAsync(src, false);
foreach (var name in new[] { "code-review", "dotnet-testing", "release-notes", "excel-reports" })
    lib.Install(scan.Skills.Single(s => s.Name == name));
// Make one skill out of date and one edited locally.
File.AppendAllText(Path.Combine(library, "development", "code-review", "SKILL.md"), "\n4. Check test coverage.\n");
File.AppendAllText(Path.Combine(install, "excel-reports", "SKILL.md"), "\nMy own tweak.\n");
Skill(install, "my-notes", "my-notes", "Personal note-taking style, copied in by hand.", "Not stated");

AppBuilder.Configure<SkillManager.App.App>()
    .UseSkia()
    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
    .WithInterFont()
    .SetupWithoutStarting();

var vm = new MainViewModel(lib);
var window = new MainWindow { DataContext = vm, Width = 1180, Height = 760 };
window.Show();
var deadline = DateTime.Now.AddSeconds(60);
do
{
    Dispatcher.UIThread.RunJobs();
    Thread.Sleep(50);
} while ((vm.IsBusy || vm.Installed.Count == 0) && DateTime.Now < deadline);
Console.WriteLine("STATUS: " + vm.StatusText + " / installed=" + vm.Installed.Count + " avail=" + vm.Available.Count);

var tabs = window.GetLogicalDescendantsOfType<TabControl>().First();
string[] names = ["installed", "browse", "sources"];
for (var i = 0; i < names.Length; i++)
{
    tabs.SelectedIndex = i;
    if (i == 0) vm.SelectedInstalled = vm.Installed.First(x => x.Name == "code-review");
    if (i == 1) vm.SelectedAvailable = vm.Available.First(x => x.Name == "angular-components");
    Dispatcher.UIThread.RunJobs();
    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    var frame = window.CaptureRenderedFrame();
    var path = Path.Combine(output, $"{names[i]}.png");
    frame?.Save(path, new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
    Console.WriteLine(path);
}

try { FileOps.DeleteFolder(home); } catch { }

static class LogicalExt
{
    public static IEnumerable<T> GetLogicalDescendantsOfType<T>(this Avalonia.LogicalTree.ILogical root)
    {
        foreach (var child in root.LogicalChildren)
        {
            if (child is T t) yield return t;
            foreach (var d in GetLogicalDescendantsOfType<T>(child)) yield return d;
        }
    }
}
