using NexoThemes.Core.Common;
using NexoThemes.Core.Models;

namespace NexoThemes.ThemeEngine.Art;

public sealed record ThemeRecipe(string Id, string Name, string Description, ThemePalette Palette, AppearanceMode Mode, Rgb Accent, bool Transparency = true);

/// <summary>Os doze temas incluídos. A arte é gerada pelo próprio projeto; os papéis de parede ficam em assets/wallpapers.</summary>
public static class BuiltInRecipes
{
    static ThemePalette P(string primary, string secondary, string accent, string background, string surface) => new()
    {
        Primary = Rgb.Parse(primary), Secondary = Rgb.Parse(secondary), Accent = Rgb.Parse(accent),
        Background = Rgb.Parse(background), Surface = Rgb.Parse(surface),
    };

    public static readonly IReadOnlyList<ThemeRecipe> All =
    [
        new("midnight", "Midnight", "Preto, grafite e azul profundo, com um fio de luz.", P("#1E3A73", "#0E1626", "#7FB2FF", "#070B14", "#131B2B"), AppearanceMode.Dark, Rgb.Parse("#2F62C4")),
        new("carbon", "Carbon", "Trama de fibra e metal escovado.", P("#4A4F57", "#2A2D32", "#D9DDE3", "#141517", "#232529"), AppearanceMode.Dark, Rgb.Parse("#6B737E")),
        new("cyber", "Cyber", "Preto com circuitos em verde neon.", P("#0C1410", "#050806", "#39FF88", "#030604", "#0B120E"), AppearanceMode.Dark, Rgb.Parse("#12A150")),
        new("aurora", "Aurora", "Faixas de azul, verde e violeta em movimento.", P("#2BA8A4", "#6C4BD8", "#4FE0A0", "#0B1030", "#161C44"), AppearanceMode.Dark, Rgb.Parse("#5B4BC4")),
        new("minimal", "Minimal", "Branco, cinza e nada além do necessário.", P("#F4F5F7", "#D3D7DD", "#4B5563", "#ECEEF1", "#FFFFFF"), AppearanceMode.Light, Rgb.Parse("#4B5563"), false),
        new("ocean", "Ocean", "Azul de mar aberto e turquesa.", P("#0E8FB3", "#0A4F78", "#E8FBFF", "#062B45", "#0B3B5C"), AppearanceMode.Dark, Rgb.Parse("#0A7EA4")),
        new("forest", "Forest", "Verdes de mata e tons de terra.", P("#4E7F45", "#6B4A2F", "#F3E9CF", "#16241A", "#22352A"), AppearanceMode.Dark, Rgb.Parse("#3F7A3A")),
        new("crystal", "Crystal", "Vidro claro, facetas e cores suaves.", P("#9FD3F2", "#C3B8F0", "#3F6FB5", "#DDE9F6", "#F3F8FD"), AppearanceMode.Light, Rgb.Parse("#4A7FC1")),
        new("retro", "Retro", "Contorno grosso e degraus de pixel, em creme e telha.", P("#F2C14E", "#C8553D", "#2A6F73", "#E9D8B4", "#FBF0D9"), AppearanceMode.Light, Rgb.Parse("#C8553D"), false),
        new("neon", "Neon", "Tubos de luz rosa e ciano sobre a noite.", P("#FF4FA3", "#1B0F33", "#2DE2FF", "#0C0619", "#1C1233"), AppearanceMode.Dark, Rgb.Parse("#D6247F")),
        new("pastel", "Pastel", "Tons macios e cantos bem redondos.", P("#FFD2C2", "#C9B8E8", "#9A5F86", "#FBF1EE", "#FFFFFF"), AppearanceMode.Light, Rgb.Parse("#B06A98")),
        new("graphite", "Graphite", "Sóbrio e corporativo, com um único detalhe em cor.", P("#454C57", "#7A8492", "#E08A2B", "#1D2127", "#2B3038"), AppearanceMode.Dark, Rgb.Parse("#B8691A"), false),
    ];
}
