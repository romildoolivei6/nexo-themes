using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;

namespace NexoThemes.UI.ViewModels;

public sealed record ChangedItem(string Kind, string Key, string Label, string KindLabel, string Detail);
public sealed record HistoryItem(OperationInfo Operation, string StatusLabel, bool CanUndo)
{
    public string Title => Operation.Title;
    public string When => Operation.At.ToString("g");
}

public sealed class RestoreViewModel : PageViewModel
{
    readonly MainViewModel _main;
    IReadOnlyList<ChangedItem> _items = [];
    IReadOnlyList<HistoryItem> _history = [];

    public RestoreViewModel(MainViewModel main)
    {
        _main = main;
        var e = main.Services.Engine;
        Back = new(() => main.Go("inicio"));
        RestoreAll = new(async () =>
        {
            if (!main.Services.Dialogs.Confirm(Loc.T("Restaurar tudo"), Loc.T("{0} itens voltam ao que eram antes do Nexo Themes. Seus temas e ícones salvos continuam na biblioteca.", Items.Count), Loc.T("Restaurar tudo"))) return;
            await main.RunAsync(Loc.T("Restaurando"), p => e.RestoreAllAsync(false, p), Loc.T("O Windows voltou ao estado original."), undo: false);
        }, () => Items.Count > 0);
        UndoLast = new(() => main.RunAsync(Loc.T("Desfazendo"), _ => e.UndoLastAsync(), Loc.T("Última alteração desfeita."), undo: false), () => History.Any(h => h.CanUndo));
        RestoreItem = Command.Of<ChangedItem>(i => main.RunAsync(Loc.T("Restaurando"), _ => e.RestoreItemAsync(i.Kind, i.Key), Loc.T("{0} voltou ao original.", i.Label), undo: false));
        Undo = Command.Of<HistoryItem>(h => main.RunAsync(Loc.T("Desfazendo"), _ => e.UndoAsync(h.Operation.Id), Loc.T("Alteração desfeita."), undo: false), h => h.CanUndo);
    }

    public override string Title => Loc.T("Restauração");
    public IReadOnlyList<ChangedItem> Items { get => _items; private set { Set(ref _items, value); Raise(nameof(IsClean)); Raise(nameof(Summary)); } }
    public IReadOnlyList<HistoryItem> History { get => _history; private set { Set(ref _history, value); Raise(nameof(NoHistory)); } }
    public bool NoHistory => History.Count == 0;
    public bool IsClean => Items.Count == 0;
    public string Summary => Items.Count switch { 0 => Loc.T("O Windows está no estado original."), 1 => Loc.T("1 item personalizado."), var n => Loc.T("{0} itens personalizados.", n) };
    public Command Back { get; }
    public Command RestoreAll { get; }
    public Command UndoLast { get; }
    public Command RestoreItem { get; }
    public Command Undo { get; }

    public static string KindLabel(string kind) => Loc.T(kind switch
    {
        ChangeKinds.Folder => "Ícone de pasta", ChangeKinds.AllFolders => "Ícone padrão de pasta", ChangeKinds.Drive => "Ícone de unidade", ChangeKinds.DriveAllUsers => "Ícone de unidade (todos os usuários)",
        ChangeKinds.System => "Ícone do sistema", ChangeKinds.Shortcut => "Ícone de atalho", ChangeKinds.Wallpaper => "Papel de parede",
        ChangeKinds.Cursors => "Cursores", ChangeKinds.Appearance => "Cores do Windows", _ => "Outro",
    });

    static string StatusLabel(OperationStatus s) => Loc.T(s switch
    {
        OperationStatus.Applied => "Aplicada", OperationStatus.Partial => "Aplicada em parte", OperationStatus.Failed => "Não concluída",
        OperationStatus.Reverted => "Desfeita", _ => "Interrompida",
    });

    public override async Task ActivateAsync()
    {
        var j = _main.Services.Engine.Journal;
        (Items, History) = await Task.Run(() => (
            (IReadOnlyList<ChangedItem>)[.. j.Baselines().Select(b => new ChangedItem(b.Kind, b.Key, b.Label, KindLabel(b.Kind),
                b.Kind is ChangeKinds.Folder or ChangeKinds.Shortcut ? b.Key : Loc.T("Original guardado em {0}", b.At.ToString("g"))))],
            (IReadOnlyList<HistoryItem>)[.. j.Operations(60).Select(o => new HistoryItem(o, StatusLabel(o.Status), j.Changes(o.Id).Any(c => c.Status == ChangeStatus.Applied)))]));
        Command.Requery();
    }
}
