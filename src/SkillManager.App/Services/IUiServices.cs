using System.Threading.Tasks;

namespace SkillManager.App.Services;

/// <summary>Things the view models need from the window: pickers and opening folders/links.</summary>
public interface IUiServices
{
    Task<string?> PickFolderAsync(string title);
    Task<string?> PickSaveFileAsync(string title, string suggestedName, string extension);
    Task OpenFolderAsync(string path);
    Task OpenUrlAsync(string url);
}
