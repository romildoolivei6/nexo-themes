using NexoThemes.Core.Models;

namespace NexoThemes.UI.Services;

/// <summary>Janelas de sistema e caixas de diálogo, separadas dos ViewModels para permitir testes.</summary>
public interface IDialogs
{
    IReadOnlyList<string> PickFiles(string title, string filter, bool multiple);
    IReadOnlyList<string> PickFolders(string title, bool multiple);
    string? SaveFile(string title, string filter, string suggestedName);
    bool Confirm(string title, string message, string accept, bool destructive = false);
    /// <summary>Devolve o caminho do .ico escolhido ou nulo.</summary>
    string? PickIcon(string title, IconCategory category);
    string? AskText(string title, string label, string initial);
    void OpenFolder(string path);
    void OpenUrl(string url);
}
