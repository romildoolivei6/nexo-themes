using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NexoThemes.Core.Common;

namespace NexoThemes.UI.Controls;

/// <summary>Campo contínuo de cores: matiz na horizontal, claridade na vertical. Aceita mouse e setas do teclado.</summary>
public sealed class ColorField : FrameworkElement
{
    public static readonly DependencyProperty ColorProperty = DependencyProperty.Register(nameof(Color), typeof(Rgb), typeof(ColorField),
        new FrameworkPropertyMetadata(new Rgb(30, 155, 215), FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));
    public Rgb Color { get => (Rgb)GetValue(ColorProperty); set => SetValue(ColorProperty, value); }

    static readonly BitmapSource Field = Build();
    const double Saturation = 0.72, Top = 0.90, Bottom = 0.12;

    public ColorField() { Focusable = true; Cursor = Cursors.Cross; Height = 96; }

    static BitmapSource Build()
    {
        const int w = 180, h = 48;
        var px = new byte[w * h * 4];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var c = At(x / (w - 1d), y / (h - 1d));
                var i = (y * w + x) * 4;
                (px[i], px[i + 1], px[i + 2], px[i + 3]) = (c.B, c.G, c.R, 255);
            }
        var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
        b.Freeze();
        return b;
    }

    static Rgb At(double x, double y) => Rgb.FromHsl(x * 359, Saturation, Top + (Bottom - Top) * y);

    protected override void OnRender(DrawingContext dc)
    {
        var box = new Rect(0, 0, ActualWidth, ActualHeight);
        dc.PushClip(new RectangleGeometry(box, 6, 6));
        dc.DrawImage(Field, box);
        dc.Pop();
        var (h, _, l) = Color.ToHsl();
        var p = new Point(h / 359 * box.Width, Math.Clamp((l - Top) / (Bottom - Top), 0, 1) * box.Height);
        dc.DrawEllipse(null, new Pen(Brushes.Black, 3.5), p, 6, 6);
        dc.DrawEllipse(null, new Pen(Brushes.White, 2), p, 6, 6);
        if (IsKeyboardFocused) dc.DrawRoundedRectangle(null, new Pen((Brush)FindResource("TextBrush"), 2), Rect.Inflate(box, 2, 2), 8, 8);
    }

    void Pick(Point p) => Color = At(Math.Clamp(p.X / ActualWidth, 0, 1), Math.Clamp(p.Y / ActualHeight, 0, 1));
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { Focus(); CaptureMouse(); Pick(e.GetPosition(this)); e.Handled = true; }
    protected override void OnMouseMove(MouseEventArgs e) { if (IsMouseCaptured) Pick(e.GetPosition(this)); }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();
    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnGotKeyboardFocus(e); InvalidateVisual(); }
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnLostKeyboardFocus(e); InvalidateVisual(); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        var (h, _, l) = Color.ToHsl();
        double x = h / 359, y = Math.Clamp((l - Top) / (Bottom - Top), 0, 1);
        switch (e.Key)
        {
            case Key.Left: x -= 0.02; break;
            case Key.Right: x += 0.02; break;
            case Key.Up: y -= 0.05; break;
            case Key.Down: y += 0.05; break;
            default: base.OnKeyDown(e); return;
        }
        Color = At(Math.Clamp(x, 0, 1), Math.Clamp(y, 0, 1));
        e.Handled = true;
    }
}
