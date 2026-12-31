using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;

namespace NexoThemes.UI.ViewModels;

public sealed class ThemeCard(Theme theme, bool favorite) : ObservableObject
{
    bool _favorite = favorite;
    public Theme Theme { get; } = theme;
    public string Name => Theme.Name;
    public string Description => Theme.Manifest.Description;
    public string? Cover => Theme.CoverPath ?? Theme.WallpaperPaths.FirstOrDefault();
    public object? Folder { get; init; } = theme.IconPath("folder.generic");
    public ThemePalette Palette => Theme.Manifest.Palette;
    public bool IsUser => Theme.Origin == ThemeOrigin.User;
    public bool Favorite { get => _favorite; set => Set(ref _favorite, value); }
}

public sealed class ThemesViewModel : PageViewModel
{
    readonly MainViewModel _main;
    List<ThemeCard> _all = [];
    string _search = "";
    bool _onlyFavorites;
    int _tab;

    public ThemesViewModel(MainViewModel main)
    {
        _main = main;
        Colors = new(main);
        OpenCommand = Command.Of<ThemeCard>(c => Open(c.Theme));
        Apply = Command.Of<ThemeCard>(c => ApplyAsync(c.Theme, ThemeComponents.All & ~ThemeComponents.Shortcuts, false));
        ToggleFavorite = Command.Of<ThemeCard>(c => { c.Favorite = !c.Favorite; main.Services.Themes.SetFavorite(c.Theme.Id, c.Favorite); if (OnlyFavorites) Raise(nameof(Cards)); });
    }

    public override string Title => Loc.T("Temas");
    public ColorsViewModel Colors { get; }
    public Command OpenCommand { get; }
    public Command Apply { get; }
    public Command ToggleFavorite { get; }
    public int Tab { get => _tab; set { if (Set(ref _tab, value) && value == 1) _ = Colors.LoadAsync(); } }
    public string Search { get => _search; set { if (Set(ref _search, value)) Raise(nameof(Cards)); } }
    public bool OnlyFavorites { get => _onlyFavorites; set { if (Set(ref _onlyFavorites, value)) Raise(nameof(Cards)); } }
    public IReadOnlyList<ThemeCard> Cards => [.. _all.Where(c => (!OnlyFavorites || c.Favorite)
        && (Search.Trim().Length == 0 || c.Name.Contains(Search.Trim(), StringComparison.CurrentCultureIgnoreCase) || c.Description.Contains(Search.Trim(), StringComparison.CurrentCultureIgnoreCase)))];

    public override async Task ActivateAsync()
    {
        var s = _main.Services;
        _all = await Task.Run(() =>
        {
            var fav = s.Themes.Favorites();
            return s.Themes.BuiltIn().Concat(s.Themes.User()).Select(t => new ThemeCard(t, fav.Contains(t.Id)) { Folder = FolderSample(t) }).ToList();
        });
        Raise(nameof(Cards));
        if (Tab == 1) await Colors.LoadAsync();
    }

    /// <summary>Amostra da pasta sem esperar a geração do conjunto completo de ícones.</summary>
    object? FolderSample(Theme t)
    {
        if (t.IconPath("folder.generic") is { } ready) return ready;
        if (t.Origin != ThemeOrigin.BuiltIn) return null;
        var r = _main.Services.Renderer;
        return r.EncodePng(r.RenderSvg(ThemeEngine.Art.IconArt.Slot("folder.generic", t.Manifest.ArtStyle, t.Manifest.Palette, false), 160));
    }

    public void Open(Theme theme)
    {
        _main.Highlight(theme.Origin == ThemeOrigin.User ? "meus-temas" : "temas");
        _main.Show(new ThemeDetailViewModel(_main, theme));
    }

    public async Task ApplyAsync(Theme theme, ThemeComponents components, bool includeCustomFolders)
    {
        var s = _main.Services;
        var result = await _main.RunAsync(Loc.T("Aplicando {0}", theme.Name), async progress =>
        {
            var plan = await Task.Run(() => s.Planner.Plan(s.Themes.Materialize(theme), components, includeCustomFolders, s.Settings.Current.DrivesForAllUsers));
            return await s.Engine.ApplyAsync(Loc.T("Tema {0}", theme.Name), plan, theme.Id, progress);
        }, Loc.T("Tema {0} aplicado.", theme.Name));
        if (result is { Succeeded: > 0 })
        {
            (s.Settings.Current.AppliedThemeId, s.Settings.Current.AppliedThemeName) = (theme.Id, theme.Name);
            s.Settings.Save();
        }
    }
}

