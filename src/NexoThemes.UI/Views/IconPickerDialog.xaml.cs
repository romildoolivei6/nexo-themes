using System.Windows;
using System.Windows.Input;
using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;
using NexoThemes.UI.Services;
using NexoThemes.UI.ViewModels;

namespace NexoThemes.UI.Views;

public partial class IconPickerDialog : Window
{
    readonly IconBrowser _browser;
    readonly Action<Exception> _previousHandler = Command.OnError;
    public string? ResultPath { get; private set; }

    public IconPickerDialog(AppServices services, string title, IconCategory category)
    {
        InitializeComponent();
        Title = title;
        DataContext = _browser = new IconBrowser(services, category == IconCategory.Other ? null : category);
        // Enquanto o seletor está aberto, os erros aparecem nele, e não na janela que ficou atrás.
        Command.OnError = Show;
        Closed += (_, _) => Command.OnError = _previousHandler;
        SourceInitialized += (_, _) => Appearance.DressDialog(this);
        Loaded += async (_, _) => { try { await _browser.LoadAsync(); } catch (Exception e) { Show(e); } };
    }

    void Show(Exception e) => Problem.Text = e is NexoException ? e.Message : Loc.T("Não foi possível abrir este arquivo.");

    void OnAccept(object sender, RoutedEventArgs e) => Finish();
    void OnDoubleClick(object sender, MouseButtonEventArgs e) { if (e.OriginalSource is FrameworkElement { DataContext: IconEntry }) Finish(); }

    void Finish()
    {
        if (_browser.Selected is not { } icon) return;
        ResultPath = icon.Path;
        DialogResult = true;
    }
}
