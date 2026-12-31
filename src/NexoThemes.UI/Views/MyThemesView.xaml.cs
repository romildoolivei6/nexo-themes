using System.Windows;
using System.Windows.Controls;
using NexoThemes.UI.ViewModels;

namespace NexoThemes.UI.Views;

public partial class MyThemesView : UserControl
{
    public MyThemesView() => InitializeComponent();

    static string[] Packages(DragEventArgs e) => e.Data.GetData(DataFormats.FileDrop) is string[] files ? [.. files.Where(f => f.EndsWith(".nexotheme", StringComparison.OrdinalIgnoreCase))] : [];
    void OnDragOver(object sender, DragEventArgs e) { e.Effects = Packages(e).Length > 0 ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; }
    async void OnDrop(object sender, DragEventArgs e)
    {
        try { if (DataContext is MyThemesViewModel vm) await vm.ImportFilesAsync(Packages(e)); }
        catch (Exception x) { Command.OnError(x); }
    }
}
