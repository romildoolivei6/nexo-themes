using System.Collections.ObjectModel;
using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;
using NexoThemes.ThemeEngine;
using NexoThemes.ThemeEngine.Art;

namespace NexoThemes.UI.ViewModels;

public sealed class SlotRow(IconSlot slot, string? path) : ObservableObject
{
    string? _path = path;
    public string Id { get; } = slot.Id;
    public IconCategory Category { get; } = slot.Category;
    public string Label { get; } = Loc.T(slot.Label);
    public string? Path { get => _path; set => Set(ref _path, value); }
    /// <summary>Escolhido à mão: não muda quando o estilo ou a cor geral mudam.</summary>
    public bool Pinned { get; set; }
}

public sealed class EditorViewModel : PageViewModel
{
    readonly MainViewModel _main;
    readonly Theme? _editing;
    string _name, _description, _author, _license;
    string? _cover;
    Option<string> _style;
    Rgb _color, _accent;
    bool _dark, _transparency, _useColors, _shortcutTiles, _drawing, _loaded, _completing;
    Option<string> _cursorSet;
    Option<WallpaperPosition> _position;
    int _minutes;
    int _version;
    PreviewModel? _current, _preview;

    public EditorViewModel(MainViewModel main, Theme? editing)
    {
        _main = main;
        _editing = editing;
        var s = main.Services;
        var m = editing?.Manifest;
        _name = m?.Name ?? "";
        _description = m?.Description ?? "";
        _author = m?.Author ?? Environment.UserName;
        _license = m?.License.Name ?? Loc.T("Uso pessoal");
        _cover = editing?.CoverPath;
        Styles = [.. ArtStyles.All.Select(x => new Option<string>(x.Id, x.Label))];
        _style = Styles.FirstOrDefault(x => x.Value == m?.ArtStyle) ?? Styles[5];
        _color = m is null ? Rgb.Parse("#1E9BD7") : m.ArtStyle is "cyber" or "graphite" ? m.Palette.Accent : m.Palette.Primary;
        var a = m?.Appearance;
        _useColors = m is null || a is { IsEmpty: false };
        _dark = a?.Apps != AppearanceMode.Light;
        _accent = a?.Accent ?? Rgb.Parse("#1E7FB0");
        _transparency = a?.Transparency ?? true;
        _shortcutTiles = m?.ShortcutTiles ?? true;
        _minutes = m?.SlideshowMinutes ?? 30;
        Positions = [new(WallpaperPosition.Fill, Loc.T("Preencher")), new(WallpaperPosition.Fit, Loc.T("Ajustar")), new(WallpaperPosition.Stretch, Loc.T("Estender")),
            new(WallpaperPosition.Center, Loc.T("Centralizar")), new(WallpaperPosition.Tile, Loc.T("Lado a lado"))];
        _position = Positions.FirstOrDefault(p => p.Value == m?.WallpaperPosition) ?? Positions[0];
        // Temas do 1.0 ganham os ícones que ainda não existiam, no mesmo estilo.
        var old = m is not null && Version.TryParse(m.MinAppVersion, out var min) && min < new Version(1, 1, 0);
        _completing = old;
        foreach (var slot in IconSlots.All) Slots.Add(new(slot, editing?.IconPath(slot.Id)) { Pinned = editing is not null && !(old && IconSlots.AddedIn11.Contains(slot.Id)) });
        foreach (var w in editing?.WallpaperPaths ?? []) Wallpapers.Add(w);
        CursorSets.Add(_cursorSet = new("", Loc.T("Não incluir")));
        if (m?.Cursors is { Files.Count: > 0 } c) { CursorSets.Add(new("atual", c.Name)); _cursorSet = CursorSets[1]; }

        Back = new(() => main.Go("meus-temas"));
        PickSlot = Command.Of<SlotRow>(r => { if (s.Dialogs.PickIcon(r.Label, r.Category) is { } p) { r.Path = p; r.Pinned = true; UpdatePreview(); } });
        ClearSlot = Command.Of<SlotRow>(r => { r.Path = null; r.Pinned = true; UpdatePreview(); });
        Redraw = new(async () => { foreach (var r in Slots) r.Pinned = false; await DrawAsync(); });
        AddWallpaper = new(() => AddWallpapers(s.Dialogs.PickFiles(Loc.T("Escolha as imagens"), Loc.T("Imagens") + "|*.jpg;*.jpeg;*.png;*.bmp;*.webp", true)));
        AddFromGallery = Command.Of<LibraryWallpaper>(w => { if (!Wallpapers.Contains(w.Path)) Wallpapers.Add(w.Path); UpdatePreview(); });
        RemoveWallpaper = Command.Of<string>(p => { Wallpapers.Remove(p); UpdatePreview(); });
        PickCover = new(async () => { if (s.Dialogs.PickFiles(Loc.T("Imagem de capa"), Loc.T("Imagens") + "|*.jpg;*.jpeg;*.png;*.bmp;*.webp", false) is [var f]) Cover = await Task.Run(() => s.Themes.CreateCover(f)); });
        PickColor = Command.Of<Rgb>(c2 => Color = c2);
        PickAccent = Command.Of<Rgb>(c2 => Accent = c2);
        Save = new(() => SaveAsync(editing?.Id), () => Name.Trim().Length > 0 && !Drawing);
        SaveAsNew = new(() => SaveAsync(null), () => IsEditing && Name.Trim().Length > 0 && !Drawing);
    }

