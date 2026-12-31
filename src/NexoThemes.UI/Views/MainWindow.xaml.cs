using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using NexoThemes.UI.Services;
using NexoThemes.UI.ViewModels;

namespace NexoThemes.UI.Views;

public partial class MainWindow : Window
{
    readonly MainViewModel _vm;
    readonly DispatcherTimer _noticeTimer = new() { Interval = TimeSpan.FromSeconds(9) };
    bool _syncing;

    public MainWindow(MainViewModel vm)
    {
        InitializeComponent();
        DataContext = _vm = vm;
        Footer.ItemsSource = new[] { vm.SettingsItem };
        var settings = vm.Services.Settings.Current;
        Width = Math.Clamp(settings.WindowWidth, MinWidth, Math.Max(MinWidth, SystemParameters.WorkArea.Width));
        Height = Math.Clamp(settings.WindowHeight, MinHeight, Math.Max(MinHeight, SystemParameters.WorkArea.Height));
        if (settings.WindowMaximized) WindowState = WindowState.Maximized;
        SourceInitialized += (_, _) => Appearance.Dress(this);
        vm.PropertyChanged += OnModelChanged;
        _noticeTimer.Tick += (_, _) => { _noticeTimer.Stop(); if (_vm.Notice is { Action: null, Kind: NoticeKind.Success or NoticeKind.Info }) _vm.Notice = null; };
        Closing += OnClosing;
    }

    void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MainViewModel.Selected): SyncMenu(); break;
            case nameof(MainViewModel.Notice): _noticeTimer.Stop(); if (_vm.Notice is not null) _noticeTimer.Start(); break;
            case nameof(MainViewModel.Page): AnimatePage(); break;
        }
    }

    void SyncMenu()
    {
        _syncing = true;
        Menu.SelectedItem = _vm.IsSettings ? null : _vm.Selected;
        Footer.SelectedItem = _vm.IsSettings ? _vm.SettingsItem : null;
        _syncing = false;
    }

    void OnNavigate(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && ((ListBox)sender).SelectedItem is NavItem item) _vm.Selected = item;
    }

    /// <summary>Clicar no item já selecionado volta à página dele quando se está em um detalhe.</summary>
    protected override void OnPreviewMouseLeftButtonUp(System.Windows.Input.MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonUp(e);
        if (e.OriginalSource is FrameworkElement { DataContext: NavItem item } && item == _vm.Selected && item.Page != _vm.Page) _vm.Selected = item;
    }

    void AnimatePage()
    {
        if (!SystemParameters.ClientAreaAnimation) return;
        PageHost.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    void OnClosing(object? sender, CancelEventArgs e)
    {
        // Fechar no meio de um lote deixaria a operação pela metade; espera terminar.
        if (_vm.Busy) { e.Cancel = true; return; }
        var s = _vm.Services.Settings.Current;
        s.WindowMaximized = WindowState == WindowState.Maximized;
        if (WindowState == WindowState.Normal) (s.WindowWidth, s.WindowHeight) = (Width, Height);
        _vm.Services.Settings.Save();
    }
}
