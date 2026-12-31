using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using NexoThemes.Core.Models;

namespace NexoThemes.UI.Services;

/// <summary>Tema do próprio aplicativo: claro, escuro, automático e alto contraste, com Mica no Windows 11.</summary>
public static class Appearance
{
    static AppTheme _mode;
    static ResourceDictionary? _palette;
    public static bool IsDark { get; private set; }
    public static event Action? Changed;

    public static void Initialize(AppTheme mode)
    {
        _mode = mode;
        Load();
        SystemEvents.UserPreferenceChanged += OnPreference;
        SystemParameters.StaticPropertyChanged += (_, e) => { if (e.PropertyName == nameof(SystemParameters.HighContrast)) Refresh(); };
    }

    public static void Shutdown() => SystemEvents.UserPreferenceChanged -= OnPreference;
    static void OnPreference(object? s, UserPreferenceChangedEventArgs e) { if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color) Refresh(); }
    static void Refresh() => Application.Current?.Dispatcher.BeginInvoke(Load);

    public static void Use(AppTheme mode) { _mode = mode; Load(); }

    static bool SystemPrefersDark()
    {
        using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return k?.GetValue("AppsUseLightTheme") is 0;
    }

    static void Load()
    {
        var dark = _mode switch { AppTheme.Dark => true, AppTheme.Light => false, _ => SystemPrefersDark() };
        var name = SystemParameters.HighContrast ? "HighContrast" : dark ? "Dark" : "Light";
        var next = new ResourceDictionary { Source = new Uri($"/NexoThemes;component/Styles/{name}.xaml", UriKind.Relative) };
        var merged = Application.Current.Resources.MergedDictionaries;
        if (_palette is not null) merged.Remove(_palette);
        merged.Insert(0, _palette = next);
        IsDark = dark;
        foreach (Window w in Application.Current.Windows) if (w is Views.MainWindow) Dress(w); else DressDialog(w);
        Changed?.Invoke();
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
    [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(nint window, ref Margins margins);
    [StructLayout(LayoutKind.Sequential)] struct Margins { public int Left, Right, Top, Bottom; }

    /// <summary>Caixas de diálogo têm fundo sólido; só a barra de título acompanha o tema.</summary>
    public static void DressDialog(Window w)
    {
        if (PresentationSource.FromVisual(w) is not HwndSource source || source.Handle == 0) return;
        var dark = IsDark ? 1 : 0;
        DwmSetWindowAttribute(source.Handle, 20, ref dark, 4);
    }

    /// <summary>Barra de título escura e, a partir do Windows 11 22H2, fundo Mica. No Windows 10 o fundo é sólido.</summary>
    public static void Dress(Window w)
    {
        if (PresentationSource.FromVisual(w) is not HwndSource source || source.Handle == 0) return;
        var dark = IsDark ? 1 : 0;
        DwmSetWindowAttribute(source.Handle, 20, ref dark, 4);
        var mica = Environment.OSVersion.Version.Build >= 22621 && !SystemParameters.HighContrast;
        if (mica)
        {
            var type = 2;
            var margins = new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 };
            mica = DwmSetWindowAttribute(source.Handle, 38, ref type, 4) == 0 && DwmExtendFrameIntoClientArea(source.Handle, ref margins) == 0;
        }
        source.CompositionTarget.BackgroundColor = mica ? Colors.Transparent : ((SolidColorBrush)Application.Current.Resources["WindowBrush"]).Color;
        if (mica) w.Background = Brushes.Transparent; else w.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, "WindowBrush");
    }
}