public sealed class ComponentChoice(ThemeComponents component, string label, string hint, bool available, bool on, Action changed) : ObservableObject
{
    bool _on = on && available;
    public ThemeComponents Component { get; } = component;
    public string Label { get; } = label;
    public string Hint { get; } = hint;
    public bool Available { get; } = available;
    public bool IsOn { get => _on; set { if (Set(ref _on, value)) changed(); } }
}

/// <summary>Pré-visualização de um tema, com comparação e escolha do que aplicar.</summary>
public sealed class ThemeDetailViewModel : PageViewModel
{
    readonly MainViewModel _main;
    PreviewModel? _current, _proposed;
    IReadOnlyList<SlotRow> _icons = [];
    double _split = 0.5;
    bool _includeCustom;

    public ThemeDetailViewModel(MainViewModel main, Theme theme)
    {
        _main = main;
        Theme = theme;
        var m = theme.Manifest;
        bool Icons(string prefix) => m.Icons.Keys.Any(k => k.StartsWith(prefix, StringComparison.Ordinal));
        ComponentChoice C(ThemeComponents c, string label, string hint, bool available, bool on = true) => new(c, Loc.T(label), Loc.T(hint), available, on, UpdateProposed);
        Components =
        [
            C(ThemeComponents.Folders, "Ícones de pastas", "Documentos, Downloads, Imagens e as demais pastas do usuário", Icons("folder.")),
            C(ThemeComponents.AllFolders, "Todas as pastas do computador", "Pastas comuns em qualquer disco ou rede. O Windows pede permissão de administrador uma vez", m.Icons.ContainsKey("folder.generic")),
            C(ThemeComponents.Drives, "Ícones de unidades", "Discos, pendrives e unidades de rede conectados agora", Icons("drive.")),
            C(ThemeComponents.System, "Ícones do sistema", "Este Computador, Lixeira, Rede, Início, Galeria, OneDrive e Arquivos do usuário", Icons("system.")),
            C(ThemeComponents.Shortcuts, "Atalhos da área de trabalho", "Moldura do tema atrás do ícone original", m.ShortcutTiles, false),
            C(ThemeComponents.Wallpaper, "Papel de parede", "Em todos os monitores", m.Wallpapers.Count > 0),
            C(ThemeComponents.Cursors, "Cursores", "Conjunto completo do ponteiro do mouse", m.Cursors is { Files.Count: > 0 }),
            C(ThemeComponents.Colors, "Cores do Windows", "Tema claro ou escuro, destaque e transparência", m.Appearance is { IsEmpty: false }),
        ];
        Back = new(() => main.Go(theme.Origin == ThemeOrigin.User ? "meus-temas" : "temas"));
        Apply = new(() => main.Themes.ApplyAsync(theme, Selected, IncludeCustomFolders), () => Selected != ThemeComponents.None);
        Duplicate = new(async () =>
        {
            var copy = await main.WorkAsync(Loc.T("Duplicando"), () => main.Services.Themes.Duplicate(theme));
            main.Highlight("meus-temas");
            main.Show(new EditorViewModel(main, copy));
        });
    }

    public override string Title => Theme.Name;
    public Theme Theme { get; }
    public string Description => Theme.Manifest.Description;
    public string Credits => string.Join(" · ", new[] { Theme.Manifest.Author, Theme.Manifest.License.Name }.Where(x => !string.IsNullOrWhiteSpace(x)));
    public IReadOnlyList<ComponentChoice> Components { get; }
    public ThemeComponents Selected => Components.Where(c => c.IsOn).Aggregate(ThemeComponents.None, (a, c) => a | c.Component);
    public bool IncludeCustomFolders { get => _includeCustom; set => Set(ref _includeCustom, value); }
    public IReadOnlyList<SlotRow> Icons { get => _icons; private set => Set(ref _icons, value); }
    public PreviewModel? Current { get => _current; private set => Set(ref _current, value); }
    public PreviewModel? Proposed { get => _proposed; private set => Set(ref _proposed, value); }
    /// <summary>Posição da divisória entre "agora" (esquerda) e "depois" (direita), de 0 a 1.</summary>
    public double Split { get => _split; set => Set(ref _split, Math.Clamp(value, 0, 1)); }
    public Command Back { get; }
    public Command Apply { get; }
    public Command Duplicate { get; }

    public override async Task ActivateAsync()
    {
        var s = _main.Services;
        Current = await Task.Run(() => PreviewModel.FromWindows(s));
        UpdateProposed();
        await Task.Run(() => s.Themes.Materialize(Theme));
        Icons = [.. IconSlots.All.Where(i => Theme.IconPath(i.Id) is not null).Select(i => new SlotRow(i, Theme.IconPath(i.Id)))];
        UpdateProposed();
    }

    void UpdateProposed()
    {
        if (Current is { } c) Proposed = PreviewModel.FromTheme(Theme, c, Selected);
        Command.Requery();
    }
}

