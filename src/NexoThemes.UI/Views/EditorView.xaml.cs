using System.Windows;
using System.Windows.Controls;
using NexoThemes.UI.ViewModels;

namespace NexoThemes.UI.Views;

public partial class EditorView : UserControl
{
    public EditorView() => InitializeComponent();

    void OnClearSlot(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: SlotRow row } && DataContext is EditorViewModel vm) vm.ClearSlot.Execute(row);
    }
}
