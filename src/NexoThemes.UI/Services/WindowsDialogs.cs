using System.Diagnostics;
using System.Windows;
using Microsoft.Win32;
using NexoThemes.Core.Models;
using NexoThemes.UI.Views;

namespace NexoThemes.UI.Services;

public sealed class WindowsDialogs(AppServices services) : IDialogs
{
    static Window? Owner => Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) ?? Application.Current.MainWindow;

    public IReadOnlyList<string> PickFiles(string title, string filter, bool multiple)
    {
        var d = new OpenFileDialog { Title = title, Filter = filter, Multiselect = multiple, CheckFileExists = true };
        return d.ShowDialog(Owner) == true ? d.FileNames : [];
    }

    public IReadOnlyList<string> PickFolders(string title, bool multiple)
    {
        var d = new OpenFolderDialog { Title = title, Multiselect = multiple };
        return d.ShowDialog(Owner) == true ? d.FolderNames : [];
    }

    public string? SaveFile(string title, string filter, string suggestedName)
    {
        var d = new SaveFileDialog { Title = title, Filter = filter, FileName = suggestedName, AddExtension = true };
        return d.ShowDialog(Owner) == true ? d.FileName : null;
    }

    public bool Confirm(string title, string message, string accept, bool destructive = false) =>
        new MessageDialog(title, message, accept, destructive) { Owner = Owner }.ShowDialog() == true;

    public string? AskText(string title, string label, string initial)
    {
        var d = new MessageDialog(title, label, null, false, initial) { Owner = Owner };
        return d.ShowDialog() == true ? d.Value.Trim() : null;
    }

    public string? PickIcon(string title, IconCategory category)
    {
        var d = new IconPickerDialog(services, title, category) { Owner = Owner };
        return d.ShowDialog() == true ? d.ResultPath : null;
    }

    public void OpenFolder(string path)
    {
        if (Directory.Exists(path)) Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { path } })?.Dispose();
    }

    public void OpenUrl(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == "https") Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true })?.Dispose();
    }
}
