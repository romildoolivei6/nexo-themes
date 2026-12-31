using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;
using NexoThemes.UI.Services;

namespace NexoThemes.UI.ViewModels;

public sealed class IconEntry(LibraryIcon icon) : ObservableObject
{
    bool _favorite = icon.Favorite;
    public LibraryIcon Icon { get; } = icon;
    public string Name => Icon.Name;
    public string Tip => string.Join(" · ", new[] { Loc.T(Icon.Name), Loc.T(Icon.Style) }.Where(x => x.Length > 0));
    public string Path => Icon.Path;
    public bool Favorite { get => _favorite; set => Set(ref _favorite, value); }
}

/// <summary>Busca e filtros da biblioteca de ícones; usado na página Ícones e no seletor.</summary>
public sealed class IconBrowser : ObservableObject
{
    readonly AppServices _services;
    List<IconEntry> _all = [];
    string _search = "";
    Option<string> _category, _style, _color;
    bool _favorites, _loading;
    IconEntry? _selected;

    public IconBrowser(AppServices services, IconCategory? initial = null)
    {
        _services = services;
        Categories = [new("", Loc.T("Todas as categorias")), .. new[] { "Pastas", "Unidades", "Sistema", "Criados", "Importados" }.Select(c => new Option<string>(c, Loc.T(c)))];
        Styles = [new("", Loc.T("Todos os estilos")), .. ThemeEngine.Art.ArtStyles.All.Select(s => new Option<string>(s.Label, s.Label))];
        Colors = [new("", Loc.T("Todas as cores")), .. ColorFamilies.All.Select(c => new Option<string>(c, Loc.T(c)))];
        (_category, _style, _color) = (Categories[initial switch { IconCategory.Folder => 1, IconCategory.Drive => 2, IconCategory.System => 3, _ => 0 }], Styles[0], Colors[0]);
        ToggleFavorite = Command.Of<IconEntry>(e => { e.Favorite = !e.Favorite; services.Icons.SetFavorite(e.Icon.Id, e.Favorite); if (OnlyFavorites) Raise(nameof(Items)); });
        Import = new(ImportAsync);
    }

    public IReadOnlyList<Option<string>> Categories { get; }
    public IReadOnlyList<Option<string>> Styles { get; }
    public IReadOnlyList<Option<string>> Colors { get; }
    public Option<string> Category { get => _category; set { if (value is not null && Set(ref _category, value)) Raise(nameof(Items)); } }
    public Option<string> Style { get => _style; set { if (value is not null && Set(ref _style, value)) Raise(nameof(Items)); } }
    public Option<string> Color { get => _color; set { if (value is not null && Set(ref _color, value)) Raise(nameof(Items)); } }
    public string Search { get => _search; set { if (Set(ref _search, value)) Raise(nameof(Items)); } }
    public bool OnlyFavorites { get => _favorites; set { if (Set(ref _favorites, value)) Raise(nameof(Items)); } }
    public bool Loading { get => _loading; private set => Set(ref _loading, value); }
    public IconEntry? Selected { get => _selected; set { if (Set(ref _selected, value)) { Raise(nameof(HasSelection)); Command.Requery(); } } }
    public bool HasSelection => Selected is not null;
    public Command ToggleFavorite { get; }
    public Command Import { get; }

    public IReadOnlyList<IconEntry> Items => [.. _all.Where(e =>
        (Category.Value.Length == 0 || e.Icon.Category == Category.Value) && (Style.Value.Length == 0 || e.Icon.Style == Style.Value)
        && (Color.Value.Length == 0 || e.Icon.ColorFamily == Color.Value) && (!OnlyFavorites || e.Favorite)
        && (Search.Trim().Length == 0 || $"{e.Icon.Name} {e.Icon.Style} {Loc.T(e.Icon.Category)}".Contains(Search.Trim(), StringComparison.CurrentCultureIgnoreCase)))];

    public async Task LoadAsync()
    {
        if (Loading) return;
        Loading = true;
        try
        {
            var keep = Selected?.Icon.Id;
            _all = await Task.Run(() => _services.Icons.Imported().Concat(_services.Themes.BuiltInIcons(_services.Icons.Favorites())).Select(i => new IconEntry(i)).ToList());
            Raise(nameof(Items));
            Selected = _all.FirstOrDefault(e => e.Icon.Id == keep);
        }
        finally { Loading = false; }
    }

    async Task ImportAsync()
    {
        var files = _services.Dialogs.PickFiles(Loc.T("Importar ícones"), Loc.T("Ícones e imagens") + "|*.ico;*.png;*.svg", true);
        await ImportFilesAsync(files);
    }

