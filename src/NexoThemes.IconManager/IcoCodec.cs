using System.Buffers.Binary;
using NexoThemes.Core.Abstractions;
using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;

namespace NexoThemes.IconManager;

/// <summary>Leitura e escrita de ICO e CUR. Até 128 px em BMP de 32 bits (compatível com todo o Shell); 256 px em PNG.</summary>
public static class IcoCodec
{
    public static readonly int[] IconSizes = [16, 24, 32, 48, 64, 128, 256];
    public static readonly int[] CursorSizes = [32, 48, 64, 96, 128];

    public sealed record Entry(int Width, int Height, int HotX, int HotY, int Offset, int Length, bool Png);

    public static byte[] EncodeIcon(IEnumerable<RasterImage> images, Func<RasterImage, byte[]> png) => Encode(images, 1, null, png);
    public static byte[] EncodeCursor(IEnumerable<RasterImage> images, double hotX, double hotY) => Encode(images, 2, (hotX, hotY), null);

    static byte[] Encode(IEnumerable<RasterImage> images, ushort type, (double X, double Y)? hot, Func<RasterImage, byte[]>? png)
    {
        var list = images.OrderBy(i => i.Width).ToList();
        var blobs = list.Select(i => i.Width >= 256 && png is not null ? png(i) : Bmp(i)).ToList();
        var size = 6 + 16 * list.Count + blobs.Sum(b => b.Length);
        var o = new byte[size];
        BinaryPrimitives.WriteUInt16LittleEndian(o.AsSpan(2), type);
        BinaryPrimitives.WriteUInt16LittleEndian(o.AsSpan(4), (ushort)list.Count);
        var offset = 6 + 16 * list.Count;
        for (var n = 0; n < list.Count; n++)
        {
            var e = o.AsSpan(6 + 16 * n);
            var im = list[n];
            e[0] = (byte)(im.Width >= 256 ? 0 : im.Width);
            e[1] = (byte)(im.Height >= 256 ? 0 : im.Height);
            BinaryPrimitives.WriteUInt16LittleEndian(e[4..], hot is { } h ? (ushort)Math.Clamp(Math.Round(h.X * im.Width), 0, im.Width - 1) : (ushort)1);
            BinaryPrimitives.WriteUInt16LittleEndian(e[6..], hot is { } h2 ? (ushort)Math.Clamp(Math.Round(h2.Y * im.Height), 0, im.Height - 1) : (ushort)32);
            BinaryPrimitives.WriteInt32LittleEndian(e[8..], blobs[n].Length);
            BinaryPrimitives.WriteInt32LittleEndian(e[12..], offset);
            blobs[n].CopyTo(o, offset);
            offset += blobs[n].Length;
        }
        return o;
    }

    static byte[] Bmp(RasterImage im)
    {
        int w = im.Width, h = im.Height, maskStride = (w + 31) / 32 * 4;
        var o = new byte[40 + w * h * 4 + maskStride * h];
        BinaryPrimitives.WriteInt32LittleEndian(o, 40);
        BinaryPrimitives.WriteInt32LittleEndian(o.AsSpan(4), w);
        BinaryPrimitives.WriteInt32LittleEndian(o.AsSpan(8), h * 2); // imagem + máscara
        BinaryPrimitives.WriteInt16LittleEndian(o.AsSpan(12), 1);
        BinaryPrimitives.WriteInt16LittleEndian(o.AsSpan(14), 32);
        BinaryPrimitives.WriteInt32LittleEndian(o.AsSpan(20), w * h * 4 + maskStride * h);
        for (var y = 0; y < h; y++)
        {
            var src = (h - 1 - y) * w * 4;
            for (var x = 0; x < w; x++)
            {
                int s = src + x * 4, d = 40 + (y * w + x) * 4;
                (o[d], o[d + 1], o[d + 2], o[d + 3]) = (im.Rgba[s + 2], im.Rgba[s + 1], im.Rgba[s], im.Rgba[s + 3]);
                if (im.Rgba[s + 3] == 0) o[40 + w * h * 4 + y * maskStride + x / 8] |= (byte)(0x80 >> (x % 8));
            }
        }
        return o;
    }

