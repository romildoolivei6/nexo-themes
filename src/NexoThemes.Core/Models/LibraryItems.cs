using NexoThemes.Core.Common;

namespace NexoThemes.Core.Models;

/// <summary>Ícone da biblioteca, vindo dos temas incluídos ou importado pelo usuário.</summary>
public sealed record LibraryIcon(string Id, string Name, string Category, string Style, Rgb Color, string Path, bool Imported, bool Favorite)
{
    /// <summary>Família de cor usada no filtro.</summary>
    public string ColorFamily => ColorFamilies.Of(Color);
}

public static class ColorFamilies
{
    public static readonly string[] All = ["Neutro", "Vermelho", "Laranja", "Amarelo", "Verde", "Turquesa", "Azul", "Violeta", "Rosa"];
    public static string Of(Rgb c)
    {
        var (h, s, l) = c.ToHsl();
        if (s < 0.16 || l < 0.07 || l > 0.96) return "Neutro";
        return h switch
        {
            < 14 or >= 346 => "Vermelho", < 40 => "Laranja", < 66 => "Amarelo", < 158 => "Verde",
            < 194 => "Turquesa", < 248 => "Azul", < 292 => "Violeta", _ => "Rosa",
        };
    }
}

public sealed record LibraryWallpaper(string Id, string Name, string Collection, string Path, int Width, int Height, bool Imported, bool Favorite);

/// <summary>Conjunto de cursores disponível para aplicar.</summary>
public sealed record CursorSet(string Id, string Name, Dictionary<string, string> Files, bool Imported);
