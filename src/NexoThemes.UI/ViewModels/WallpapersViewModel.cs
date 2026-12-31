using System.Collections.ObjectModel;
using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;
using NexoThemes.ThemeEngine;

namespace NexoThemes.UI.ViewModels;

public sealed class WallpaperEntry(LibraryWallpaper w) : ObservableObject
{
    bool _favorite = w.Favorite, _checked;
    public LibraryWallpaper Item { get; } = w;
    public string Name => Item.Name;
    public string Path => Item.Path;
    public string Resolution => Item switch { { Width: >= 3800 } => "4K", { Width: >= 2500 } => "2K", { Width: >= 1900 } => "Full HD", _ => $"{Item.Width} × {Item.Height}" };
    public bool Favorite { get => _favorite; set => Set(ref _favorite, value); }
    public bool Checked { get => _checked; set { if (Set(ref _checked, value)) CheckedChanged?.Invoke(); } }
    public Action? CheckedChanged { get; set; }
}

public sealed class WallpapersViewModel : PageViewModel
{
    readonly MainViewModel _main;
    List<WallpaperEntry> _all = [];
    WallpaperEntry? _selected;
    Option<string> _collection;
    Option<WallpaperPosition> _position;
    Option<string?> _monitor;
    Option<int> _interval;
    bool _favorites, _slideshow, _shuffle;
    MonitorInfo? _shape;

    public WallpapersViewModel(MainViewModel main)
    {
        _main = main;
        var s = main.Services;
        Positions = [new(WallpaperPosition.Fill, Loc.T("Preencher")), new(WallpaperPosition.Fit, Loc.T("Ajustar")), new(WallpaperPosition.Stretch, Loc.T("Estender")),
            new(WallpaperPosition.Center, Loc.T("Centralizar")), new(WallpaperPosition.Tile, Loc.T("Lado a lado")), new(WallpaperPosition.Span, Loc.T("Ocupar todos os monitores"))];
        Intervals = [.. new[] { 1, 10, 30, 60, 360, 1440 }.Select(m => new Option<int>(m, m < 60 ? Loc.T("{0} min", m) : m == 1440 ? Loc.T("1 dia") : Loc.T("{0} h", m / 60)))];
        (_position, _interval) = (Positions[0], Intervals[2]);
        Collections.Add(_collection = new("", Loc.T("Todas as coleções")));
        Monitors.Add(_monitor = new(null, Loc.T("Todos os monitores")));
        Import = new(() => ImportFilesAsync(s.Dialogs.PickFiles(Loc.T("Importar imagens"), Loc.T("Imagens") + "|*.jpg;*.jpeg;*.png;*.bmp;*.webp", true)));
        Apply = new(ApplyAsync, () => Slideshow ? CheckedCount >= 2 : Selected is not null);
        Restore = new(() => main.RunAsync(Loc.T("Restaurando"), _ => s.Engine.RestoreItemAsync(ChangeKinds.Wallpaper, "desktop"), Loc.T("Papel de parede original restaurado."), undo: false),
            () => s.Engine.Journal.Baseline(ChangeKinds.Wallpaper, "desktop") is not null);
        ToggleFavorite = Command.Of<WallpaperEntry>(e => { e.Favorite = !e.Favorite; s.Wallpapers.SetFavorite(e.Item.Id, e.Favorite); if (OnlyFavorites) Raise(nameof(Items)); });
        Delete = new(async () =>
        {
            if (!s.Dialogs.Confirm(Loc.T("Excluir imagem"), Loc.T("Remover {0} da galeria?", Selected!.Name), Loc.T("Excluir"), true)) return;
            s.Wallpapers.Remove(Selected.Item);
            await ActivateAsync();
        }, () => Selected is { Item.Imported: true });
        MoveToCollection = new(async () =>
        {
            if (s.Dialogs.AskText(Loc.T("Mover para coleção"), Loc.T("Nome da coleção"), Selected!.Item.Collection) is not { Length: > 0 } name) return;
            s.Wallpapers.SetCollection(Selected.Item.Id, name);
            await ActivateAsync();
        }, () => Selected is not null);
    }

