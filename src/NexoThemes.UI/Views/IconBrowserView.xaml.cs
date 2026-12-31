using System.Windows;
using System.Windows.Controls;
using NexoThemes.UI.ViewModels;

namespace NexoThemes.UI.Views;

public partial class IconBrowserView : UserControl
{
    public IconBrowserView() => InitializeComponent();

    static string[] Files(DragEventArgs e) => e.Data.GetData(DataFormats.FileDrop) is string[] files
        ? [.. files.Where(f => Path.GetExtension(f).ToLowerInvariant() is ".ico" or ".png" or ".svg")] : [];
    void OnDragOver(object sender, DragEventArgs e) { e.Effects = Files(e).Length > 0 ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; }
    async void OnDrop(object sender, DragEventArgs e)
    {
        try { if (DataContext is IconBrowser b) await b.ImportFilesAsync(Files(e)); }
        catch (Exception x) { Command.OnError(x); }
    }
}
