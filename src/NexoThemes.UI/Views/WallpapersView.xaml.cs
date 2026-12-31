using System.Windows;
using System.Windows.Controls;
using NexoThemes.UI.ViewModels;

namespace NexoThemes.UI.Views;

public partial class WallpapersView : UserControl
{
    public WallpapersView() => InitializeComponent();

    static string[] Images(DragEventArgs e) => e.Data.GetData(DataFormats.FileDrop) is string[] files
        ? [.. files.Where(f => Path.GetExtension(f).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".bmp" or ".webp")] : [];
    void OnDragOver(object sender, DragEventArgs e) { e.Effects = Images(e).Length > 0 ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; }
    async void OnDrop(object sender, DragEventArgs e)
    {
        try { if (DataContext is WallpapersViewModel vm) await vm.ImportFilesAsync(Images(e)); }
        catch (Exception x) { Command.OnError(x); }
    }
}