    public async Task ImportFilesAsync(IReadOnlyList<string> files)
    {
        if (files.Count == 0) return;
        var last = "";
        Exception? error = null;
        await Task.Run(() =>
        {
            foreach (var f in files)
                try { last = _services.Icons.Import(f).Id; }
                catch (Exception e) when (e is NexoException or IOException or UnauthorizedAccessException) { error = e; }
        });
        if (last.Length > 0)
        {
            (Search, OnlyFavorites, Category, Style, Color) = ("", false, Categories[5], Styles[0], Colors[0]);
            await LoadAsync();
            Selected = _all.FirstOrDefault(e => e.Icon.Id == last);
        }
        if (error is not null) throw error;
    }
}

public sealed record SystemIconItem(string Key, string Value, string Label, object? Icon, bool Customized);
public sealed record ShortcutItem(ShortcutInfo Shortcut, object? Icon, bool Customized)
{
    public string Name => Shortcut.Name;
    public string? Note => Shortcut.Writable ? null : Loc.T("Compartilhado entre usuários; exige administrador e não é alterado.");
}

public sealed class IconsViewModel : PageViewModel
{
    readonly MainViewModel _main;
    int _tab;
    IReadOnlyList<SystemIconItem> _system = [];
    IReadOnlyList<ShortcutItem> _shortcuts = [];
    Option<string> _tileStyle;

    public IconsViewModel(MainViewModel main)
    {
        _main = main;
        var s = main.Services;
        Browser = new(s);
        TileStyles = [.. ThemeEngine.Art.ArtStyles.All.Select(x => new Option<string>(x.Id, x.Label))];
        _tileStyle = TileStyles[0];
        bool Selected() => Browser.Selected is not null;
        UseOnFolders = new(async () =>
        {
            var icon = Browser.Selected!.Path;
            var folders = s.Dialogs.PickFolders(Loc.T("Escolha as pastas"), true);
            if (folders.Count == 0) return;
            await main.RunAsync(Loc.T("Aplicando"), async p => await s.Engine.ApplyAsync(Loc.T("{0} pastas", folders.Count), await Task.Run(() => folders.Select(f => s.Planner.Folder(f, icon)).ToList()), null, p), Loc.T("Ícone aplicado."));
        }, Selected);
        UseOnAllFolders = new(() => main.RunAsync(Loc.T("Aplicando"), async p =>
        {
            var icon = Browser.Selected!.Path;
            return await s.Engine.ApplyAsync(Loc.T("Todas as pastas"), await Task.Run(() => new[] { s.Planner.AllFolders(icon) }), null, p);
        }, Loc.T("Ícone aplicado.")), Selected);
        Delete = new(async () =>
        {
            var e = Browser.Selected!;
            if (!s.Dialogs.Confirm(Loc.T("Excluir ícone"), Loc.T("Remover {0} da biblioteca? Itens que já usam este ícone não mudam.", e.Name), Loc.T("Excluir"), true)) return;
            s.Icons.Remove(e.Icon);
            await Browser.LoadAsync();
        }, () => Browser.Selected is { Icon.Imported: true });
        SaveAs = new(() =>
        {
            var e = Browser.Selected!;
            if (s.Dialogs.SaveFile(Loc.T("Salvar ícone"), Loc.T("Ícone") + "|*.ico", FileUtil.SafeName(e.Name) + ".ico") is { } target) File.Copy(e.Path, target, true);
        }, Selected);
        ChangeSystem = Command.Of<SystemIconItem>(async i =>
        {
            if (s.Dialogs.PickIcon(i.Label, IconCategory.System) is not { } icon) return;
            await main.RunAsync(Loc.T("Aplicando"), _ => s.Engine.ApplyAsync(i.Label, [s.Planner.SystemIcon(i.Key, new() { [i.Value] = icon }, i.Key.StartsWith("cloud:", StringComparison.Ordinal) ? i.Label : null)]), Loc.T("Ícone alterado: {0}.", i.Label));
        });
        RestoreSystem = Command.Of<SystemIconItem>(i => main.RunAsync(Loc.T("Restaurando"), _ => s.Engine.RestoreItemAsync(ChangeKinds.System, i.Key), Loc.T("Ícone original restaurado."), undo: false), i => i.Customized);
        ChangeShortcut = Command.Of<ShortcutItem>(async i =>
        {
            if (s.Dialogs.PickIcon(i.Name, IconCategory.Other) is not { } icon) return;
            await main.RunAsync(Loc.T("Aplicando"), _ => s.Engine.ApplyAsync(Loc.T("Atalho {0}", i.Name), [s.Planner.Shortcut(i.Shortcut, icon)]), Loc.T("Ícone alterado: {0}.", i.Name));
        }, i => i.Shortcut.Writable);
        RestoreShortcut = Command.Of<ShortcutItem>(i => main.RunAsync(Loc.T("Restaurando"), _ => s.Engine.RestoreItemAsync(ChangeKinds.Shortcut, i.Shortcut.Path), Loc.T("Ícone original restaurado."), undo: false), i => i.Customized);
        TileAll = new(() => main.RunAsync(Loc.T("Aplicando"), async p =>
        {
            var palette = s.Themes.Recipes.First(r => r.Id == TileStyle.Value).Palette;
            var plan = await Task.Run(() => s.Windows.DesktopShortcuts().Where(x => x.Writable).Select(x => s.Planner.ShortcutTile(x, TileStyle.Value, palette)).OfType<ChangeRequest>().ToList());
            return await s.Engine.ApplyAsync(Loc.T("Moldura {0} nos atalhos", TileStyle.Label), plan, null, p);
        }, Loc.T("Moldura aplicada aos atalhos.")), () => Shortcuts.Any(x => x.Shortcut.Writable));
    }

