using System.Text;
using NexoThemes.Core.Models;
using static NexoThemes.ThemeEngine.Art.Svg;

namespace NexoThemes.ThemeEngine.Art;

/// <summary>
/// Desenha todos os ícones do aplicativo em SVG, a partir de um estilo e de uma paleta.
/// "small" simplifica o desenho para 16, 24 e 32 pixels: traço mais grosso, símbolo maior, sem textura.
/// </summary>
public static class IconArt
{
    static readonly Dictionary<string, string> FolderGlyphs = new()
    {
        ["folder.generic"] = "", ["folder.documents"] = "document", ["folder.downloads"] = "download", ["folder.pictures"] = "picture",
        ["folder.music"] = "music", ["folder.videos"] = "video", ["folder.desktop"] = "monitor", ["folder.projects"] = "code",
        ["folder.work"] = "briefcase", ["system.userfiles"] = "person",
    };

    public static string Slot(string slot, string style, ThemePalette palette, bool small)
    {
        if (FolderGlyphs.TryGetValue(slot, out var glyph)) return Folder(style, palette, glyph, small);
        var m = ArtStyles.Create(style, palette, small);
        var body = slot switch
        {
            "drive.system" => Disk(m, small, "home"),
            "drive.hdd" => Disk(m, small, null),
            "drive.network" => NetworkDisk(m, small),
            "drive.ssd" => Ssd(m, small),
            "drive.external" => External(m, small),
            "drive.usb" => Usb(m, small),
            "system.thispc" => Computer(m, small),
            "system.recycle.empty" => Bin(m, small, false),
            "system.recycle.full" => Bin(m, small, true),
            "system.network" => Network(m, small),
            "system.home" => Home(m, small),
            "system.gallery" => Gallery(m, small),
            "system.cloud" => Cloud(m, small),
            _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, null),
        };
        return Document(m.Defs, body);
    }

    public static string Folder(string style, ThemePalette palette, string glyph, bool small)
    {
        var m = ArtStyles.Create(style, palette, small);
        var sb = new StringBuilder();
        double r = m.Radius, rs = Math.Min(r, 14);
        var back = Poly(m.Corner, (20, 38, r), (98, 38, rs), (118, 60, rs), (236, 60, r), (236, 190, r), (20, 190, r));
        var front = m.Edge switch
        {
            Edge.Wave => $"M20 {N(110)}C50 82 84 82 128 100S206 118 236 92V{N(216 - r)}Q236 216 {N(236 - r)} 216H{N(20 + r)}Q20 216 20 {N(216 - r)}Z",
            Edge.Hills => $"M20 112C44 86 74 84 98 100C120 78 166 74 236 104V{N(216 - r)}Q236 216 {N(236 - r)} 216H{N(20 + r)}Q20 216 20 {N(216 - r)}Z",
            Edge.Slant => Poly(m.Corner, (20, 92, r), (148, 92, rs), (164, 80, rs), (236, 80, r), (236, 216, r), (20, 216, r)),
            _ => Poly(m.Corner, (20, 88, r), (236, 88, r), (236, 216, r), (20, 216, r)),
        };
        if (m.Glow is { } glow && !small)
            sb.Append(Path(back, "none", glow, 16, "stroke-opacity=\"0.14\"")).Append(Path(front, "none", glow, 16, "stroke-opacity=\"0.16\""));
        sb.Append(Path(back, m.Back, m.Stroke, m.StrokeWidth));
        if (m.Paper is { } paper) sb.Append(Path(Rect(m.Corner, 38, 72, 180, 90, 18), paper, null, 0, "fill-opacity=\"0.92\""));
        Surface(sb, m, front, small);
        if (m.Highlight is { } hl && !small)
            sb.Append(Path($"M{N(20 + r)} 90H{N(236 - r)}", "none", hl, 3, "stroke-opacity=\"0.55\""));
        sb.Append(Glyphs.Draw(glyph, 128, small ? 154 : 153, small ? 92 : 68, m.Glyph, m.GlyphCut));
        return Document(m.Defs, sb.ToString());
    }

    /// <summary>Moldura colocada atrás do ícone original de um atalho.</summary>
    public static string Tile(string style, ThemePalette palette, bool small)
    {
        var m = ArtStyles.Create(style, palette, small);
        var sb = new StringBuilder();
        var plate = Rect(m.Corner, 16, 16, 224, 224, Math.Max(m.Radius * 1.8, 22));
        Surface(sb, m, plate, small, plain: true);
        return Document(m.Defs + Linear("t", 0, 16, 0, 240, (0, palette.Primary.Lighten(0.12).ToHex(), 1), (1, palette.Primary.Darken(0.18).ToHex(), 1)),
            sb.ToString().Replace("url(#f)", "url(#t)"));
    }

    static int _clip;

    /// <summary>Superfície principal: preenchimento, textura recortada e contorno por cima.</summary>
    static void Surface(StringBuilder sb, Material m, string d, bool small, bool plain = false)
    {
        sb.Append(Path(d, m.Front));
        if (!plain && m.Texture?.Invoke(small) is { Length: > 0 } texture)
        {
            var id = "c" + (Interlocked.Increment(ref _clip) & 0xFFFF);
            sb.Append($"<clipPath id=\"{id}\"><path d=\"{d}\"/></clipPath><g clip-path=\"url(#{id})\">{texture}</g>");
        }
        if (m.Stroke is { } s && m.StrokeWidth > 0) sb.Append(Path(d, "none", s, m.StrokeWidth));
    }

    static void Glow(StringBuilder sb, Material m, string d, bool small)
    {
        if (m.Glow is { } g && !small) sb.Append(Path(d, "none", g, 16, "stroke-opacity=\"0.16\""));
    }

    static string Disk(Material m, bool small, string? glyph)
    {
        var sb = new StringBuilder();
        var top = Poly(m.Corner, (52, 66, 14), (204, 66, 14), (236, 138, 10), (20, 138, 10));
        var face = Rect(m.Corner, 20, 128, 216, 66, Math.Min(m.Radius, 20));
        Glow(sb, m, face, small);
        sb.Append(Path(top, m.Back, m.Stroke, m.StrokeWidth));
        Surface(sb, m, face, small);
        if (glyph is not null) sb.Append(Glyphs.Draw(glyph, 128, 100, small ? 58 : 46, m.Glyph, m.GlyphCut));
        sb.Append($"<circle cx=\"204\" cy=\"160\" r=\"{(small ? 13 : 8)}\" fill=\"{m.Glyph}\"/>");
        if (!small) sb.Append(Path("M46 160H128", "none", m.Glyph, 7, "stroke-opacity=\"0.55\""));
        return sb.ToString();
    }

    static string NetworkDisk(Material m, bool small)
    {
        var sb = new StringBuilder();
        var face = Rect(m.Corner, 20, 92, 216, 62, Math.Min(m.Radius, 18));
        sb.Append(Path("M128 154V206M36 206H220", "none", m.Glyph, small ? 18 : 10));
        sb.Append($"<circle cx=\"128\" cy=\"206\" r=\"{(small ? 22 : 16)}\" fill=\"{m.Glyph}\"/>");
        Glow(sb, m, face, small);
        sb.Append(Path(Poly(m.Corner, (54, 40, 12), (202, 40, 12), (236, 102, 10), (20, 102, 10)), m.Back, m.Stroke, m.StrokeWidth));
        Surface(sb, m, face, small);
        sb.Append($"<circle cx=\"204\" cy=\"122\" r=\"{(small ? 13 : 8)}\" fill=\"{m.Glyph}\"/>");
        if (!small) sb.Append(Path("M46 122H128", "none", m.Glyph, 7, "stroke-opacity=\"0.55\""));
        return sb.ToString();
    }

    static string Ssd(Material m, bool small)
    {
        var sb = new StringBuilder();
        sb.Append(Path(Rect(m.Corner, 84, 196, 88, 32, 6), m.Back, m.Stroke, m.StrokeWidth));
        if (!small) sb.Append(Path("M100 206v14M116 206v14M132 206v14M148 206v14", "none", m.Glyph, 5, "stroke-opacity=\"0.7\""));
        var body = Rect(m.Corner, 44, 28, 168, 180, m.Radius);
        Glow(sb, m, body, small);
        Surface(sb, m, body, small);
        sb.Append(Glyphs.Draw("bolt", 128, 116, small ? 110 : 88, m.Glyph, m.GlyphCut));
        return sb.ToString();
    }

    static string External(Material m, bool small)
    {
        var sb = new StringBuilder();
        sb.Append(Path("M128 200v14c0 18 24 22 40 14s30-6 40 4", "none", m.Glyph, small ? 18 : 11));
        var body = Rect(m.Corner, 56, 22, 144, 184, m.Radius);
        Glow(sb, m, body, small);
        Surface(sb, m, body, small);
        var label = Rect(m.Corner, 76, 44, 104, small ? 74 : 66, Math.Min(m.Radius, 12));
        sb.Append(Path(label, m.Back));
        if (!small) sb.Append(Path("M92 68h72M92 90h44", "none", m.Glyph, 7, "stroke-opacity=\"0.75\""));
        sb.Append($"<circle cx=\"128\" cy=\"160\" r=\"{(small ? 18 : 11)}\" fill=\"{m.Glyph}\"/>");
        return sb.ToString();
    }

    static string Usb(Material m, bool small)
    {
        var sb = new StringBuilder("<g transform=\"rotate(40 128 128)\">");
        sb.Append(Path(Rect(m.Corner, 96, 12, 64, 70, 6), m.Back, m.Stroke ?? m.Glyph, Math.Max(m.StrokeWidth, small ? 8 : 4)));
        sb.Append(Path("M112 32h10v16h-10ZM134 32h10v16h-10Z", m.Glyph));
        var body = Rect(m.Corner, 78, 74, 100, 164, Math.Max(m.Radius, 16));
        Glow(sb, m, body, small);
        Surface(sb, m, body, small);
        sb.Append(Path(Rect(m.Corner, 104, 112, 48, small ? 60 : 52, 12), m.Glyph));
        return sb.Append("</g>").ToString();
    }

    static string Computer(Material m, bool small)
    {
        var sb = new StringBuilder();
        sb.Append(Path(Poly(m.Corner, (106, 176, 0), (150, 176, 0), (158, 216, 4), (98, 216, 4)), m.Back, m.Stroke, m.StrokeWidth));
        sb.Append(Path(Rect(m.Corner, 70, 206, 116, small ? 22 : 16, 8), m.Back, m.Stroke, m.StrokeWidth));
        var screen = Rect(m.Corner, 18, 32, 220, 150, m.Radius);
        Glow(sb, m, screen, small);
        sb.Append(Path(screen, m.Back, m.Stroke, m.StrokeWidth));
        var inner = Rect(m.Corner, 34, 48, 188, 118, Math.Max(4, m.Radius - 10));
        sb.Append(Path(inner, m.Front));
        sb.Append(Path($"M58 138l34-34 24 22 46-50", "none", m.Glyph, small ? 18 : 11));
        sb.Append($"<circle cx=\"{(small ? 176 : 172)}\" cy=\"72\" r=\"{(small ? 16 : 11)}\" fill=\"{m.Glyph}\"/>");
        return sb.ToString();
    }

    static string Bin(Material m, bool small, bool full)
    {
        var sb = new StringBuilder();
        if (full)
        {
            sb.Append("<g transform=\"rotate(-13 100 70)\">").Append(Path(Rect(m.Corner, 66, 20, 66, 90, 6), "#F6F4EF", "#000", small ? 0 : 2, "stroke-opacity=\"0.18\"")).Append("</g>");
            sb.Append("<g transform=\"rotate(11 160 70)\">").Append(Path(Rect(m.Corner, 122, 10, 66, 100, 6), "#E4E1D8", "#000", small ? 0 : 2, "stroke-opacity=\"0.18\"")).Append("</g>");
        }
        var body = Poly(m.Corner, (46, 84, 4), (210, 84, 4), (194, 234, Math.Min(m.Radius, 22)), (62, 234, Math.Min(m.Radius, 22)));
        Glow(sb, m, body, small);
        Surface(sb, m, body, small);
        sb.Append(Path(small ? "M104 124l4 72M152 124l-4 72" : "M94 118l6 84M128 118v84M162 118l-6 84", "none", m.Glyph, small ? 16 : 9));
        if (!full) sb.Append(Path("M102 48c0-22 52-22 52 0", "none", m.Stroke ?? m.Back, Math.Max(10, m.StrokeWidth)));
        sb.Append(Path(Rect(m.Corner, 34, full ? 74 : 50, 188, 30, Math.Min(m.Radius, 13)), m.Back, m.Stroke, m.StrokeWidth));
        return sb.ToString();
    }

    static string Home(Material m, bool small)
    {
        var sb = new StringBuilder();
        var body = Poly(m.Corner, (128, 62, 0), (208, 126, 0), (208, 226, Math.Min(m.Radius, 18)), (48, 226, Math.Min(m.Radius, 18)), (48, 126, 0));
        Glow(sb, m, body, small);
        Surface(sb, m, body, small);
        sb.Append(Path(Rect(m.Corner, 104, 154, 48, 72, Math.Min(m.Radius, 10)), m.Glyph));
        // Telhado como traço largo, com contorno quando o estilo tem um.
        const string roof = "M26 130 128 38 230 130";
        if (m.Stroke is { } s && m.StrokeWidth > 0) sb.Append(Path(roof, "none", s, (small ? 34 : 28) + m.StrokeWidth * 2));
        sb.Append(Path(roof, "none", m.RoofColor, small ? 34 : 28));
        return sb.ToString();
    }

    static string Gallery(Material m, bool small)
    {
        var sb = new StringBuilder();
        var r = Math.Min(m.Radius, 22);
        sb.Append(Path(Rect(m.Corner, 62, 28, 174, 158, r), m.Back, m.Stroke, m.StrokeWidth));
        var front = Rect(m.Corner, 20, 66, 176, 162, r);
        Glow(sb, m, front, small);
        Surface(sb, m, front, small);
        sb.Append(Path("M42 198 86 138 114 172 136 148 174 198Z", m.Glyph));
        sb.Append($"<circle cx=\"142\" cy=\"110\" r=\"{(small ? 18 : 14)}\" fill=\"{m.Glyph}\"/>");
        return sb.ToString();
    }

    static string Cloud(Material m, bool small)
    {
        var sb = new StringBuilder();
        // Nos estilos de pixel e chanfro, a nuvem é feita de degraus e cortes retos.
        var back = m.Corner == Corner.Round ? "M150 60a50 50 0 0 1 48 38a42 42 0 0 1-6 84H110Z" : Poly(m.Corner, (108, 48, 16), (190, 48, 16), (190, 92, 0), (236, 92, 16), (236, 180, 16), (108, 180, 0));
        var front = m.Corner == Corner.Round ? "M68 212a48 48 0 0 1-6-95.600 62 62 0 0 1 119-9.400 53 53 0 0 1 7 105Z" : Poly(m.Corner, (62, 78, 16), (154, 78, 16), (154, 116, 0), (212, 116, 16), (212, 212, 16), (20, 212, 16), (20, 124, 16), (62, 124, 0));
        sb.Append(Path(back, m.Back, m.Stroke, m.StrokeWidth));
        Glow(sb, m, front, small);
        Surface(sb, m, front, small);
        sb.Append(Path("M128 192V146M108 164l20-20 20 20", "none", m.Glyph, small ? 18 : 12));
        return sb.ToString();
    }

    static string Network(Material m, bool small)
    {
        var sb = new StringBuilder();
        // Globo formado por um disco; nos estilos angulares, vira um octógono.
        var globe = m.Corner switch
        {
            Corner.Round => "M128 22a106 106 0 1 0 .1 0Z",
            Corner.Pixel => "M92 24H164V40H192V64H216V92H232V164H216V192H192V216H164V232H92V216H64V192H40V164H24V92H40V64H64V40H92Z",
            _ => Rect(m.Corner, 24, 24, 208, 208, 62),
        };
        Glow(sb, m, globe, small);
        Surface(sb, m, globe, small);
        sb.Append(Path("M128 34C78 84 78 172 128 222M128 34C178 84 178 172 128 222" + (small ? "M36 128H220" : "M42 92H214M42 164H214M128 34V222"), "none", m.Glyph, small ? 16 : 8));
        return sb.ToString();
    }
}
