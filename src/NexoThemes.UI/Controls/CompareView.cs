using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using NexoThemes.Core.Localization;

namespace NexoThemes.UI.Controls;

/// <summary>Compara dois <see cref="DesktopPreview"/> com uma divisória arrastável: à esquerda, agora; à direita, depois.</summary>
public sealed class CompareView : Grid
{
    static DependencyProperty Dp(string name, Type type, object? value, FrameworkPropertyMetadataOptions o = FrameworkPropertyMetadataOptions.None) =>
        DependencyProperty.Register(name, type, typeof(CompareView), new FrameworkPropertyMetadata(value, o, (d, _) => ((CompareView)d).Sync()));
    public static readonly DependencyProperty BeforeProperty = Dp(nameof(Before), typeof(object), null);
    public static readonly DependencyProperty AfterProperty = Dp(nameof(After), typeof(object), null);
    public static readonly DependencyProperty SplitProperty = Dp(nameof(Split), typeof(double), 0.5, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault);
    public object? Before { get => GetValue(BeforeProperty); set => SetValue(BeforeProperty, value); }
    public object? After { get => GetValue(AfterProperty); set => SetValue(AfterProperty, value); }
    public double Split { get => (double)GetValue(SplitProperty); set => SetValue(SplitProperty, value); }

    readonly DesktopPreview _before = new(), _after = new();
    readonly Border _line = new() { Width = 3, Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, IsHitTestVisible = false };
    readonly Border _knob;
    readonly Border _left, _right;

    public CompareView()
    {
        Focusable = true;
        Background = Brushes.Transparent;
        Cursor = Cursors.SizeWE;
        AutomationProperties.SetName(this, Loc.T("Comparação entre a aparência atual e a do tema. Use as setas para mover a divisória."));
        _knob = new Border
        {
            Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false,
            Child = new TextBlock { Text = "\uE76B\u200A\uE76C", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 10, Foreground = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        _left = Label(Loc.T("Agora"), HorizontalAlignment.Left);
        _right = Label(Loc.T("Depois"), HorizontalAlignment.Right);
        foreach (UIElement e in new UIElement[] { _after, _before, _line, _knob, _left, _right }) Children.Add(e);
        SizeChanged += (_, _) => Sync();
    }

    static Border Label(string text, HorizontalAlignment side) => new()
    {
        Background = new SolidColorBrush(Color.FromArgb(0xC8, 0x12, 0x13, 0x16)), CornerRadius = new CornerRadius(5), Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(12),
        HorizontalAlignment = side, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false,
        Child = new TextBlock { Text = text, Foreground = Brushes.White, FontSize = 12, FontWeight = FontWeights.SemiBold },
    };

    protected override Size MeasureOverride(Size available)
    {
        // Mantém 16:9 e ocupa a largura disponível.
        var w = double.IsInfinity(available.Width) ? 960 : available.Width;
        var h = w * 9 / 16;
        if (!double.IsInfinity(available.Height) && h > available.Height) { h = available.Height; w = h * 16 / 9; }
        base.MeasureOverride(new Size(w, h));
        return new Size(w, h);
    }

    void Sync()
    {
        if (_before is null) return;
        _before.DataContext = Before;
        _after.DataContext = After;
        double x = ActualWidth * Math.Clamp(Split, 0, 1);
        _before.Clip = new RectangleGeometry(new Rect(0, 0, x, ActualHeight));
        Clip = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight), 10, 10);
        _line.Margin = new Thickness(x - 1.5, 0, 0, 0);
        _knob.Margin = new Thickness(x - 17, 0, 0, 0);
        _left.Opacity = x > 90 ? 1 : 0;
        _right.Opacity = ActualWidth - x > 90 ? 1 : 0;
    }

    void Move(MouseEventArgs e) => Split = Math.Clamp(e.GetPosition(this).X / Math.Max(1, ActualWidth), 0, 1);
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { Focus(); CaptureMouse(); Move(e); }
    protected override void OnMouseMove(MouseEventArgs e) { if (IsMouseCaptured) Move(e); }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key is Key.Left or Key.Right) { Split = Math.Clamp(Split + (e.Key == Key.Left ? -0.05 : 0.05), 0, 1); e.Handled = true; }
        else base.OnKeyDown(e);
    }
}