    public override string Title => Loc.T("Papéis de parede");
    public ObservableCollection<Option<string>> Collections { get; } = [];
    public ObservableCollection<Option<string?>> Monitors { get; } = [];
    public IReadOnlyList<Option<WallpaperPosition>> Positions { get; }
    public IReadOnlyList<Option<int>> Intervals { get; }
    public Option<string> Collection { get => _collection; set { if (value is not null && Set(ref _collection, value)) Raise(nameof(Items)); } }
    public Option<WallpaperPosition> Position { get => _position; set { if (value is not null && Set(ref _position, value)) Raise(nameof(PreviewPosition)); } }
    public WallpaperPosition PreviewPosition => Position.Value;
    public Option<string?> Monitor { get => _monitor; set { if (value is not null && Set(ref _monitor, value)) UpdateShape(); } }
    public Option<int> Interval { get => _interval; set { if (value is not null) Set(ref _interval, value); } }
    public bool OnlyFavorites { get => _favorites; set { if (Set(ref _favorites, value)) Raise(nameof(Items)); } }
    public bool Shuffle { get => _shuffle; set => Set(ref _shuffle, value); }
    public bool Slideshow { get => _slideshow; set { if (Set(ref _slideshow, value)) { Raise(nameof(Single)); Raise(nameof(ApplyLabel)); Command.Requery(); } } }
    public bool Single { get => !Slideshow; set => Slideshow = !value; }
    public WallpaperEntry? Selected { get => _selected; set { if (Set(ref _selected, value)) Command.Requery(); } }
    public int CheckedCount => _all.Count(e => e.Checked);
    public string ApplyLabel => !Slideshow ? Loc.T("Aplicar") : CheckedCount < 2 ? Loc.T("Marque duas ou mais imagens") : Loc.T("Iniciar com {0} imagens", CheckedCount);
    public bool HasMonitors => Monitors.Count > 2;
    /// <summary>Proporção do monitor escolhido, para a prévia ficar fiel.</summary>
    public double Aspect => _shape is { Height: > 0 } m ? (double)m.Width / m.Height : 16d / 9;
    public IReadOnlyList<WallpaperEntry> Items => [.. _all.Where(e => (Collection.Value.Length == 0 || e.Item.Collection == Collection.Value) && (!OnlyFavorites || e.Favorite))];
    public Command Import { get; }
    public Command Apply { get; }
    public Command Restore { get; }
    public Command ToggleFavorite { get; }
    public Command Delete { get; }
    public Command MoveToCollection { get; }

    IReadOnlyList<MonitorInfo> _monitorInfo = [];
    void UpdateShape() { _shape = _monitorInfo.FirstOrDefault(m => m.Id == Monitor.Value) ?? _monitorInfo.FirstOrDefault(); Raise(nameof(Aspect)); }

    public override async Task ActivateAsync()
    {
        var s = _main.Services;
        var (all, monitors) = await Task.Run(() => (s.Wallpapers.All(), s.Windows.Monitors()));
        var (keep, marked) = (Selected?.Item.Id, _all.Where(e => e.Checked).Select(e => e.Item.Id).ToHashSet());
        _all = [.. all.Select(w => new WallpaperEntry(w) { Checked = marked.Contains(w.Id), CheckedChanged = () => { Raise(nameof(ApplyLabel)); Command.Requery(); } })];
        var (collection, monitor) = (Collection.Value, Monitor.Value);
        while (Collections.Count > 1) Collections.RemoveAt(1);
        foreach (var c in all.Select(w => w.Collection).Distinct().Order(StringComparer.CurrentCultureIgnoreCase)) Collections.Add(new(c, Loc.T(c)));
        Collection = Collections.FirstOrDefault(c => c.Value == collection) ?? Collections[0];
        _monitorInfo = monitors;
        while (Monitors.Count > 1) Monitors.RemoveAt(1);
        foreach (var m in monitors) Monitors.Add(new(m.Id, $"{m.Label} ({m.Width} × {m.Height})"));
        Monitor = Monitors.FirstOrDefault(m => m.Value == monitor) ?? Monitors[0];
        UpdateShape();
        Raise(nameof(HasMonitors)); Raise(nameof(Items)); Raise(nameof(ApplyLabel));
        Selected = _all.FirstOrDefault(e => e.Item.Id == keep) ?? _all.FirstOrDefault();
        Command.Requery();
    }

    /// <summary>Usado pelo seletor e pelo arrastar e soltar.</summary>
    public async Task ImportFilesAsync(IReadOnlyList<string> files)
    {
        if (files.Count == 0) return;
        Exception? error = null;
        string? last = null;
        await _main.WorkAsync(Loc.T("Importando imagens"), () =>
        {
            foreach (var f in files)
                try { last = _main.Services.Wallpapers.Import(f, Collection.Value.Length > 0 && Collection.Value != WallpaperLibrary.DefaultCollection ? Collection.Value : null).Id; }
                catch (Exception e) when (e is NexoException or IOException or UnauthorizedAccessException) { error = e; }
            return 0;
        });
        await ActivateAsync();
        if (last is not null) Selected = _all.FirstOrDefault(e => e.Item.Id == last);
        if (error is not null) throw error;
    }

    async Task ApplyAsync()
    {
        var s = _main.Services;
        if (Slideshow)
        {
            var images = _all.Where(e => e.Checked).Select(e => e.Path).ToList();
            await _main.RunAsync(Loc.T("Aplicando"), async _ => await s.Engine.ApplyAsync(Loc.T("Apresentação de slides"),
                [await Task.Run(() => s.Planner.Slideshow(images, Position.Value, Interval.Value, Shuffle))]), Loc.T("Apresentação iniciada. Ela continua mesmo com o Nexo Themes fechado."));
            return;
        }
        var image = Selected!;
        await _main.RunAsync(Loc.T("Aplicando"), async _ => await s.Engine.ApplyAsync(Loc.T("Papel de parede {0}", image.Name),
            [await Task.Run(() => s.Planner.Wallpaper(image.Path, Position.Value, Monitor.Value))]), Loc.T("Papel de parede aplicado."));
    }
}