    /// <summary>Lê o diretório conferindo todos os limites antes de confiar em qualquer deslocamento.</summary>
    public static IReadOnlyList<Entry> ReadEntries(ReadOnlySpan<byte> data, bool cursor)
    {
        if (data.Length < 22 || U16(data, 0) != 0 || U16(data, 2) != (cursor ? 2 : 1)) throw Invalid();
        int count = U16(data, 4);
        if (count is 0 or > 64 || data.Length < 6 + count * 16) throw Invalid();
        var list = new List<Entry>();
        for (var i = 0; i < count; i++)
        {
            var e = data.Slice(6 + i * 16, 16);
            uint length = BinaryPrimitives.ReadUInt32LittleEndian(e[8..]), offset = BinaryPrimitives.ReadUInt32LittleEndian(e[12..]);
            if (length < 24 || offset < 6 + count * 16 || (ulong)offset + length > (ulong)data.Length) throw Invalid();
            var body = data.Slice((int)offset, (int)length);
            int w, h;
            var png = body.StartsWith(ImageProbe.PngSignature);
            if (png) (w, h) = ImageProbe.Size(body) ?? throw Invalid();
            else
            {
                if (body.Length < 40 || BinaryPrimitives.ReadInt32LittleEndian(body) != 40) throw Invalid();
                w = BinaryPrimitives.ReadInt32LittleEndian(body[4..]);
                h = BinaryPrimitives.ReadInt32LittleEndian(body[8..]) / 2;
                int bpp = U16(body, 14);
                if (w is < 1 or > 1024 || h is < 1 or > 1024 || bpp is not (1 or 4 or 8 or 24 or 32)) throw Invalid();
                long palette = bpp <= 8 ? (BinaryPrimitives.ReadUInt32LittleEndian(body[32..]) is var used and > 0 ? used : 1u << bpp) * 4L : 0;
                if (palette > 1024 || 40 + palette + (long)((w * bpp + 31) / 32 * 4) * h > body.Length) throw Invalid();
            }
            if (w is < 1 or > 1024 || h is < 1 or > 1024) throw Invalid();
            list.Add(new(w, h, U16(e, 4), U16(e, 6), (int)offset, (int)length, png));
        }
        return list;
    }

    static int U16(ReadOnlySpan<byte> d, int i) => BinaryPrimitives.ReadUInt16LittleEndian(d[i..]);
    static NexoException Invalid() => new(Loc.T("O arquivo de ícone ou cursor está corrompido ou usa um formato não suportado."));

    /// <summary>Extrai a imagem mais próxima (igual ou maior) do tamanho pedido, em PNG ou RGBA.</summary>
    public static (byte[]? Png, RasterImage? Raster) Extract(byte[] data, int size, bool cursor = false)
    {
        var entries = ReadEntries(data, cursor);
        var e = entries.Where(x => x.Width >= size).OrderBy(x => x.Width).ThenByDescending(x => x.Length).FirstOrDefault()
             ?? entries.OrderByDescending(x => x.Width).ThenByDescending(x => x.Length).First();
        var body = data.AsSpan(e.Offset, e.Length);
        return e.Png ? (body.ToArray(), null) : (null, DecodeBmp(body, e.Width, e.Height));
    }

    static RasterImage DecodeBmp(ReadOnlySpan<byte> b, int w, int h)
    {
        int bpp = U16(b, 14);
        var colors = bpp <= 8 ? (int)(BinaryPrimitives.ReadUInt32LittleEndian(b[32..]) is var used and > 0 ? used : 1u << bpp) : 0;
        int pixels = 40 + colors * 4, stride = (w * bpp + 31) / 32 * 4, maskAt = pixels + stride * h, maskStride = (w + 31) / 32 * 4;
        var hasMask = b.Length >= maskAt + maskStride * h;
        var o = new byte[w * h * 4];
        var anyAlpha = false;
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                int row = pixels + (h - 1 - y) * stride, d = (y * w + x) * 4;
                byte a = 255;
                int c;
                switch (bpp)
                {
                    case 32: c = row + x * 4; a = b[c + 3]; anyAlpha |= a != 0; break;
                    case 24: c = row + x * 3; break;
                    default:
                        var index = b[row + x * bpp / 8] >> (8 - bpp - x * bpp % 8) & ((1 << bpp) - 1);
                        c = 40 + Math.Min(index, colors - 1) * 4;
                        break;
                }
                (o[d], o[d + 1], o[d + 2], o[d + 3]) = (b[c + 2], b[c + 1], b[c], a);
            }
        // Sem canal alfa útil, a transparência vem da máscara de 1 bit.
        if (bpp != 32 || !anyAlpha)
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                    o[(y * w + x) * 4 + 3] = hasMask && (b[maskAt + (h - 1 - y) * maskStride + x / 8] & 0x80 >> (x % 8)) != 0 ? (byte)0 : (byte)255;
        return new(w, h, o);
    }
}

