using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkillManager.App.Services;
using SkillManager.Core;

namespace SkillManager.App.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    public const string ClaudeSkillsPageUrl = "https://claude.ai/customize/skills";
    private const string AllSources = "All sources";

    private readonly SkillLibrary _library;
    private IUiServices? _ui;
    private List<AvailableItemViewModel> _allAvailable = [];

    public ObservableCollection<InstalledItemViewModel> Installed { get; } = [];
    public ObservableCollection<AvailableItemViewModel> Available { get; } = [];
    public ObservableCollection<SourceItemViewModel> Sources { get; } = [];
    public ObservableCollection<string> SourceFilterOptions { get; } = [AllSources];

    [ObservableProperty]
    public partial InstalledItemViewModel? SelectedInstalled { get; set; }

    [ObservableProperty]
    public partial AvailableItemViewModel? SelectedAvailable { get; set; }

    [ObservableProperty]
    public partial SourceItemViewModel? SelectedSource { get; set; }

    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    [ObservableProperty]
    public partial string? SourceFilter { get; set; } = AllSources;

    [ObservableProperty]
    public partial string NewGitHubRepo { get; set; } = "";

    [ObservableProperty]
    public partial string StatusText { get; set; } = "Ready";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial string InstallDirectory { get; set; } = "";

    [ObservableProperty]
    public partial string InstalledSummary { get; set; } = "";

    [ObservableProperty]
    public partial string AvailableSummary { get; set; } = "";

    public bool IsIdle => !IsBusy;
    public string AppTitle => $"{AppInfo.Name} {AppInfo.Version}";

    public MainViewModel() : this(new SkillLibrary()) { }

    public MainViewModel(SkillLibrary library)
    {
        _library = library;
        InstallDirectory = _library.InstallDirectory;
        foreach (var s in _library.Settings.Sources) Sources.Add(new SourceItemViewModel(s));
        RebuildSourceFilterOptions();
    }

    public void AttachUi(IUiServices ui) => _ui = ui;

    partial void OnSearchTextChanged(string value) => ApplyFilter();
    partial void OnSourceFilterChanged(string? value) => ApplyFilter();

    // ---------- Loading ----------

    [RelayCommand]
    public Task LoadAsync() => RefreshAsync(downloadAgain: false);

    [RelayCommand]
    private Task RefreshAllAsync() => RefreshAsync(downloadAgain: true);

    private async Task RefreshAsync(bool downloadAgain)
    {
        await RunBusyAsync(downloadAgain ? "Downloading sources and checking for updates..." : "Loading skills...", async () =>
        {
            var scans = await _library.ScanAllAsync(downloadAgain);
            _allAvailable = [];
            MergeScans(scans);
            var installed = await _library.CheckForUpdatesAsync(scans, refresh: false);
            ApplyInstalled(installed);
            var updates = installed.Count(i => i.Status == InstallStatus.UpdateAvailable);
            var errors = scans.Count(s => s.Error is not null);
            StatusText = $"{installed.Count} installed, {updates} update(s) available, {_allAvailable.Count} skills in your sources."
                         + (errors > 0 ? $" {errors} source(s) had problems: see the Sources tab." : "");
        });
    }

    /// <summary>Replaces the browse list entries of the scanned sources with fresh results.</summary>
    private void MergeScans(IEnumerable<SourceScanResult> scans)
    {
        foreach (var scan in scans)
        {
            var vm = Sources.FirstOrDefault(s => s.Source.Id == scan.Source.Id);
            if (vm is not null)
            {
                vm.HasError = scan.Error is not null;
                vm.StatusText = scan.Error ?? $"{scan.Skills.Count} skill(s) found";
            }
            _allAvailable.RemoveAll(a => a.Skill.SourceId == scan.Source.Id);
            _allAvailable.AddRange(scan.Skills.Select(s => new AvailableItemViewModel(s, scan.Source.DisplayName, _library.IsInstalled(s))));
        }
        _allAvailable = _allAvailable.OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToList();
        ApplyFilter();
    }

    private void ApplyInstalled(IReadOnlyList<InstalledSkill> installed)
    {
        var selectedName = SelectedInstalled?.Name;
        Installed.Clear();
        foreach (var item in installed) Installed.Add(new InstalledItemViewModel(item));
        SelectedInstalled = Installed.FirstOrDefault(i => i.Name == selectedName) ?? Installed.FirstOrDefault();
        var updates = installed.Count(i => i.Status == InstallStatus.UpdateAvailable);
        InstalledSummary = $"{installed.Count} installed" + (updates > 0 ? $" · {updates} update(s)" : "");

        foreach (var a in _allAvailable) a.IsInstalled = _library.IsInstalled(a.Skill);
    }

    private void ApplyFilter()
    {
        var text = SearchText.Trim();
        IEnumerable<AvailableItemViewModel> items = _allAvailable;
        if (SourceFilter is not null && SourceFilter != AllSources) items = items.Where(i => i.SourceName == SourceFilter);
        if (text.Length > 0)
            items = items.Where(i => i.Name.Contains(text, StringComparison.OrdinalIgnoreCase)
                                     || i.Description.Contains(text, StringComparison.OrdinalIgnoreCase)
                                     || i.Skill.RelativePath.Contains(text, StringComparison.OrdinalIgnoreCase));

        var selected = SelectedAvailable;
        Available.Clear();
        foreach (var i in items) Available.Add(i);
        SelectedAvailable = selected is not null && Available.Contains(selected) ? selected : Available.FirstOrDefault();
        AvailableSummary = Available.Count == _allAvailable.Count
            ? $"{_allAvailable.Count} skills"
            : $"{Available.Count} of {_allAvailable.Count} skills";
    }

    private void RebuildSourceFilterOptions()
    {
        var current = SourceFilter;
        SourceFilterOptions.Clear();
        SourceFilterOptions.Add(AllSources);
        foreach (var s in Sources) SourceFilterOptions.Add(s.DisplayName);
        SourceFilter = current is not null && SourceFilterOptions.Contains(current) ? current : AllSources;
    }

    private async Task ReloadInstalledAsync()
    {
        var installed = await _library.CheckForUpdatesAsync(refresh: false);
        ApplyInstalled(installed);
    }

    // ---------- Installed tab ----------

    [RelayCommand]
    private async Task UpdateSelectedAsync()
    {
        var item = SelectedInstalled;
        if (item is null || !item.CanUpdate) return;
        await RunBusyAsync($"Updating {item.Name}...", async () =>
        {
            await Task.Run(() => _library.Update(item.Item));
            await ReloadInstalledAsync();
            StatusText = $"Updated {item.Name}. The old copy was saved in {_library.BackupDir}.";
        });
    }

    [RelayCommand]
    private async Task UpdateAllAsync()
    {
        var targets = Installed.Where(i => i.Item.Status == InstallStatus.UpdateAvailable && i.Item.SourceSkill is not null).ToList();
        if (targets.Count == 0)
        {
            StatusText = "Everything is up to date. (Update all skips skills you edited yourself.)";
            return;
        }
        await RunBusyAsync($"Updating {targets.Count} skill(s)...", async () =>
        {
            await Task.Run(() => { foreach (var t in targets) _library.Update(t.Item); });
            await ReloadInstalledAsync();
            StatusText = $"Updated {targets.Count} skill(s).";
        });
    }

    [RelayCommand]
    private async Task RemoveSelectedAsync()
    {
        var item = SelectedInstalled;
        if (item is null) return;
        await RunBusyAsync($"Removing {item.Name}...", async () =>
        {
            var backup = await Task.Run(() => _library.Remove(item.Item));
            await ReloadInstalledAsync();
            StatusText = $"Removed {item.Name}. A backup is in {backup} if you want it back.";
        });
    }

    [RelayCommand]
    private async Task ExportSelectedZipAsync()
    {
        if (SelectedInstalled is { } item) await ExportZipAsync(item.Skill);
    }

    [RelayCommand]
    private async Task ExportAvailableZipAsync()
    {
        if (SelectedAvailable is { } item) await ExportZipAsync(item.Skill);
    }

    private async Task ExportZipAsync(SkillInfo skill)
    {
        await RunBusyAsync($"Making ZIP for {skill.Name}...", async () =>
        {
            var zip = await Task.Run(() => _library.ExportZip(skill));
            StatusText = $"Saved {Path.GetFileName(zip)}. Upload it in the Claude app: Customize > Skills > + > Upload a skill.";
            if (_ui is not null) await _ui.OpenFolderAsync(Path.GetDirectoryName(zip)!);
        });
    }

    [RelayCommand]
    private async Task OpenSelectedFolderAsync()
    {
        if (SelectedInstalled is { } item && _ui is not null) await _ui.OpenFolderAsync(item.FolderPath);
    }

    [RelayCommand]
    private async Task OpenInstallFolderAsync()
    {
        if (_ui is null) return;
        Directory.CreateDirectory(InstallDirectory);
        await _ui.OpenFolderAsync(InstallDirectory);
    }

    [RelayCommand]
    private async Task OpenBackupFolderAsync()
    {
        if (_ui is null) return;
        Directory.CreateDirectory(_library.BackupDir);
        await _ui.OpenFolderAsync(_library.BackupDir);
    }

    [RelayCommand]
    private async Task ExportCsvAsync()
    {
        if (_ui is null) return;
        var path = await _ui.PickSaveFileAsync("Save skill list", "claude-skills.csv", "csv");
        if (path is null) return;
        await RunBusyAsync("Saving list...", () =>
        {
            _library.ExportCsv(Installed.Select(i => i.Item), path);
            StatusText = $"Saved {Installed.Count} skills to {path}. It opens in Excel.";
            return Task.CompletedTask;
        });
    }

    // ---------- Browse tab ----------

    [RelayCommand]
    private async Task InstallSelectedAsync()
    {
        var item = SelectedAvailable;
        if (item is null) return;
        await RunBusyAsync($"Installing {item.Name}...", async () =>
        {
            var replace = item.IsInstalled;
            await Task.Run(() => _library.Install(item.Skill, overwrite: replace));
            item.IsInstalled = true;
            await ReloadInstalledAsync();
            StatusText = replace
                ? $"Reinstalled {item.Name}. The old copy was saved in {_library.BackupDir}."
                : $"Installed {item.Name}. Claude Code picks it up in new sessions.";
        });
    }

    // ---------- Sources tab ----------

    [RelayCommand]
    private async Task AddLocalSourceAsync()
    {
        if (_ui is null) return;
        var folder = await _ui.PickFolderAsync("Choose a folder that contains skills");
        if (folder is null) return;
        await AddSourceAsync(SkillSource.Local(folder));
    }

    [RelayCommand]
    private async Task AddGitHubSourceAsync()
    {
        if (!GitHubRepoRef.TryParse(NewGitHubRepo, out var repo))
        {
            StatusText = "Type a GitHub repo like anthropics/skills, or paste its link.";
            return;
        }
        await AddSourceAsync(SkillSource.GitHub(repo!.ToString()));
        NewGitHubRepo = "";
    }

    private async Task AddSourceAsync(SkillSource source)
    {
        await RunBusyAsync($"Adding {source.DisplayName}...", async () =>
        {
            _library.AddSource(source);
            Sources.Add(new SourceItemViewModel(source));
            RebuildSourceFilterOptions();
            var scan = await _library.ScanSourceAsync(source, refresh: true);
            MergeScans([scan]);
            StatusText = scan.Error is null
                ? $"Added {source.DisplayName}: {scan.Skills.Count} skill(s) found. See the Browse tab."
                : $"Added {source.DisplayName}, but it could not be read: {scan.Error}";
        });
    }

    [RelayCommand]
    private async Task RemoveSourceAsync()
    {
        var vm = SelectedSource;
        if (vm is null) return;
        await RunBusyAsync($"Removing {vm.DisplayName}...", () =>
        {
            _library.RemoveSource(vm.Source);
            Sources.Remove(vm);
            _allAvailable.RemoveAll(a => a.Skill.SourceId == vm.Source.Id);
            RebuildSourceFilterOptions();
            ApplyFilter();
            StatusText = $"Removed source {vm.DisplayName}. Skills you installed from it stay installed.";
            return Task.CompletedTask;
        });
    }

    [RelayCommand]
    private async Task ChangeInstallFolderAsync()
    {
        if (_ui is null) return;
        var folder = await _ui.PickFolderAsync("Choose where to install skills");
        if (folder is null) return;
        _library.Settings.InstallDirectory = folder;
        _library.SaveSettings();
        InstallDirectory = _library.InstallDirectory;
        await RefreshAsync(downloadAgain: false);
    }

    [RelayCommand]
    private async Task ResetInstallFolderAsync()
    {
        _library.Settings.InstallDirectory = null;
        _library.SaveSettings();
        InstallDirectory = _library.InstallDirectory;
        await RefreshAsync(downloadAgain: false);
    }

    [RelayCommand]
    private async Task OpenClaudeSkillsPageAsync()
    {
        if (_ui is not null) await _ui.OpenUrlAsync(ClaudeSkillsPageUrl);
    }

    [RelayCommand]
    private async Task OpenProjectPageAsync()
    {
        if (_ui is not null) await _ui.OpenUrlAsync(AppInfo.RepoUrl);
    }

    // ---------- Helpers ----------

    private async Task RunBusyAsync(string message, Func<Task> action)
    {
        if (IsBusy) return;
        IsBusy = true;
        StatusText = message;
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            StatusText = "Something went wrong: " + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
