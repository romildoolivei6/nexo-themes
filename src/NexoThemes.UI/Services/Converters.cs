using System.Collections;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using NexoThemes.Core.Common;

namespace NexoThemes.UI.Services;

/// <summary>Visível quando há valor: verdadeiro, texto não vazio, coleção com itens ou objeto não nulo. Parâmetro "nao" inverte.</summary>
public sealed class HasToVisibility : IValueConverter
{
    public object Convert(object? value, Type type, object? parameter, CultureInfo culture)
    {
        var has = value switch { null => false, bool b => b, string s => s.Length > 0, int i => i > 0, ICollection c => c.Count > 0, _ => true };
        if (parameter is "nao") has = !has;
        return has ? Visibility.Visible : Visibility.Collapsed;
    }
    public object ConvertBack(object value, Type type, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class RgbToBrush : IValueConverter
{
    public object Convert(object? value, Type type, object? parameter, CultureInfo culture)
    {
        var c = value is Rgb rgb ? rgb : new Rgb(128, 128, 128);
        var brush = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
        brush.Freeze();
        return brush;
    }
    public object ConvertBack(object value, Type type, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Caminho de .cur/.ani para o cursor mostrado ao passar o mouse sobre a amostra.</summary>
public sealed class PathToCursor : IValueConverter
{
    public object? Convert(object? value, Type type, object? parameter, CultureInfo culture)
    {
        if (value is not string path || !File.Exists(path)) return null;
        try { return new Cursor(path, scaleWithDpi: true); }
        catch (Exception e) when (e is ArgumentException or IOException) { return null; }
    }
    public object ConvertBack(object value, Type type, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
