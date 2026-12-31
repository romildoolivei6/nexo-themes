using NexoThemes.Core.Common;
using NexoThemes.Core.Models;
using static NexoThemes.ThemeEngine.Art.Svg;

namespace NexoThemes.ThemeEngine.Art;

enum Edge { Straight, Wave, Hills, Slant }

/// <summary>"Material" de um estilo: como cada superfície é pintada e recortada.</summary>
sealed class Material
{
    public string Defs = "";
    public required string Front, Back, Glyph, GlyphCut;
    public string? Stroke;
    /// <summary>Cor do telhado do ícone Início; um traço não aceita bem o degradê da superfície de trás.</summary>
    public string RoofColor = "";
    public double StrokeWidth;
    public Corner Corner = Corner.Round;
    public double Radius = 18;
    public Edge Edge = Edge.Straight;
    /// <summary>Folha aparecendo entre a parte de trás e a da frente.</summary>
    public string? Paper;
    /// <summary>Desenho extra recortado pela superfície da frente; recebe o identificador do recorte.</summary>
    public Func<bool, string>? Texture;
    /// <summary>Linha de luz na borda superior da frente.</summary>
    public string? Highlight;
    /// <summary>Halo externo (contorno largo e translúcido) dos estilos luminosos.</summary>
    public string? Glow;
}

public sealed record ArtStyleInfo(string Id, string Label);

public static class ArtStyles
{
    public static readonly IReadOnlyList<ArtStyleInfo> All =
    [
        new("midnight", "Midnight"), new("carbon", "Carbon"), new("cyber", "Cyber"), new("aurora", "Aurora"),
        new("minimal", "Minimal"), new("ocean", "Ocean"), new("forest", "Forest"), new("crystal", "Crystal"),
        new("retro", "Retro"), new("neon", "Neon"), new("pastel", "Pastel"), new("graphite", "Graphite"),
    ];

    public static bool Exists(string id) => All.Any(s => s.Id == id);

    static (double, string, double) S(double at, Rgb c, double o = 1) => (at, c.ToHex(), o);

    /// <summary>Cor de símbolo legível sobre a superfície, preferindo a cor pedida.</summary>
    static Rgb Readable(Rgb wanted, Rgb surface)
    {
        if (wanted.ContrastWith(surface) >= 2.6) return wanted;
        for (var i = 1; i <= 10; i++)
        {
            Rgb l = wanted.Lighten(i / 10d), d = wanted.Darken(i / 10d);
            var best = l.ContrastWith(surface) > d.ContrastWith(surface) ? l : d;
            if (best.ContrastWith(surface) >= 2.6) return best;
        }
        return surface.Luminance > 0.4 ? new(20, 22, 26) : new(255, 255, 255);
    }

    internal static Material Create(string style, ThemePalette p, bool small)
    {
        var m = Build(style, p, small);
        // Nos estilos em que a parte de trás quase some no escuro, o telhado usa a cor de destaque.
        m.RoofColor = style is "midnight" or "cyber" or "neon" or "carbon" ? m.Glyph : p.Secondary.ToHex();
        return m;
    }

