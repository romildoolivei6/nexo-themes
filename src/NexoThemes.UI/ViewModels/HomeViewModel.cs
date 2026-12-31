using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;

namespace NexoThemes.UI.ViewModels;

public sealed class HomeViewModel : PageViewModel
{
    readonly MainViewModel _main;
    PreviewModel? _preview;
    IReadOnlyList<ThemeCard> _recommended = [];
    IReadOnlyList<OperationInfo> _recent = [];

    public HomeViewModel(MainViewModel main)
    {
        _main = main;
        OpenThemes = new(() => main.Go("temas"));
        OpenRestore = new(() => main.Show(main.Restore));
        UndoLast = new(() => main.RunAsync(Loc.T("Desfazendo"), _ => main.Services.Engine.UndoLastAsync(), Loc.T("Última alteração desfeita."), undo: false), () => CanUndo);
        OpenTheme = Command.Of<ThemeCard>(c => main.Themes.Open(c.Theme));
    }

    public override string Title => Loc.T("Início");
    public Command OpenThemes { get; }
    public Command OpenRestore { get; }
    public Command UndoLast { get; }
    public Command OpenTheme { get; }
    public PreviewModel? Preview { get => _preview; private set => Set(ref _preview, value); }
    public IReadOnlyList<ThemeCard> Recommended { get => _recommended; private set => Set(ref _recommended, value); }
    public IReadOnlyList<OperationInfo> Recent { get => _recent; private set { Set(ref _recent, value); Raise(nameof(HasRecent)); } }
    public bool HasRecent => Recent.Count > 0;
    public bool CanUndo { get; private set; }
    public string AppliedName { get; private set; } = "";
    public string AppliedHint { get; private set; } = "";
    public string WindowsName => _main.Services.Windows.Version.DisplayName;

    public override async Task ActivateAsync()
    {
        var s = _main.Services;
        var (preview, ops, items, undo) = await Task.Run(() => (PreviewModel.FromWindows(s), s.Engine.Journal.Operations(5), s.Engine.Journal.AllCurrent(), s.Engine.LastUndoable() is not null));
        Preview = preview;
        Recent = ops;
        CanUndo = undo;
        // O tema aplicado vale enquanto alguma alteração dele estiver em vigor.
        var themeOp = s.Engine.Journal.Operations(100).FirstOrDefault(o => o.ThemeId is not null && items.Any(i => i.OperationId == o.Id));
        var theme = s.Themes.Find(themeOp?.ThemeId);
        AppliedName = theme?.Name ?? (items.Count > 0 ? Loc.T("Personalizado") : Loc.T("Padrão do Windows"));
        AppliedHint = items.Count switch
        {
            0 => Loc.T("Nada foi alterado pelo Nexo Themes."),
            1 => Loc.T("1 item personalizado. O original está guardado."),
            var n => Loc.T("{0} itens personalizados. Os originais estão guardados.", n),
        };
        Raise(nameof(AppliedName)); Raise(nameof(AppliedHint)); Raise(nameof(CanUndo));
        Command.Requery();
        if (Recommended.Count == 0)
        {
            // Sugestões fixas por dia: variam sem depender de coleta de uso.
            var all = s.Themes.BuiltIn();
            var start = DateTime.Today.DayOfYear * 5 % all.Count;
            Recommended = [.. Enumerable.Range(0, 4).Select(i => all[(start + i * 3) % all.Count]).Distinct().Select(t => new ThemeCard(t, false))];
        }
    }
}
