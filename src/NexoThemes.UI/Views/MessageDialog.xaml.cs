using System.Windows;
using System.Windows.Automation;
using NexoThemes.Core.Localization;
using NexoThemes.UI.Services;

namespace NexoThemes.UI.Views;

/// <summary>Confirmação ou pedido de um texto curto.</summary>
public partial class MessageDialog : Window
{
    public string Value => Input.Text;

    public MessageDialog(string title, string message, string? accept, bool destructive, string? initial = null)
    {
        InitializeComponent();
        Title = Core.Common.AppInfo.Name;
        (Heading.Text, Message.Text) = (title, message);
        Accept.Content = accept ?? Loc.T("Salvar");
        // Em ações destrutivas, Enter não confirma por engano.
        if (destructive) Accept.IsDefault = false;
        if (initial is not null)
        {
            Input.Visibility = Visibility.Visible;
            Input.Text = initial;
            AutomationProperties.SetName(Input, message);
            Loaded += (_, _) => { Input.Focus(); Input.SelectAll(); };
        }
        SourceInitialized += (_, _) => Appearance.DressDialog(this);
    }

    void OnAccept(object sender, RoutedEventArgs e) => DialogResult = true;
}
