using NexoThemes.Core.Common;
using NexoThemes.Core.Models;
using NexoThemes.IconManager;
using NexoThemes.ThemeEngine.Art;

namespace NexoThemes.ThemeEngine;

/// <summary>Cria ícones a partir de um estilo e de uma única cor escolhida pelo usuário.</summary>
public sealed class IconPainter(IconFactory factory)
{
    /// <summary>Deriva a paleta completa. Nos estilos escuros a cor vai para o traço; nos demais, para o corpo.</summary>
    public static ThemePalette PaletteFor(string style, Rgb color)
    {
        var (h, s, l) = color.ToHsl();
        ThemePalette P(Rgb primary, Rgb secondary, Rgb accent) => new() { Primary = primary, Secondary = secondary, Accent = accent, Background = color.Darken(0.85), Surface = color.Darken(0.75) };
        var contrast = color.Luminance > 0.35 ? color.Darken(0.62) : color.Lighten(0.78);
        return style switch
        {
            "cyber" => P(color.Mix(new(6, 9, 8), 0.93), color.Mix(new(2, 4, 3), 0.97), color),
            "neon" => P(color, Rgb.FromHsl(h + 250, Math.Max(0.3, s * 0.5), 0.12), Rgb.FromHsl(h + 150, 0.95, 0.6)),
            "aurora" => P(color, Rgb.FromHsl(h - 65, s, l * 0.95), Rgb.FromHsl(h + 40, s, Math.Min(0.72, l + 0.12))),
            "graphite" => P(new(69, 76, 87), new(122, 132, 146), color),
            "minimal" => P(color, color.Darken(0.13), contrast),
            "crystal" => P(color, Rgb.FromHsl(h + 45, s, Math.Min(0.85, l + 0.08)), contrast),
            "retro" => P(color, Rgb.FromHsl(h - 28, s, Math.Max(0.2, l - 0.14)), contrast),
            "pastel" => P(color, Rgb.FromHsl(h + 80, s * 0.7, Math.Min(0.86, l + 0.04)), contrast),
            _ => P(color, color.Darken(0.42), contrast),
        };
    }

    public byte[] Folder(string style, Rgb color, string glyph)
    {
        var p = PaletteFor(style, color);
        return factory.FromSvg(small => IconArt.Folder(style, p, glyph, small));
    }

    public byte[] Slot(string slot, string style, ThemePalette palette) => factory.FromSvg(small => IconArt.Slot(slot, style, palette, small));
}