    public override string Title => _editing is null ? Loc.T("Novo tema") : Loc.T("Editar tema");
    public bool IsEditing => _editing is not null;
    public IReadOnlyList<Option<string>> Styles { get; }
    public IReadOnlyList<Option<WallpaperPosition>> Positions { get; }
    public ObservableCollection<Option<string>> CursorSets { get; } = [];
    public ObservableCollection<SlotRow> Slots { get; } = [];
    public ObservableCollection<string> Wallpapers { get; } = [];
    public IReadOnlyList<LibraryWallpaper> Gallery { get; private set; } = [];
    public static IReadOnlyList<Rgb> Swatches => IconBuilder.Swatches;
    public static IReadOnlyList<Rgb> AccentSwatches => ColorsViewModel.Swatches;

    public string Name { get => _name; set { if (Set(ref _name, value)) Command.Requery(); } }
    public string Description { get => _description; set => Set(ref _description, value); }
    public string Author { get => _author; set => Set(ref _author, value); }
    public string License { get => _license; set => Set(ref _license, value); }
    public string? Cover { get => _cover; set => Set(ref _cover, value); }
    public Option<string> Style { get => _style; set { if (value is not null && Set(ref _style, value)) _ = DrawAsync(); } }
    public Rgb Color { get => _color; set { if (Set(ref _color, value)) { Raise(nameof(ColorHex)); _ = DrawAsync(); } } }
    public string ColorHex { get => _color.ToHex(); set { if (Rgb.TryParse(value, out var c)) Color = c; Raise(); } }
    public bool UseColors { get => _useColors; set { if (Set(ref _useColors, value)) UpdatePreview(); } }
    public bool Dark { get => _dark; set { if (Set(ref _dark, value)) { Raise(nameof(Light)); UpdatePreview(); } } }
    public bool Light { get => !Dark; set => Dark = !value; }
    public bool Transparency { get => _transparency; set { if (Set(ref _transparency, value)) UpdatePreview(); } }
    public Rgb Accent { get => _accent; set { if (Set(ref _accent, value)) { Raise(nameof(AccentHex)); UpdatePreview(); } } }
    public string AccentHex { get => _accent.ToHex(); set { if (Rgb.TryParse(value, out var c)) Accent = c; Raise(); } }
    public bool ShortcutTiles { get => _shortcutTiles; set => Set(ref _shortcutTiles, value); }
    public Option<string> CursorSet { get => _cursorSet; set { if (value is not null && Set(ref _cursorSet, value)) UpdatePreview(); } }
    public Option<WallpaperPosition> Position { get => _position; set { if (value is not null && Set(ref _position, value)) UpdatePreview(); } }
    public int Minutes { get => _minutes; set => Set(ref _minutes, Math.Clamp(value, 1, 1440)); }
    public bool Drawing { get => _drawing; private set { if (Set(ref _drawing, value)) Command.Requery(); } }
    public PreviewModel? Preview { get => _preview; private set => Set(ref _preview, value); }

    public Command Back { get; }
    public Command PickSlot { get; }
    public Command ClearSlot { get; }
    public Command Redraw { get; }
    public Command AddWallpaper { get; }
    public Command AddFromGallery { get; }
    public Command RemoveWallpaper { get; }
    public Command PickCover { get; }
    public Command PickColor { get; }
    public Command PickAccent { get; }
    public Command Save { get; }
    public Command SaveAsNew { get; }

    Dictionary<string, CursorSet> _cursorFiles = [];

