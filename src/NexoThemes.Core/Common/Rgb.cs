using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NexoThemes.Core.Common;

/// <summary>Cor opaca de 24 bits com as operações usadas pelo motor de temas.</summary>
[JsonConverter(typeof(RgbJsonConverter))]
public readonly record struct Rgb(byte R, byte G, byte B)
{
    public static Rgb Parse(string text) =>
        TryParse(text, out var c) ? c : throw new FormatException($"Cor inválida: '{text}'.");

    public static bool TryParse(string? text, out Rgb color)
    {
        color = default;
        var s = (text ?? "").Trim().TrimStart('#');
        if (s.Length == 3) s = string.Concat(s.Select(c => new string(c, 2)));
        if (s.Length != 6 || !uint.TryParse(s, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var v)) return false;
        color = new Rgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
        return true;
    }

    public string ToHex() => $"#{R:X2}{G:X2}{B:X2}";
    public override string ToString() => ToHex();

    /// <summary>Mistura linear: 0 mantém esta cor, 1 devolve a outra.</summary>
    public Rgb Mix(Rgb other, double amount)
    {
        amount = Math.Clamp(amount, 0, 1);
        byte L(byte a, byte b) => (byte)Math.Round(a + (b - a) * amount);
        return new Rgb(L(R, other.R), L(G, other.G), L(B, other.B));
    }

    public Rgb Lighten(double amount) => Mix(new Rgb(255, 255, 255), amount);
    public Rgb Darken(double amount) => Mix(new Rgb(0, 0, 0), amount);

    /// <summary>Luminância relativa conforme a WCAG 2.</summary>
    public double Luminance
    {
        get
        {
            static double F(byte v)
            {
                var c = v / 255d;
                return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
            }
            return 0.2126 * F(R) + 0.7152 * F(G) + 0.0722 * F(B);
        }
    }

    public double ContrastWith(Rgb other)
    {
        double a = Luminance, b = other.Luminance;
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    public (double H, double S, double L) ToHsl()
    {
        double r = R / 255d, g = G / 255d, b = B / 255d;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), l = (max + min) / 2, d = max - min;
        if (d == 0) return (0, 0, l);
        var s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
        double h = max == r ? (g - b) / d + (g < b ? 6 : 0) : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
        return (h * 60, s, l);
    }

    public static Rgb FromHsl(double h, double s, double l)
    {
        h = ((h % 360) + 360) % 360; s = Math.Clamp(s, 0, 1); l = Math.Clamp(l, 0, 1);
        double c = (1 - Math.Abs(2 * l - 1)) * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = l - c / 2;
        var (r, g, b) = h switch
        {
            < 60 => (c, x, 0d), < 120 => (x, c, 0d), < 180 => (0d, c, x),
            < 240 => (0d, x, c), < 300 => (x, 0d, c), _ => (c, 0d, x),
        };
        static byte B(double v) => (byte)Math.Round(Math.Clamp(v, 0, 1) * 255);
        return new Rgb(B(r + m), B(g + m), B(b + m));
    }

    /// <summary>Formato 0xAABBGGRR usado pelo DWM e pelo Explorer no Registro.</summary>
    public uint ToAbgr(byte alpha = 0xFF) => (uint)(alpha << 24 | B << 16 | G << 8 | R);
    /// <summary>Formato 0xAARRGGBB usado em ColorizationColor.</summary>
    public uint ToArgb(byte alpha = 0xFF) => (uint)(alpha << 24 | R << 16 | G << 8 | B);
    public static Rgb FromAbgr(uint v) => new((byte)v, (byte)(v >> 8), (byte)(v >> 16));
}

public sealed class RgbJsonConverter : JsonConverter<Rgb>
{
    public override Rgb Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        Rgb.TryParse(reader.GetString(), out var c) ? c : throw new JsonException("Cor inválida.");
    public override void Write(Utf8JsonWriter writer, Rgb value, JsonSerializerOptions options) => writer.WriteStringValue(value.ToHex());
}
