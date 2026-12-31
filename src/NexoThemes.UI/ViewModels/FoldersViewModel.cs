using System.Collections.ObjectModel;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;

namespace NexoThemes.UI.ViewModels;

public sealed class FolderItem(string path, string name, bool known) : ObservableObject
{
    bool _selected, _customized;
    object? _icon;
    public string Path { get; } = path;
    public string Name { get; } = name;
    public bool Known { get; } = known;
    public object? Icon { get => _icon; set => Set(ref _icon, value); }
    public bool Customized { get => _customized; set => Set(ref _customized, value); }
    public bool Selected { get => _selected; set { if (Set(ref _selected, value)) SelectionChanged?.Invoke(); } }
    public Action? SelectionChanged { get; set; }
}

public sealed class FoldersViewModel : PageViewModel
{
    readonly MainViewModel _main;

    public FoldersViewModel(MainViewModel main)
    {
        _main = main;
        Builder = new(main.Services);
        Add = new(() => AddFolders(main.Services.Dialogs.PickFolders(Loc.T("Escolha as pastas"), true)));
        Apply = new(ApplyAsync, () => SelectedCount > 0);
        Restore = new(RestoreAsync, () => Items.Any(i => i.Selected && i.Customized));
        RestoreOne = Command.Of<FolderItem>(i => main.RunAsync(Loc.T("Restaurando"), _ => main.Services.Engine.RestoreItemAsync(ChangeKinds.Folder, i.Path), Loc.T("Ícone original restaurado."), undo: false), i => i.Customized);
        Open = Command.Of<FolderItem>(i => main.Services.Dialogs.OpenFolder(i.Path));
        SelectAll = new(() => { var on = Items.Any(i => !i.Selected); foreach (var i in Items) i.Selected = on; });
        SaveToLibrary = new(async () => { await Task.Run(() => Builder.Build(true)); main.Say(Loc.T("Ícone salvo na biblioteca.")); }, () => Builder.IsDrawing);
    }

    public override string Title => Loc.T("Pastas");
    public IconBuilder Builder { get; }
    public ObservableCollection<FolderItem> Items { get; } = [];
    public int SelectedCount => Items.Count(i => i.Selected);
    public string ApplyLabel => SelectedCount switch { 0 => Loc.T("Selecione uma pasta"), 1 => Loc.T("Aplicar em 1 pasta"), var n => Loc.T("Aplicar em {0} pastas", n) };
    /// <summary>Ícone atual da primeira pasta selecionada, ou da primeira da lista, para o "antes e depois".</summary>
    public object? Before => (Items.FirstOrDefault(i => i.Selected) ?? Items.FirstOrDefault())?.Icon;
    public Command Add { get; }
    public Command Apply { get; }
    public Command Restore { get; }
    public Command RestoreOne { get; }
    public Command Open { get; }
    public Command SelectAll { get; }
    public Command SaveToLibrary { get; }

    void SelectionChanged() { Raise(nameof(SelectedCount)); Raise(nameof(ApplyLabel)); Raise(nameof(Before)); Command.Requery(); }

    FolderItem Insert(string path, string name, bool known)
    {
        var item = new FolderItem(path, name, known) { SelectionChanged = SelectionChanged };
        Items.Add(item);
        return item;
    }

    public override async Task ActivateAsync()
    {
        var s = _main.Services;
        var (known, changed) = await Task.Run(() => (s.Windows.KnownFolders(), s.Engine.Journal.AllCurrent().Where(c => c.Kind == ChangeKinds.Folder).ToList()));
        bool Has(string p) => Items.Any(i => i.Path.Equals(p, StringComparison.OrdinalIgnoreCase));
        foreach (var k in known) if (!Has(k.Path)) Insert(k.Path, k.Label, true);
        foreach (var c in changed) if (!Has(c.Key) && Directory.Exists(c.Key)) Insert(c.Key, c.Label, false);
        foreach (var i in Items) i.Customized = changed.Any(c => c.Key.Equals(i.Path, StringComparison.OrdinalIgnoreCase));
        await LoadIconsAsync([.. Items]);
        SelectionChanged();
    }

    async Task LoadIconsAsync(IReadOnlyList<FolderItem> items)
    {
        var s = _main.Services;
        foreach (var i in items)
        {
            // Quando já há ícone nosso, mostra o arquivo aplicado: o cache do Explorador pode demorar a acompanhar.
            i.Icon = await Task.Run<object?>(() => s.Engine.Journal.Current(ChangeKinds.Folder, i.Path) is { } c
                ? Core.Common.Json.Read<IconRequest>(c.Desired).Icon : s.Windows.ShellIconPng(i.Path, 64));
        }
    }

    /// <summary>Usado pelo seletor e pelo arrastar e soltar.</summary>
    public async void AddFolders(IEnumerable<string> paths)
    {
        try
        {
            var added = new List<FolderItem>();
            string? refused = null;
            foreach (var p in paths.Select(p => Path.TrimEndingDirectorySeparator(Path.GetFullPath(p))).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (_main.Services.Windows.FolderRestriction(p) is { } reason) { refused = $"{Path.GetFileName(p)}: {reason}"; continue; }
                var item = Items.FirstOrDefault(i => i.Path.Equals(p, StringComparison.OrdinalIgnoreCase)) ?? Insert(p, Path.GetFileName(p), false);
                item.Selected = true;
                added.Add(item);
            }
            if (refused is not null) _main.Notice = new(NoticeKind.Warning, refused);
            await LoadIconsAsync(added);
            Raise(nameof(Before));
        }
        catch (Exception e) { _main.Report(e); }
    }

    async Task ApplyAsync()
    {
        var s = _main.Services;
        var targets = Items.Where(i => i.Selected).ToList();
        await _main.RunAsync(Loc.T("Aplicando"), async progress =>
        {
            var plan = await Task.Run(() => { var icon = Builder.Build(false); return targets.Select(t => s.Planner.Folder(t.Path, icon, t.Name)).ToList(); });
            return await s.Engine.ApplyAsync(targets.Count == 1 ? Loc.T("Pasta {0}", targets[0].Name) : Loc.T("{0} pastas", targets.Count), plan, null, progress);
        }, targets.Count == 1 ? Loc.T("Ícone de {0} alterado.", targets[0].Name) : Loc.T("{0} pastas alteradas.", targets.Count));
    }

    async Task RestoreAsync()
    {
        var keys = Items.Where(i => i.Selected && i.Customized).Select(i => (ChangeKinds.Folder, i.Path)).ToList();
        await _main.RunAsync(Loc.T("Restaurando"), _ => _main.Services.Engine.RestoreManyAsync(keys, false), Loc.T("Ícones originais restaurados."), undo: false);
    }
}