    public override async Task ActivateAsync()
    {
        if (_loaded) return;
        _loaded = true;
        var s = _main.Services;
        var (current, gallery) = await Task.Run(() => (PreviewModel.FromWindows(s), s.Wallpapers.All()));
        _current = current;
        Gallery = gallery;
        Raise(nameof(Gallery));
        if (_editing is null || _completing) await DrawAsync();
        UpdatePreview();
        var sets = await Task.Run(() => s.Cursors.User().Concat(s.Cursors.BuiltIn()).ToList());
        _cursorFiles = sets.ToDictionary(x => x.Id);
        foreach (var x in sets) CursorSets.Add(new(x.Id, x.Name));
    }

    public void AddWallpapers(IReadOnlyList<string> files) => _ = Guard(async () =>
    {
        var added = await Task.Run(() => files.Select(f => _main.Services.Wallpapers.Import(f).Path).ToList());
        foreach (var p in added.Where(p => !Wallpapers.Contains(p))) Wallpapers.Add(p);
        UpdatePreview();
    });

    async Task Guard(Func<Task> work) { try { await work(); } catch (Exception e) { _main.Report(e); } }

    ThemePalette Palette => IconPainter.PaletteFor(Style.Value, Color);

    /// <summary>Redesenha os ícones não fixados com o estilo e a cor atuais.</summary>
    async Task DrawAsync() => await Guard(async () =>
    {
        var version = ++_version;
        Drawing = true;
        var (style, palette) = (Style.Value, Palette);
        var slots = Slots.Where(r => !r.Pinned).Select(r => r.Id).ToList();
        try
        {
            await Task.Delay(150); // junta mudanças rápidas de cor em um único desenho
            if (version != _version) return;
            var files = await Task.Run(() => slots.AsParallel().ToDictionary(id => id, id =>
            {
                var data = _main.Services.Painter.Slot(id, style, palette);
                var file = Path.Combine(_main.Services.Paths.Cache, "Editor", FileUtil.Sha256(data)[..20] + ".ico");
                if (!File.Exists(file)) FileUtil.WriteAtomic(file, data);
                return file;
            }));
            if (version != _version) return;
            foreach (var r in Slots) if (!r.Pinned && files.TryGetValue(r.Id, out var f)) r.Path = f;
            UpdatePreview();
        }
        finally { if (version == _version) Drawing = false; }
    });

    ThemeManifest Build()
    {
        var m = _editing?.Manifest.Clone() ?? new ThemeManifest();
        m.Name = Name.Trim();
        m.MinAppVersion = "1.1.0";
        m.Description = Description.Trim();
        m.Author = Author.Trim();
        m.License = new() { Name = License.Trim(), Url = m.License.Name == License.Trim() ? m.License.Url : null };
        m.Cover = Cover;
        m.ArtStyle = Style.Value;
        m.Palette = Palette;
        m.ShortcutTiles = ShortcutTiles;
        m.Icons = Slots.Where(r => r.Path is not null).ToDictionary(r => r.Id, r => r.Path!);
        m.Wallpapers = [.. Wallpapers];
        m.WallpaperPosition = Position.Value;
        m.SlideshowMinutes = Minutes;
        m.Cursors = CursorSet.Value switch
        {
            "" => null,
            "atual" => m.Cursors,
            var id => _cursorFiles.TryGetValue(id, out var set) ? new() { Name = set.Imported ? set.Name : "Nexo " + set.Name, Files = new(set.Files) } : null,
        };
        var mode = Dark ? AppearanceMode.Dark : AppearanceMode.Light;
        m.Appearance = UseColors ? new() { Apps = mode, System = mode, Accent = Accent, Transparency = Transparency, AccentOnTitleBars = m.Appearance?.AccentOnTitleBars, AccentOnTaskbar = m.Appearance?.AccentOnTaskbar } : null;
        return m;
    }

    void UpdatePreview()
    {
        if (_current is null) return;
        var draft = new Theme { Manifest = Build(), Directory = _editing?.Directory ?? _main.Services.Paths.Cache, Origin = ThemeOrigin.User };
        Preview = PreviewModel.FromTheme(draft, _current, ThemeComponents.All);
    }

    async Task SaveAsync(string? id)
    {
        var s = _main.Services;
        var m = Build();
        var saved = await _main.WorkAsync(Loc.T("Salvando"), () =>
        {
            // Sem capa escolhida, usa o primeiro papel de parede do tema.
            if (m.Cover is null && m.Wallpapers.FirstOrDefault() is { } w) m.Cover = s.Themes.CreateCover(new Theme { Manifest = m, Directory = _editing?.Directory ?? "", Origin = ThemeOrigin.User }.Resolve(w));
            return s.Themes.Save(m, _editing?.Directory ?? s.Paths.Cache, id);
        });
        _main.Go("meus-temas");
        _main.Themes.Open(saved);
        _main.Say(Loc.T("Tema {0} salvo.", saved.Name));
    }
}
