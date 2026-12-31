using System.Buffers.Binary;

namespace NexoThemes.IconManager;

/// <summary>Reconhece o formato pelo conteúdo e lê as dimensões sem decodificar a imagem.</summary>
public static class ImageProbe
{
    public static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    public const int MaxSide = 16384;
    public const long MaxPixels = 120_000_000;

    /// <summary>Extensão real do conteúdo: .png, .jpg, .bmp, .webp, .ico, .cur, .ani, .svg ou nula.</summary>
    public static string? Detect(ReadOnlySpan<byte> d)
    {
        if (d.StartsWith(PngSignature)) return ".png";
        if (d.Length > 3 && d[0] == 0xFF && d[1] == 0xD8 && d[2] == 0xFF) return ".jpg";
        if (d.Length > 26 && d[0] == 'B' && d[1] == 'M') return ".bmp";
        if (d.Length > 16 && d.StartsWith("RIFF"u8)) return d[8..].StartsWith("WEBP"u8) ? ".webp" : d[8..].StartsWith("ACON"u8) ? ".ani" : null;
        if (d.Length > 22 && d[0] == 0 && d[1] == 0 && d[3] == 0) return d[2] switch { 1 => ".ico", 2 => ".cur", _ => null };
        var head = System.Text.Encoding.UTF8.GetString(d[..Math.Min(d.Length, 2048)]).TrimStart('\uFEFF', ' ', '\r', '\n', '\t');
        return head.StartsWith('<') && head.Contains("<svg", StringComparison.OrdinalIgnoreCase) ? ".svg" : null;
    }

    public static (int Width, int Height)? Size(ReadOnlySpan<byte> d)
    {
        switch (Detect(d))
        {
            case ".png" when d.Length >= 24:
                return Ok(BinaryPrimitives.ReadUInt32BigEndian(d[16..]), BinaryPrimitives.ReadUInt32BigEndian(d[20..]));
            case ".bmp":
                return Ok((uint)Math.Abs((long)BinaryPrimitives.ReadInt32LittleEndian(d[18..])), (uint)Math.Abs((long)BinaryPrimitives.ReadInt32LittleEndian(d[22..])));
            case ".jpg":
                for (var i = 2; i + 9 < d.Length;)
                {
                    if (d[i] != 0xFF) { i++; continue; }
                    var m = d[i + 1];
                    if (m is 0xFF) { i++; continue; }
                    if (m is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
                        return Ok(BinaryPrimitives.ReadUInt16BigEndian(d[(i + 7)..]), BinaryPrimitives.ReadUInt16BigEndian(d[(i + 5)..]));
                    if (m is 0x01 or (>= 0xD0 and <= 0xD9)) { i += 2; continue; }
                    i += 2 + BinaryPrimitives.ReadUInt16BigEndian(d[(i + 2)..]);
                }
                return null;
            case ".webp" when d.Length >= 30:
                var kind = d[12..];
                if (kind.StartsWith("VP8X"u8)) return Ok(1u + (uint)(d[24] | d[25] << 8 | d[26] << 16), 1u + (uint)(d[27] | d[28] << 8 | d[29] << 16));
                if (kind.StartsWith("VP8L"u8)) { var b = BinaryPrimitives.ReadUInt32LittleEndian(d[21..]); return Ok((b & 0x3FFF) + 1, (b >> 14 & 0x3FFF) + 1); }
                if (kind.StartsWith("VP8 "u8)) return Ok((uint)BinaryPrimitives.ReadUInt16LittleEndian(d[26..]) & 0x3FFF, (uint)BinaryPrimitives.ReadUInt16LittleEndian(d[28..]) & 0x3FFF);
                return null;
            default: return null;
        }
        // Barra imagens que ocupariam memória demais ao serem abertas.
        static (int, int)? Ok(uint w, uint h) => w is 0 or > MaxSide || h is 0 or > MaxSide || (long)w * h > MaxPixels ? null : ((int)w, (int)h);
    }
}
