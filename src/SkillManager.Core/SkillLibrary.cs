using System.Text;

namespace SkillManager.Core;

public enum InstallStatus
{
    /// <summary>Installed by hand or by another tool; the app doesn't know where it came from.</summary>
    Unmanaged,
    UpToDate,
    UpdateAvailable,
    /// <summary>Someone edited the installed copy after the app installed it.</summary>
    ModifiedLocally,
    /// <summary>The source no longer has this skill, or couldn't be reached.</summary>
    SourceMissing,
    /// <summary>Updates haven't been checked yet.</summary>
    NotChecked,
}

public sealed record InstalledSkill(SkillInfo Skill, InstallRecord? Record, InstallStatus Status, SkillInfo? SourceSkill = null)
{
    public string FolderName => Path.GetFileName(Skill.FolderPath);
}

public sealed record SourceScanResult(SkillSource Source, IReadOnlyList<SkillInfo> Skills, string? Error);

public sealed class SkillExistsException(string folder) : Exception($"A skill is already installed at {folder}.")
{
    public string Folder { get; } = folder;
}

/// <summary>The main entry point: browse sources, install, update and remove skills.</summary>
public sealed class SkillLibrary
{
    private readonly string _appDataDir;
    private readonly SourceResolver _resolver;
    private Dictionary<string, InstallRecord> _records;

    public AppSettings Settings { get; }

    private string SettingsPath => Path.Combine(_appDataDir, "settings.json");
    private string RecordsPath => Path.Combine(_appDataDir, "installed.json");
    public string BackupDir => Path.Combine(_appDataDir, "removed");
    public string ExportDir => Path.Combine(_appDataDir, "exports");

    public string InstallDirectory => string.IsNullOrWhiteSpace(Settings.InstallDirectory)
        ? SkillPaths.PersonalSkillsDir
        : Settings.InstallDirectory!;

    public SkillLibrary(string? appDataDir = null, HttpClient? http = null)
    {
        _appDataDir = appDataDir ?? SkillPaths.AppDataDir;
        Directory.CreateDirectory(_appDataDir);
        _resolver = new SourceResolver(Path.Combine(_appDataDir, "cache"), http);
        Settings = JsonStore.Load(SettingsPath, AppSettings.CreateDefault);
        _records = JsonStore.Load(RecordsPath, () => new Dictionary<string, InstallRecord>(StringComparer.OrdinalIgnoreCase));
        _records = new Dictionary<string, InstallRecord>(_records, StringComparer.OrdinalIgnoreCase);
    }

    public void SaveSettings() => JsonStore.Save(SettingsPath, Settings);

    private void SaveRecords() => JsonStore.Save(RecordsPath, _records);

    // ---------- Sources ----------

    public SkillSource AddSource(SkillSource source)
    {
        if (source.Kind == SourceKind.LocalFolder && !Directory.Exists(source.Location))
            throw new DirectoryNotFoundException($"Folder not found: {source.Location}");
        if (Settings.Sources.Any(s => s.Id == source.Id))
            throw new InvalidOperationException($"{source.DisplayName} is already in your sources.");
        Settings.Sources.Add(source);
        SaveSettings();
        return source;
    }

    public void RemoveSource(SkillSource source)
    {
        Settings.Sources.RemoveAll(s => s.Id == source.Id);
        SaveSettings();
    }

    public async Task<SourceScanResult> ScanSourceAsync(SkillSource source, bool refresh, CancellationToken ct = default)
    {
        try
        {
            var root = await _resolver.GetRootAsync(source, refresh, ct);
            var skills = await Task.Run(() => SkillScanner.Scan(root, source.Id, ct), ct);
            return new SourceScanResult(source, skills, null);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return new SourceScanResult(source, [], ex.Message);
        }
    }

    public async Task<IReadOnlyList<SourceScanResult>> ScanAllAsync(bool refresh, CancellationToken ct = default)
    {
        var results = new List<SourceScanResult>();
        foreach (var source in Settings.Sources.ToList())
            results.Add(await ScanSourceAsync(source, refresh, ct));
        return results;
    }

    // ---------- Installed skills ----------

