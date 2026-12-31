using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using NexoThemes.Core.Models;

namespace NexoThemes.UI.Controls;

/// <summary>Imagem com carregamento assíncrono, cantos arredondados, os modos de ajuste do papel de parede e quadros animados.</summary>
public sealed class Pic : FrameworkElement
{
    static DependencyProperty Dp<T>(string name, T value, bool reload = false) => DependencyProperty.Register(name, typeof(T), typeof(Pic),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender, reload ? (d, _) => ((Pic)d).Reload() : null));

    public static readonly DependencyProperty SourceProperty = Dp<object?>(nameof(Source), null, true);
    public static readonly DependencyProperty DecodeProperty = Dp(nameof(Decode), 96, true);
    public static readonly DependencyProperty RadiusProperty = Dp(nameof(Radius), 0d);
    public static readonly DependencyProperty ModeProperty = Dp(nameof(Mode), WallpaperPosition.Fit);
    public static readonly DependencyProperty ReferenceWidthProperty = Dp(nameof(ReferenceWidth), 1920d);
    public static readonly DependencyProperty AnimateProperty = Dp(nameof(Animate), true, true);

    /// <summary>Caminho do arquivo ou PNG em memória.</summary>
    public object? Source { get => GetValue(SourceProperty); set => SetValue(SourceProperty, value); }
    /// <summary>Maior lado, em pixels, a manter na memória.</summary>
    public int Decode { get => (int)GetValue(DecodeProperty); set => SetValue(DecodeProperty, value); }
    public double Radius { get => (double)GetValue(RadiusProperty); set => SetValue(RadiusProperty, value); }
    public WallpaperPosition Mode { get => (WallpaperPosition)GetValue(ModeProperty); set => SetValue(ModeProperty, value); }
    /// <summary>Largura do monitor representado; define a escala nos modos Centralizar e Lado a lado.</summary>
    public double ReferenceWidth { get => (double)GetValue(ReferenceWidthProperty); set => SetValue(ReferenceWidthProperty, value); }
    public bool Animate { get => (bool)GetValue(AnimateProperty); set => SetValue(AnimateProperty, value); }

    LoadedImage? _image;
    DispatcherTimer? _timer;
    int _frame, _version;

    public Pic()
    {
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        IsVisibleChanged += (_, _) => UpdateTimer();
        Unloaded += (_, _) => _timer?.Stop();
    }

    async void Reload()
    {
        var version = ++_version;
        var source = Source;
        var image = source is null ? null : await ImageLoader.LoadAsync(source, Decode);
        if (version != _version) return;
        (_image, _frame) = (image, 0);
        UpdateTimer();
        InvalidateVisual();
    }

    void UpdateTimer()
    {
        // Respeita a preferência do Windows de reduzir animações e não gasta CPU quando oculto.
        var run = Animate && IsVisible && _image is { Frames.Length: > 1 } && SystemParameters.ClientAreaAnimation;
        if (!run) { _timer?.Stop(); return; }
        _timer ??= new DispatcherTimer(DispatcherPriority.Background);
        _timer.Tick -= Next;
        _timer.Tick += Next;
        _timer.Interval = TimeSpan.FromMilliseconds(Math.Max(33, _image!.FrameMs));
        _timer.Start();
    }

    void Next(object? s, EventArgs e)
    {
        if (_image is null) return;
        _frame = (_frame + 1) % _image.Frames.Length;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (_image is null || w <= 0 || h <= 0) return;
        var source = _image.Frames[Math.Min(_frame, _image.Frames.Length - 1)];
        var box = new Rect(0, 0, w, h);
        dc.PushClip(new RectangleGeometry(box, Radius, Radius));
        double iw = _image.PixelWidth, ih = _image.PixelHeight, scale = w / ReferenceWidth;
        Rect Centered(double k) => new((w - iw * k) / 2, (h - ih * k) / 2, iw * k, ih * k);
        switch (Mode)
        {
            case WallpaperPosition.Stretch: dc.DrawImage(source, box); break;
            case WallpaperPosition.Fill or WallpaperPosition.Span: dc.DrawImage(source, Centered(Math.Max(w / iw, h / ih))); break;
            case WallpaperPosition.Center: dc.DrawImage(source, Centered(scale)); break;
            case WallpaperPosition.Tile:
                var brush = new ImageBrush(source) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, Math.Max(2, iw * scale), Math.Max(2, ih * scale)) };
                dc.DrawRectangle(brush, null, box);
                break;
            default: dc.DrawImage(source, Centered(Math.Min(w / iw, h / ih))); break;
        }
        dc.Pop();
    }
}