/// <summary>Cursor animado: contêiner RIFF "ACON" com quadros em formato CUR.</summary>
public static class AniCodec
{
    /// <param name="jiffies">Duração de cada quadro, em 1/60 de segundo.</param>
    public static byte[] Encode(IReadOnlyList<byte[]> cursors, int jiffies)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        void Tag(string t) => w.Write(System.Text.Encoding.ASCII.GetBytes(t));
        Tag("RIFF"); w.Write(0); Tag("ACON");
        Tag("anih"); w.Write(36);
        foreach (var v in new[] { 36, cursors.Count, cursors.Count, 0, 0, 0, 0, jiffies, 1 }) w.Write(v);
        Tag("LIST");
        w.Write(4 + cursors.Sum(c => 8 + c.Length + (c.Length & 1)));
        Tag("fram");
        foreach (var c in cursors)
        {
            Tag("icon"); w.Write(c.Length); w.Write(c);
            if ((c.Length & 1) == 1) w.Write((byte)0);
        }
        w.Flush();
        var o = ms.ToArray();
        BinaryPrimitives.WriteInt32LittleEndian(o.AsSpan(4), o.Length - 8);
        return o;
    }

    /// <summary>
    /// Valida a estrutura inteira e devolve os quadros. O cabeçalho precisa ter exatamente 36 bytes e aparecer uma vez:
    /// ANI malformados já foram usados para atacar o Windows.
    /// </summary>
    public static (IReadOnlyList<byte[]> Frames, int Jiffies) Decode(byte[] data)
    {
        static NexoException Bad() => new(Loc.T("O cursor animado está corrompido ou usa um formato não suportado."));
        static bool Is(ReadOnlySpan<byte> s, string t) => s.Length >= 4 && s[0] == t[0] && s[1] == t[1] && s[2] == t[2] && s[3] == t[3];
        if (data.Length < 12 || !Is(data, "RIFF") || !Is(data.AsSpan(8), "ACON")) throw Bad();
        var frames = new List<byte[]>();
        int headers = 0, jiffies = 6, declared = 0;
        void Walk(int start, int end, bool inFrames)
        {
            var p = start;
            while (p + 8 <= end)
            {
                var len = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(p + 4));
                if (len > (uint)(end - p - 8)) throw Bad();
                var n = (int)len;
                var span = data.AsSpan(p);
                if (Is(span, "anih"))
                {
                    if (n != 36 || ++headers > 1) throw Bad();
                    declared = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(p + 12));
                    jiffies = Math.Clamp(BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(p + 36)), 1, 120);
                    if ((BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(p + 40)) & 1) == 0) throw Bad(); // quadros sem formato CUR/ICO
                }
                else if (Is(span, "LIST") && n >= 4)
                {
                    if (inFrames) throw Bad();
                    if (Is(data.AsSpan(p + 8), "fram")) Walk(p + 12, p + 8 + n, true);
                }
                else if (inFrames && Is(span, "icon"))
                {
                    if (frames.Count >= 256) throw Bad();
                    frames.Add(data.AsSpan(p + 8, n).ToArray());
                }
                p += 8 + n + (n & 1);
            }
        }
        Walk(12, data.Length, false);
        if (headers != 1 || frames.Count == 0 || declared != frames.Count) throw Bad();
        foreach (var f in frames) IcoCodec.ReadEntries(f, cursor: f.Length > 2 && f[2] == 2);
        return (frames, jiffies);
    }
}
