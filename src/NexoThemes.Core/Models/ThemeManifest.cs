using NexoThemes.Core.Common;

namespace NexoThemes.Core.Models;

public enum WallpaperPosition { Center = 0, Tile = 1, Stretch = 2, Fit = 3, Fill = 4, Span = 5 }
public enum AppearanceMode { Light, Dark }

/// <summary>Conteúdo de <c>manifest.json</c>, o coração de um tema e do pacote .nexotheme.</summary>
public sealed class ThemeManifest
{
    public const int CurrentFormat = 1;

    public int FormatVersion { get; set; } = CurrentFormat;
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Author { get; set; } = "";
    public string Version { get; set; } = "1.0.0";
    /// <summary>Menor versão do Nexo Themes capaz de abrir o tema.</summary>
    public string MinAppVersion { get; set; } = "1.0.0";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public ThemeLicense License { get; set; } = new();
    public string? Cover { get; set; }
    public ThemePalette Palette { get; set; } = new();
    /// <summary>Estilo de desenho usado quando a cor das pastas é alterada.</summary>
    public string ArtStyle { get; set; } = "minimal";
    /// <summary>Posição de ícone (ver <see cref="IconSlots"/>) → caminho relativo do .ico.</summary>
    public Dictionary<string, string> Icons { get; set; } = [];
    /// <summary>Quando verdadeiro, os atalhos recebem uma moldura do tema atrás do ícone original.</summary>
    public bool ShortcutTiles { get; set; }
    public List<string> Wallpapers { get; set; } = [];
    public WallpaperPosition WallpaperPosition { get; set; } = WallpaperPosition.Fill;
    public int SlideshowMinutes { get; set; } = 30;
    public ThemeCursors? Cursors { get; set; }
    public AppearanceSettings? Appearance { get; set; }
    /// <summary>Inventário com SHA-256 de cada arquivo; obrigatório em pacotes exportados.</summary>
    public List<PackageFile>? Files { get; set; }

    public ThemeManifest Clone() => Json.Read<ThemeManifest>(Json.Write(this));
}

public sealed class ThemeLicense
{
    public string Name { get; set; } = "Uso pessoal";
    public string? Url { get; set; }
    public string? Notes { get; set; }
}

public sealed class ThemePalette
{
    public Rgb Primary { get; set; } = Rgb.Parse("#5B6472");
    public Rgb Secondary { get; set; } = Rgb.Parse("#39414D");
    public Rgb Accent { get; set; } = Rgb.Parse("#C8421A");
    public Rgb Background { get; set; } = Rgb.Parse("#15181D");
    public Rgb Surface { get; set; } = Rgb.Parse("#22262D");
}

public sealed class ThemeCursors
{
    public string Name { get; set; } = "";
    /// <summary>Papel do cursor (ver <see cref="CursorRoles"/>) → caminho relativo do .cur/.ani.</summary>
    public Dictionary<string, string> Files { get; set; } = [];
}

/// <summary>Preferências de aparência. Campo nulo significa "não alterar".</summary>
public sealed class AppearanceSettings
{
    public AppearanceMode? Apps { get; set; }
    public AppearanceMode? System { get; set; }
    public Rgb? Accent { get; set; }
    public bool? Transparency { get; set; }
    public bool? AccentOnTitleBars { get; set; }
    public bool? AccentOnTaskbar { get; set; }

    public bool IsEmpty => Apps is null && System is null && Accent is null && Transparency is null
        && AccentOnTitleBars is null && AccentOnTaskbar is null;
}

public sealed class PackageFile
{
    public string Path { get; set; } = "";
    public long Size { get; set; }
    public string Sha256 { get; set; } = "";
}

public enum ThemeOrigin { BuiltIn, User }

/// <summary>Tema disponível no aplicativo: o manifesto e a pasta onde estão seus arquivos.</summary>
public sealed class Theme
{
    public required ThemeManifest Manifest { get; init; }
    public required string Directory { get; init; }
    public required ThemeOrigin Origin { get; init; }

    public string Id => Manifest.Id;
    public string Name => Manifest.Name;
    public string Resolve(string relative) => Path.Combine(Directory, relative.Replace('/', Path.DirectorySeparatorChar));
    public string? CoverPath => Manifest.Cover is { Length: > 0 } c && File.Exists(Resolve(c)) ? Resolve(c) : null;
    public string? IconPath(string slot) => Manifest.Icons.TryGetValue(slot, out var p) && File.Exists(Resolve(p)) ? Resolve(p) : null;
    public IEnumerable<string> WallpaperPaths => Manifest.Wallpapers.Select(Resolve).Where(File.Exists);
}

[Flags]
public enum ThemeComponents
{
    None = 0, Folders = 1, Drives = 2, System = 4, Shortcuts = 8, Wallpaper = 16, Cursors = 32, Colors = 64,
    /// <summary>Ícone padrão de pasta do Windows, em todas as pastas do computador.</summary>
    AllFolders = 128,
    All = Folders | Drives | System | Shortcuts | Wallpaper | Cursors | Colors | AllFolders,
}