public sealed record ColorPreset(string Name, AppearanceMode Mode, Rgb Accent, bool Transparency);

/// <summary>Preferências de cor do Windows.</summary>
public sealed class ColorsViewModel : ObservableObject
{
    readonly MainViewModel _main;
    bool _appsDark, _systemDark, _transparency, _titleBars, _taskbar;
    Rgb _accent;
    AppearanceSettings _loaded = new();

    public ColorsViewModel(MainViewModel main)
    {
        _main = main;
        Presets = [.. main.Services.Themes.Recipes.Select(r => new ColorPreset(r.Name, r.Mode, r.Accent, r.Transparency))];
        UsePreset = Command.Of<ColorPreset>(p => { AppsDark = SystemDark = p.Mode == AppearanceMode.Dark; Accent = p.Accent; Transparency = p.Transparency; });
        PickAccent = Command.Of<Rgb>(c => Accent = c);
        Apply = new(() => main.RunAsync(Loc.T("Aplicando cores"), _ => main.Services.Engine.ApplyAsync(Loc.T("Cores do Windows"), [main.Services.Planner.Appearance(Wanted())]), Loc.T("Cores aplicadas.")), () => Changed);
        Restore = new(() => main.RunAsync(Loc.T("Restaurando"), _ => main.Services.Engine.RestoreItemAsync(ChangeKinds.Appearance, "colors"), Loc.T("Cores originais restauradas."), undo: false),
            () => main.Services.Engine.Journal.Baseline(ChangeKinds.Appearance, "colors") is not null);
    }

    public static IReadOnlyList<Rgb> Swatches { get; } =
        [.. "#0078D4 #0A7EA4 #0F8B8D #12A150 #3F7A3A #8A8D1C #B8691A #C8553D #C42B1C #D6247F #B06A98 #7A4FC4 #5B4BC4 #2F62C4 #4B5563 #6B737E".Split(' ').Select(Rgb.Parse)];
    public IReadOnlyList<ColorPreset> Presets { get; }
    public bool AppsDark { get => _appsDark; set { if (Set(ref _appsDark, value)) { Raise(nameof(AppsLight)); Dirty(); } } }
    public bool AppsLight { get => !AppsDark; set => AppsDark = !value; }
    public bool SystemDark { get => _systemDark; set { if (Set(ref _systemDark, value)) { Raise(nameof(SystemLight)); Dirty(); } } }
    public bool SystemLight { get => !SystemDark; set => SystemDark = !value; }
    public bool Transparency { get => _transparency; set { if (Set(ref _transparency, value)) Dirty(); } }
    public bool TitleBars { get => _titleBars; set { if (Set(ref _titleBars, value)) Dirty(); } }
    public bool Taskbar { get => _taskbar; set { if (Set(ref _taskbar, value)) Dirty(); } }
    public Rgb Accent { get => _accent; set { if (Set(ref _accent, value)) { Raise(nameof(AccentHex)); Dirty(); } } }
    public string AccentHex { get => _accent.ToHex(); set { if (Rgb.TryParse(value, out var c)) Accent = c; Raise(); } }
    public Command UsePreset { get; }
    public Command PickAccent { get; }
    public Command Apply { get; }
    public Command Restore { get; }

    /// <summary>Só os campos que o usuário mudou são enviados; os demais ficam nulos e intocados.</summary>
    AppearanceSettings Wanted() => new()
    {
        Apps = AppsDark != (_loaded.Apps == AppearanceMode.Dark) ? AppsDark ? AppearanceMode.Dark : AppearanceMode.Light : null,
        System = SystemDark != (_loaded.System == AppearanceMode.Dark) ? SystemDark ? AppearanceMode.Dark : AppearanceMode.Light : null,
        Accent = Accent != _loaded.Accent ? Accent : null,
        Transparency = Transparency != _loaded.Transparency ? Transparency : null,
        AccentOnTitleBars = TitleBars != _loaded.AccentOnTitleBars ? TitleBars : null,
        AccentOnTaskbar = Taskbar != _loaded.AccentOnTaskbar ? Taskbar : null,
    };
    bool Changed => !Wanted().IsEmpty;
    static void Dirty() => Command.Requery();

    public async Task LoadAsync()
    {
        _loaded = await Task.Run(_main.Services.Windows.CurrentAppearance);
        AppsDark = _loaded.Apps == AppearanceMode.Dark;
        SystemDark = _loaded.System == AppearanceMode.Dark;
        Transparency = _loaded.Transparency ?? true;
        TitleBars = _loaded.AccentOnTitleBars ?? false;
        Taskbar = _loaded.AccentOnTaskbar ?? false;
        Accent = _loaded.Accent ?? Rgb.Parse("#0078D4");
        Dirty();
    }
}
