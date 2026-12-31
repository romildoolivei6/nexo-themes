using NexoThemes.Core.Abstractions;
using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using SkiaSharp;
using Svg.Skia;

namespace NexoThemes.IconManager;

/// <summary>Desenho e conversão com Skia: garante SVG e WebP mesmo em Windows sem esses codecs.</summary>
public sealed class SkiaRenderer : IImageRenderer
{
    static readonly SKSamplingOptions Quality = new(SKCubicResampler.Mitchell);
    static readonly SKSamplingOptions Down = new(SKFilterMode.Linear, SKMipmapMode.Linear);

    static NexoException Bad() => new(Loc.T("A imagem está corrompida ou é grande demais."));

    public RasterImage RenderSvg(string svg, int size)
    {
        using var doc = new SKSvg();
        // A imagem pertence ao SKSvg e é liberada junto com ele.
        var picture = doc.FromSvg(svg) ?? throw new NexoException(Loc.T("O arquivo SVG é inválido."));
        var box = picture.CullRect;
        if (box.Width <= 0 || box.Height <= 0) throw new NexoException(Loc.T("O arquivo SVG é inválido."));
        using var surface = Surface(size, size);
        var k = size / Math.Max(box.Width, box.Height);
        surface.Canvas.Translate((size - box.Width * k) / 2 - box.Left * k, (size - box.Height * k) / 2 - box.Top * k);
        surface.Canvas.Scale(k);
        surface.Canvas.DrawPicture(picture);
        return Read(surface, size, size);
    }

    static SKSurface Surface(int w, int h)
    {
        var s = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul)) ?? throw Bad();
        s.Canvas.Clear(SKColors.Transparent);
        return s;
    }

    static RasterImage Read(SKSurface surface, int w, int h)
    {
        surface.Canvas.Flush();
        using var image = surface.Snapshot();
        using var target = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        if (!image.ReadPixels(target.Info, target.GetPixels(), target.RowBytes, 0, 0)) throw Bad();
        return new(w, h, target.Bytes);
    }

    static SKImage Decode(byte[] data)
    {
        if (ImageProbe.Size(data) is null) throw Bad();
        using var stream = new SKMemoryStream(data);
        using var codec = SKCodec.Create(stream) ?? throw Bad();
        using var bitmap = SKBitmap.Decode(codec, new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Premul)) ?? throw Bad();
        using var upright = Orient(bitmap, codec.EncodedOrigin);
        return SKImage.FromBitmap(upright);
    }

    /// <summary>Aplica a rotação gravada por câmeras e celulares.</summary>
    static SKBitmap Orient(SKBitmap b, SKEncodedOrigin origin)
    {
        if (origin is not (SKEncodedOrigin.BottomRight or SKEncodedOrigin.RightTop or SKEncodedOrigin.LeftBottom)) return b.Copy();
        var side = origin != SKEncodedOrigin.BottomRight;
        var r = new SKBitmap(side ? b.Height : b.Width, side ? b.Width : b.Height, b.ColorType, b.AlphaType);
        using var c = new SKCanvas(r);
        switch (origin)
        {
            case SKEncodedOrigin.BottomRight: c.Translate(r.Width, r.Height); c.RotateDegrees(180); break;
            case SKEncodedOrigin.RightTop: c.Translate(r.Width, 0); c.RotateDegrees(90); break;
            default: c.Translate(0, r.Height); c.RotateDegrees(270); break;
        }
        c.DrawBitmap(b, 0, 0);
        return r;
    }

    public RasterImage DecodeSquare(byte[] data, int size)
    {
        using var image = Decode(data);
        using var surface = Surface(size, size);
        var k = Math.Min((float)size / image.Width, (float)size / image.Height);
        float w = image.Width * k, h = image.Height * k;
        surface.Canvas.DrawImage(image, SKRect.Create((size - w) / 2, (size - h) / 2, w, h), k < 1 ? Down : Quality);
        return Read(surface, size, size);
    }

    public (int Width, int Height) Measure(byte[] data)
    {
        using var image = Decode(data);
        return (image.Width, image.Height);
    }

    public byte[] EncodePng(RasterImage image)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(image.Width, image.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        System.Runtime.InteropServices.Marshal.Copy(image.Rgba, 0, bitmap.GetPixels(), image.Rgba.Length);
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return encoded.ToArray();
    }

    public byte[] Convert(byte[] data, int maxWidth, int maxHeight, bool jpeg, int quality = 92)
    {
        using var image = Decode(data);
        var k = Math.Min(1f, Math.Min((float)maxWidth / image.Width, (float)maxHeight / image.Height));
        int w = Math.Max(1, (int)MathF.Round(image.Width * k)), h = Math.Max(1, (int)MathF.Round(image.Height * k));
        using var surface = Surface(w, h);
        if (jpeg) surface.Canvas.Clear(SKColors.White);
        surface.Canvas.DrawImage(image, SKRect.Create(w, h), k < 1 ? Down : Quality);
        using var result = surface.Snapshot();
        using var encoded = result.Encode(jpeg ? SKEncodedImageFormat.Jpeg : SKEncodedImageFormat.Png, quality);
        return encoded.ToArray();
    }

    public Rgb DominantColor(byte[] data)
    {
        var im = DecodeSquare(data, 32);
        var buckets = new Dictionary<int, (double W, double R, double G, double B)>();
        for (var i = 0; i < im.Rgba.Length; i += 4)
        {
            if (im.Rgba[i + 3] < 128) continue;
            var c = new Rgb(im.Rgba[i], im.Rgba[i + 1], im.Rgba[i + 2]);
            var weight = 0.2 + c.ToHsl().S; // tons vivos identificam melhor o ícone do que cinzas
            var key = c.R >> 5 << 10 | c.G >> 5 << 5 | c.B >> 5;
            var b = buckets.GetValueOrDefault(key);
            buckets[key] = (b.W + weight, b.R + c.R * weight, b.G + c.G * weight, b.B + c.B * weight);
        }
        if (buckets.Count == 0) return new(128, 128, 128);
        var top = buckets.Values.MaxBy(b => b.W);
        return new((byte)(top.R / top.W), (byte)(top.G / top.W), (byte)(top.B / top.W));
    }
}