    public override string Title => Loc.T("Ícones");
    public IconBrowser Browser { get; }
    public int Tab { get => _tab; set { if (Set(ref _tab, value)) _ = ActivateAsync(); } }
    public IReadOnlyList<SystemIconItem> System { get => _system; private set => Set(ref _system, value); }
    public IReadOnlyList<ShortcutItem> Shortcuts { get => _shortcuts; private set { Set(ref _shortcuts, value); Raise(nameof(NoShortcuts)); } }
    public bool NoShortcuts => Shortcuts.Count == 0;
    public IReadOnlyList<Option<string>> TileStyles { get; }
    public Option<string> TileStyle { get => _tileStyle; set { if (value is not null) Set(ref _tileStyle, value); } }
    public Command UseOnFolders { get; }
    public Command UseOnAllFolders { get; }
    public Command Delete { get; }
    public Command SaveAs { get; }
    public Command ChangeSystem { get; }
    public Command RestoreSystem { get; }
    public Command ChangeShortcut { get; }
    public Command RestoreShortcut { get; }
    public Command TileAll { get; }

    public override async Task ActivateAsync()
    {
        var s = _main.Services;
        switch (Tab)
        {
            case 0: await Browser.LoadAsync(); break;
            case 1:
                System = await Task.Run(() => new (string, string, string?)[] { ("thispc", "", null), ("recycle", "empty", null), ("recycle", "full", null), ("network", "", null), ("userfiles", "", null) }
                    .Concat(new[] { "home", "gallery" }.Where(s.Windows.HasNavigationItem).Select(k => (k, "", (string?)null)))
                    .Concat(s.Windows.CloudItems().Select(c => (c.Key, "", (string?)c.Name))).Select(x =>
                {
                    var (key, value, name) = x;
                    // Várias mudanças podem ter tocado só um dos dois ícones da Lixeira; vale a mais recente de cada um.
                    var custom = s.Engine.Journal.Current(ChangeKinds.System, key);
                    string? file = null;
                    if (custom?.After is { } after)
                        file = Json.Read<WindowsIntegrationSnapshot>(after).Items.FirstOrDefault(i => i.Name == value && i.Exists)?.Data?.Split(',')[0];
                    object? icon = file is not null && File.Exists(file) ? file : value == "full" ? null : s.Windows.ShellIconPng(key, 96);
                    return new SystemIconItem(key, value, value switch { "empty" => Loc.T("Lixeira vazia"), "full" => Loc.T("Lixeira cheia"), _ => name ?? ThemeEngine.ThemePlanner.SystemLabel(key) }, icon, custom is not null);
                }).ToList());
                break;
            default:
                Shortcuts = await Task.Run(() => s.Windows.DesktopShortcuts().Select(x =>
                {
                    var change = s.Engine.Journal.Current(ChangeKinds.Shortcut, x.Path);
                    return new ShortcutItem(x, change is null ? s.Windows.ShellIconPng(x.Path, 64) : Json.Read<IconRequest>(change.Desired).Icon, change is not null);
                }).ToList());
                break;
        }
        Command.Requery();
    }

    // Leitura do estado gravado pelo provedor, sem depender do módulo do Windows.
    sealed record WindowsIntegrationSnapshot(List<WindowsIntegrationSnapshot.Entry> Items)
    {
        public sealed record Entry(string Key, string Name, bool Exists, string? Data);
    }
}