    public IReadOnlyList<InstalledSkill> GetInstalled()
    {
        var dir = InstallDirectory;
        if (!Directory.Exists(dir)) return [];
        var list = new List<InstalledSkill>();
        foreach (var folder in Directory.EnumerateDirectories(dir).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
        {
            if (SkillParser.FindSkillFile(folder) is null) continue;
            SkillInfo skill;
            try { skill = SkillParser.Parse(folder); }
            catch (IOException) { continue; }
            _records.TryGetValue(Path.GetFileName(folder), out var record);
            list.Add(new InstalledSkill(skill, record, record is null ? InstallStatus.Unmanaged : InstallStatus.NotChecked));
        }
        return list;
    }

    /// <summary>Compares each installed skill with its source. Pass fresh scan results to avoid downloading twice.</summary>
    public async Task<IReadOnlyList<InstalledSkill>> CheckForUpdatesAsync(
        IReadOnlyList<SourceScanResult>? scans = null, bool refresh = true, CancellationToken ct = default)
    {
        var installed = GetInstalled();
        var needed = installed.Where(i => i.Record is not null).Select(i => i.Record!.Source).DistinctBy(s => s.Id).ToList();

        var byId = (scans ?? []).ToDictionary(s => s.Source.Id);
        foreach (var source in needed.Where(s => !byId.ContainsKey(s.Id)))
            byId[source.Id] = await ScanSourceAsync(source, refresh, ct);

        return installed.Select(item =>
        {
            if (item.Record is null) return item;
            var scan = byId[item.Record.Source.Id];
            var sourceSkill = scan.Skills.FirstOrDefault(s => s.RelativePath == item.Record.RelativePath)
                              ?? scan.Skills.FirstOrDefault(s => s.Name == item.Record.SkillName);

            var localHash = FolderHash.Compute(item.Skill.FolderPath);
            if (sourceSkill is null) return item with { Status = InstallStatus.SourceMissing };
            var sourceHash = FolderHash.Compute(sourceSkill.FolderPath);

            var status = sourceHash == localHash ? InstallStatus.UpToDate
                : localHash != item.Record.Hash ? InstallStatus.ModifiedLocally
                : InstallStatus.UpdateAvailable;
            return item with { Status = status, SourceSkill = sourceSkill };
        }).ToList();
    }

    public bool IsInstalled(SkillInfo skill) =>
        Directory.Exists(Path.Combine(InstallDirectory, SkillParser.SafeFolderName(skill.Name)));

    /// <summary>Copies a skill into the install folder. An existing copy is backed up first when overwrite is true.</summary>
    public InstalledSkill Install(SkillInfo skill, bool overwrite = false)
    {
        var folderName = SkillParser.SafeFolderName(skill.Name);
        var target = Path.Combine(InstallDirectory, folderName);

        if (Directory.Exists(target))
        {
            if (!overwrite) throw new SkillExistsException(target);
            BackupAndDelete(target);
        }

        var staging = Path.Combine(InstallDirectory, $".{folderName}.installing");
        FileOps.DeleteFolder(staging);
        FileOps.CopySkillFolder(skill.FolderPath, staging);

        // The Claude tools expect the main file to be named exactly SKILL.md.
        var mainFile = SkillParser.FindSkillFile(staging)!;
        if (Path.GetFileName(mainFile) != SkillParser.SkillFileName)
        {
            var temp = mainFile + ".rename";
            File.Move(mainFile, temp);
            File.Move(temp, Path.Combine(staging, SkillParser.SkillFileName));
        }
        Directory.Move(staging, target);

        var source = Settings.Sources.FirstOrDefault(s => s.Id == skill.SourceId);
        if (source is not null)
        {
            _records[folderName] = new InstallRecord
            {
                SkillName = skill.Name,
                Source = source,
                RelativePath = skill.RelativePath,
                Hash = FolderHash.Compute(target),
                InstalledAt = DateTimeOffset.Now,
            };
        }
        else
        {
            _records.Remove(folderName);
        }
        SaveRecords();

        var installed = SkillParser.Parse(target);
        return new InstalledSkill(installed, _records.GetValueOrDefault(folderName), source is null ? InstallStatus.Unmanaged : InstallStatus.UpToDate);
    }

    /// <summary>Replaces an installed skill with the latest copy from its source.</summary>
    public InstalledSkill Update(InstalledSkill item)
    {
        if (item.SourceSkill is null)
            throw new InvalidOperationException($"No source copy of '{item.Skill.Name}' to update from. Check for updates first.");
        if (SkillParser.SafeFolderName(item.SourceSkill.Name) != item.FolderName)
        {
            // The skill was renamed upstream: remove the old folder and install under the new name.
            Remove(item);
            return Install(item.SourceSkill, overwrite: true);
        }
        return Install(item.SourceSkill, overwrite: true);
    }

    /// <summary>Removes an installed skill. It is moved to a backup folder, not deleted, so it can be restored.</summary>
    public string Remove(InstalledSkill item)
    {
        var backup = BackupAndDelete(item.Skill.FolderPath);
        _records.Remove(item.FolderName);
        SaveRecords();
        return backup;
    }

    private string BackupAndDelete(string folder)
    {
        var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(folder));
        var backup = Path.Combine(BackupDir, $"{name}-{DateTime.Now:yyyyMMdd-HHmmss-fff}");
        FileOps.MoveFolder(folder, backup);
        return backup;
    }

    public string ExportZip(SkillInfo skill) => ZipExporter.Export(skill, ExportDir);

    /// <summary>Writes the installed skills as a CSV file that opens in Excel, with an empty "Done" column for ticks.</summary>
    public void ExportCsv(IEnumerable<InstalledSkill> skills, string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Name,Description,Status,Source,License,Folder,Done");
        foreach (var s in skills)
        {
            sb.AppendLine(string.Join(',',
                Csv(s.Skill.Name), Csv(s.Skill.Description), Csv(s.Status.ToString()),
                Csv(s.Record?.Source.DisplayName ?? ""), Csv(s.Skill.License ?? ""), Csv(s.Skill.FolderPath), ""));
        }
        // UTF-8 with BOM so Excel shows non-English characters correctly.
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static string Csv(string value)
    {
        // Stop spreadsheet formula injection from skill text.
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0])) value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