    static Material Build(string style, ThemePalette p, bool small)
    {
        Rgb front = p.Primary, back = p.Secondary, accent = Readable(p.Accent, p.Primary);
        string Hex(Rgb c) => c.ToHex();
        switch (style)
        {
            case "midnight":
                return new()
                {
                    Defs = Linear("f", 20, 84, 236, 220, S(0, front.Lighten(0.12)), S(0.55, front), S(1, front.Darken(0.35)))
                         + Linear("b", 0, 30, 0, 130, S(0, back.Lighten(0.10)), S(1, back.Darken(0.25))),
                    Front = "url(#f)", Back = "url(#b)", Glyph = Hex(accent), GlyphCut = Hex(front), Radius = 20,
                    Highlight = Hex(accent), Stroke = Hex(front.Lighten(0.20)), StrokeWidth = small ? 5 : 2,
                };
            case "carbon":
                return new()
                {
                    Defs = Linear("f", 0, 88, 0, 220, S(0, front.Lighten(0.30)), S(0.10, front), S(1, front.Darken(0.30)))
                         + Linear("b", 0, 30, 0, 120, S(0, back.Lighten(0.22)), S(1, back))
                         + $"<pattern id=\"w\" width=\"16\" height=\"16\" patternUnits=\"userSpaceOnUse\"><path d=\"M0 0h8v8H0ZM8 8h8v8H8Z\" fill=\"#000\" fill-opacity=\"0.22\"/><path d=\"M8 0h8v8H8ZM0 8h8v8H0Z\" fill=\"#fff\" fill-opacity=\"0.05\"/></pattern>",
                    Front = "url(#f)", Back = "url(#b)", Glyph = Hex(accent), GlyphCut = Hex(front), Radius = 8, Edge = Edge.Slant,
                    Texture = s => s ? "" : "<rect x=\"0\" y=\"0\" width=\"256\" height=\"256\" fill=\"url(#w)\"/>",
                    Stroke = Hex(front.Lighten(0.45)), StrokeWidth = small ? 4 : 2,
                };
            case "cyber":
                return new()
                {
                    Defs = Linear("f", 0, 88, 0, 220, S(0, front.Lighten(0.07)), S(1, front.Darken(0.35))),
                    Front = "url(#f)", Back = Hex(back), Glyph = Hex(accent), GlyphCut = Hex(front), Corner = Corner.Chamfer, Radius = 24,
                    Stroke = Hex(accent), StrokeWidth = small ? 12 : 5, Glow = Hex(accent),
                    Texture = s => s ? "" : $"<path d=\"M20 200h44l12-12h40M236 116h-34l-10 10v18\" fill=\"none\" stroke=\"{Hex(accent)}\" stroke-opacity=\"0.35\" stroke-width=\"3\"/><circle cx=\"120\" cy=\"188\" r=\"5\" fill=\"{Hex(accent)}\" fill-opacity=\"0.6\"/><circle cx=\"192\" cy=\"148\" r=\"5\" fill=\"{Hex(accent)}\" fill-opacity=\"0.6\"/>",
                };
            case "aurora":
                return new()
                {
                    Defs = Linear("f", 20, 220, 236, 84, S(0, accent), S(0.5, front), S(1, back))
                         + Linear("b", 20, 40, 236, 120, S(0, back.Darken(0.45)), S(1, front.Darken(0.55))),
                    Front = "url(#f)", Back = "url(#b)", Glyph = "#FFFFFF", GlyphCut = Hex(front), Radius = 26,
                    Highlight = "#FFFFFF",
                    Texture = s => s ? "" : "<path d=\"M10 180C70 120 120 210 180 150S250 130 260 120V230H10Z\" fill=\"#fff\" fill-opacity=\"0.13\"/>",
                };
            case "ocean":
                return new()
                {
                    Defs = Linear("f", 0, 88, 0, 220, S(0, front.Lighten(0.18)), S(1, front.Darken(0.22))),
                    Front = "url(#f)", Back = Hex(back), Glyph = Hex(accent), GlyphCut = Hex(front), Radius = 20, Edge = Edge.Wave,
                    Texture = s => s ? "" : "<path d=\"M10 192c30-16 48-16 78 0s48 16 78 0 48-16 90 0v40H10Z\" fill=\"#fff\" fill-opacity=\"0.14\"/>",
                };
            case "forest":
                return new()
                {
                    Defs = Linear("f", 0, 88, 0, 220, S(0, front.Lighten(0.08)), S(1, front.Darken(0.20))),
                    Front = "url(#f)", Back = Hex(back), Glyph = Hex(accent), GlyphCut = Hex(front), Radius = 16, Edge = Edge.Hills,
                    Texture = s => s ? "" : $"<path d=\"M10 176c50-34 90-20 124 2s70 20 122-14v70H10Z\" fill=\"{Hex(front.Darken(0.35))}\" fill-opacity=\"0.45\"/>",
                };
            case "crystal":
                return new()
                {
                    Defs = Linear("f", 20, 84, 236, 220, S(0, new(255, 255, 255), 0.80), S(0.45, front, 0.55), S(1, front, 0.78))
                         + Linear("b", 20, 36, 236, 120, S(0, back, 0.75), S(1, back.Lighten(0.3), 0.55)),
                    Front = "url(#f)", Back = "url(#b)", Glyph = Hex(Readable(p.Accent, front.Lighten(0.4))), GlyphCut = Hex(front.Lighten(0.6)), Radius = 22,
                    Stroke = "#FFFFFF", StrokeWidth = small ? 7 : 4,
                    Texture = s => s ? "" : "<path d=\"M10 80 120 80 40 230H10ZM150 80h26L96 230H70Z\" fill=\"#fff\" fill-opacity=\"0.22\"/>",
                };
            case "retro":
                return new()
                {
                    Front = Hex(front), Back = Hex(back), Glyph = Hex(Readable(p.Accent, front)), GlyphCut = Hex(front), Corner = Corner.Pixel, Radius = 16,
                    Stroke = Hex(Rgb.Parse("#2B2118")), StrokeWidth = small ? 14 : 9,
                    Texture = s => s ? "" : $"<path d=\"M20 96h216v10H20Z\" fill=\"#fff\" fill-opacity=\"0.55\"/><path d=\"M20 200h216v16H20Z\" fill=\"#000\" fill-opacity=\"0.16\"/>",
                };
            case "neon":
                return new()
                {
                    Defs = Linear("s", 20, 40, 236, 216, S(0, front), S(1, accent)) + Linear("f", 0, 88, 0, 220, S(0, back.Lighten(0.10)), S(1, back)),
                    Front = "url(#f)", Back = Hex(back.Darken(0.35)), Glyph = Hex(front), GlyphCut = Hex(back), Radius = 26,
                    Stroke = "url(#s)", StrokeWidth = small ? 14 : 8, Glow = Hex(front),
                };
            case "pastel":
                return new()
                {
                    Front = Hex(front), Back = Hex(back), Glyph = Hex(Readable(p.Accent, front)), GlyphCut = Hex(front), Radius = 34, Paper = "#FFFFFF",
                };
            case "graphite":
                return new()
                {
                    Defs = Linear("f", 0, 88, 0, 220, S(0, front.Lighten(0.10)), S(1, front.Darken(0.10))),
                    Front = "url(#f)", Back = Hex(back), Glyph = Hex(Readable(new(236, 239, 243), front)), GlyphCut = Hex(front), Radius = 10,
                    Texture = s => $"<rect x=\"0\" y=\"{(s ? 194 : 202)}\" width=\"256\" height=\"{(s ? 30 : 16)}\" fill=\"{Hex(p.Accent)}\"/>",
                };
            default: // minimal
                return new()
                {
                    Front = Hex(front), Back = Hex(back), Glyph = Hex(accent), GlyphCut = Hex(front), Radius = 14,
                    Stroke = Hex(front.Darken(0.22)), StrokeWidth = small ? 7 : 3,
                };
        }
    }
}
