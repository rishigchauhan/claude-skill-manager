using System;
using System.IO;
using System.Linq;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using SkillManager.Core;

namespace SkillManager.App.ViewModels;

public abstract partial class SkillItemViewModel : ViewModelBase
{
    public abstract SkillInfo Skill { get; }

    public string Name => Skill.Name;
    public string Description => Skill.Description;
    public string License => Skill.License ?? "Not stated";
    public string FolderPath => Skill.FolderPath;
    public bool HasWarnings => Skill.Warnings.Count > 0;
    public string WarningsText => string.Join(Environment.NewLine, Skill.Warnings.Select(w => "• " + w));

    public string ShortDescription => Description.Length > 140 ? Description[..137] + "..." : Description;

    private string? _preview;

    /// <summary>The SKILL.md text, loaded the first time it's shown.</summary>
    public string Preview
    {
        get
        {
            if (_preview is not null) return _preview;
            try
            {
                var file = SkillParser.FindSkillFile(Skill.FolderPath);
                _preview = file is null ? "(SKILL.md not found)" : File.ReadAllText(file);
            }
            catch (Exception ex)
            {
                _preview = "Could not read SKILL.md: " + ex.Message;
            }
            return _preview;
        }
    }
}

public sealed partial class InstalledItemViewModel(InstalledSkill item) : SkillItemViewModel
{
    public InstalledSkill Item { get; } = item;
    public override SkillInfo Skill => Item.Skill;

    public string SourceName => Item.Record?.Source.DisplayName ?? "Added by hand (no source)";

    public bool CanUpdate => Item.Status is InstallStatus.UpdateAvailable or InstallStatus.ModifiedLocally && Item.SourceSkill is not null;

    public string UpdateButtonText => Item.Status == InstallStatus.ModifiedLocally ? "Replace my changes with source" : "Update";

    public string StatusLabel => Item.Status switch
    {
        InstallStatus.UpToDate => "Up to date",
        InstallStatus.UpdateAvailable => "Update available",
        InstallStatus.ModifiedLocally => "Edited locally",
        InstallStatus.SourceMissing => "Not in source",
        InstallStatus.Unmanaged => "Manual",
        _ => "Installed",
    };

    public IBrush StatusBrush => Item.Status switch
    {
        InstallStatus.UpToDate => Brushes.SeaGreen,
        InstallStatus.UpdateAvailable => Brushes.DodgerBlue,
        InstallStatus.ModifiedLocally => Brushes.DarkOrange,
        InstallStatus.SourceMissing => Brushes.IndianRed,
        _ => Brushes.SlateGray,
    };
}

public sealed partial class AvailableItemViewModel(SkillInfo skill, string sourceName, bool installed) : SkillItemViewModel
{
    public override SkillInfo Skill { get; } = skill;
    public string SourceName { get; } = sourceName;
    public string Location => string.IsNullOrEmpty(Skill.RelativePath) ? SourceName : $"{SourceName}  ›  {Skill.RelativePath}";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InstallButtonText))]
    public partial bool IsInstalled { get; set; } = installed;

    public string InstallButtonText => IsInstalled ? "Reinstall" : "Install";
}

public sealed partial class SourceItemViewModel(SkillSource source) : ViewModelBase
{
    public SkillSource Source { get; } = source;
    public string DisplayName => Source.DisplayName;
    public string KindLabel => Source.Kind == SourceKind.GitHub ? "GitHub" : "Folder";

    [ObservableProperty]
    public partial string StatusText { get; set; } = "Not scanned yet";

    [ObservableProperty]
    public partial bool HasError { get; set; }
}
