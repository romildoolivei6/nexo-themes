using System.Windows;
using System.Windows.Controls;
using NexoThemes.UI.ViewModels;

namespace NexoThemes.UI.Views;

public partial class FoldersView : UserControl
{
    public FoldersView() => InitializeComponent();

    static string[] Folders(DragEventArgs e) => e.Data.GetData(DataFormats.FileDrop) is string[] files ? [.. files.Where(Directory.Exists)] : [];
    void OnDragOver(object sender, DragEventArgs e) { e.Effects = Folders(e).Length > 0 ? DragDropEffects.Link : DragDropEffects.None; e.Handled = true; }
    void OnDrop(object sender, DragEventArgs e) => (DataContext as FoldersViewModel)?.AddFolders(Folders(e));
}
