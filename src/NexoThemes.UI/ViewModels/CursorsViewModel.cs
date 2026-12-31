using System.Collections.ObjectModel;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;
using NexoThemes.ThemeEngine;

namespace NexoThemes.UI.ViewModels;

public sealed record CursorSetItem(CursorSet Set)
{
    public string Name => Set.Name;
    public string? Arrow => Get("Arrow");
    public string? Hand => Get("Hand");
    public string? Wait => Get("Wait");
    public bool Imported => Set.Imported;
    string? Get(string role) => Set.Files.GetValueOrDefault(role);
}

public sealed class CursorRow(string role, string? path) : ObservableObject
{
    string? _path = path;
    public string Role { get; } = role;
    public string Label { get; } = CursorRoles.LabelOf(role);
    public string? Path { get => _path; set => Set(ref _path, value); }
}

public sealed class CursorsViewModel : PageViewModel
{
    readonly MainViewModel _main;
    IReadOnlyList<CursorSetItem> _sets = [];
    CursorSetItem? _selected;
    bool _creating;
    string _newName = "";

    public CursorsViewModel(MainViewModel main)
    {
        _main = main;
        var s = main.Services;
        Apply = new(() => main.RunAsync(Loc.T("Aplicando"), async _ => await s.Engine.ApplyAsync(Loc.T("Cursores {0}", Selected!.Name),
            [await Task.Run(() => s.Planner.Cursors(Selected.Set.Imported ? Selected.Name : "Nexo " + Selected.Name, Selected.Set.Files))]), Loc.T("Cursores {0} aplicados.", Selected!.Name)), () => Selected is not null);
        Restore = new(() => main.RunAsync(Loc.T("Restaurando"), _ => s.Engine.RestoreItemAsync(ChangeKinds.Cursors, "scheme"), Loc.T("Cursores originais restaurados."), undo: false),
            () => s.Engine.Journal.Baseline(ChangeKinds.Cursors, "scheme") is not null);
        New = new(() => AddFiles(s.Dialogs.PickFiles(Loc.T("Escolha os cursores"), Loc.T("Cursores") + "|*.cur;*.ani", true)));
        PickFile = Command.Of<CursorRow>(r => { if (s.Dialogs.PickFiles(r.Label, Loc.T("Cursores") + "|*.cur;*.ani", false) is [var f]) { CursorLibrary.Validate(f); r.Path = f; Command.Requery(); } });
        ClearFile = Command.Of<CursorRow>(r => { r.Path = null; Command.Requery(); }, r => r.Path is not null);
        SaveNew = new(async () =>
        {
            var set = await Task.Run(() => s.Cursors.Create(NewName, Draft.Where(d => d.Path is not null).ToDictionary(d => d.Role, d => d.Path!)));
            Creating = false;
            await ActivateAsync();
            Selected = Sets.FirstOrDefault(x => x.Set.Id == set.Id);
        }, () => Draft.Any(d => d.Path is not null) && NewName.Trim().Length > 0);
        CancelNew = new(() => Creating = false);
        Delete = new(async () =>
        {
            if (!s.Dialogs.Confirm(Loc.T("Excluir conjunto"), Loc.T("Excluir o conjunto {0}? Se ele estiver em uso, os cursores atuais não mudam.", Selected!.Name), Loc.T("Excluir"), true)) return;
            s.Cursors.Delete(Selected.Set);
            await ActivateAsync();
        }, () => Selected is { Imported: true });
    }

    public override string Title => Loc.T("Cursores");
    public IReadOnlyList<CursorSetItem> Sets { get => _sets; private set => Set(ref _sets, value); }
    public CursorSetItem? Selected { get => _selected; set { if (Set(ref _selected, value)) { Raise(nameof(Rows)); Command.Requery(); } } }
    public IReadOnlyList<CursorRow> Rows => Selected is null ? [] : [.. CursorRoles.All.Where(r => Selected.Set.Files.ContainsKey(r.Id)).Select(r => new CursorRow(r.Id, Selected.Set.Files[r.Id]))];
    public bool Creating { get => _creating; private set => Set(ref _creating, value); }
    public string NewName { get => _newName; set { if (Set(ref _newName, value)) Command.Requery(); } }
    public ObservableCollection<CursorRow> Draft { get; } = [];
    public Command Apply { get; }
    public Command Restore { get; }
    public Command New { get; }
    public Command PickFile { get; }
    public Command ClearFile { get; }
    public Command SaveNew { get; }
    public Command CancelNew { get; }
    public Command Delete { get; }

    public void AddFiles(IReadOnlyList<string> files)
    {
        if (files.Count == 0) return;
        foreach (var f in files) CursorLibrary.Validate(f);
        var guess = CursorLibrary.GuessRoles(files);
        // Um único arquivo sem nome reconhecível vira a seta principal.
        if (guess.Count == 0) guess["Arrow"] = files[0];
        Draft.Clear();
        foreach (var (id, _) in CursorRoles.All) Draft.Add(new(id, guess.GetValueOrDefault(id)));
        NewName = Path.GetFileName(Path.GetDirectoryName(files[0])) is { Length: > 0 } n ? n : Loc.T("Meus cursores");
        Creating = true;
        Command.Requery();
    }

    public override async Task ActivateAsync()
    {
        var keep = Selected?.Set.Id;
        Sets = await Task.Run(() => _main.Services.Cursors.User().Concat(_main.Services.Cursors.BuiltIn()).Select(x => new CursorSetItem(x)).ToList());
        Selected = Sets.FirstOrDefault(x => x.Set.Id == keep) ?? Sets.FirstOrDefault();
        Command.Requery();
    }
}
