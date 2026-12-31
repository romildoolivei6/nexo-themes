using System.Collections.ObjectModel;
using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;
using NexoThemes.UI.Services;

namespace NexoThemes.UI.ViewModels;

public sealed record NavItem(string Id, string Label, string Icon, PageViewModel Page);

public enum NoticeKind { Info, Success, Warning, Error }

public sealed class Notice(NoticeKind kind, string text, string? details = null, string? actionLabel = null, Command? action = null)
{
    public NoticeKind Kind { get; } = kind;
    public string Text { get; } = text;
    public string? Details { get; } = details;
    public string? ActionLabel { get; } = actionLabel;
    public Command? Action { get; } = action;
}

/// <summary>Janela principal: navegação, progresso das operações e avisos.</summary>
public sealed class MainViewModel : ObservableObject
{
    public AppServices Services { get; }
    public ObservableCollection<NavItem> Items { get; } = [];
    public NavItem SettingsItem { get; }

    public HomeViewModel Home { get; }
    public ThemesViewModel Themes { get; }
    public MyThemesViewModel MyThemes { get; }
    public RestoreViewModel Restore { get; }

    NavItem? _selected;
    PageViewModel? _page;
    bool _busy;
    string _busyText = "";
    double _progress;
    Notice? _notice;
    OperationInfo? _interrupted;

    public MainViewModel(AppServices services)
    {
        Services = services;
        Command.OnError = Report;
        Home = new(this);
        Themes = new(this);
        MyThemes = new(this);
        Restore = new(this);
        Items.Add(new("inicio", Loc.T("Início"), "\uE80F", Home));
        Items.Add(new("temas", Loc.T("Temas"), "\uE790", Themes));
        Items.Add(new("pastas", Loc.T("Pastas"), "\uE8B7", new FoldersViewModel(this)));
        Items.Add(new("unidades", Loc.T("Discos e unidades"), "\uEDA2", new DrivesViewModel(this)));
        Items.Add(new("icones", Loc.T("Ícones"), "\uE8B9", new IconsViewModel(this)));
        Items.Add(new("papeis", Loc.T("Papéis de parede"), "\uE91B", new WallpapersViewModel(this)));
        Items.Add(new("cursores", Loc.T("Cursores"), "\uE8B0", new CursorsViewModel(this)));
        Items.Add(new("meus-temas", Loc.T("Meus temas"), "\uE728", MyThemes));
        SettingsItem = new("configuracoes", Loc.T("Configurações"), "\uE713", new SettingsViewModel(this));
        DismissNotice = new(() => Notice = null);
        KeepInterrupted = new(async () => { await RunAsync(Loc.T("Concluindo"), _ => Services.Engine.KeepInterruptedAsync(), Loc.T("As alterações concluídas foram mantidas."), undo: false); CheckInterrupted(); });
        RollbackInterrupted = new(async () => { await RunAsync(Loc.T("Desfazendo"), _ => Services.Engine.RollbackInterruptedAsync(), Loc.T("A aplicação interrompida foi desfeita."), undo: false); CheckInterrupted(); });
        CheckInterrupted();
    }

    public NavItem? Selected
    {
        get => _selected;
        set { if (value is not null && (Set(ref _selected, value) || _page != value.Page)) { Raise(nameof(IsSettings)); Show(value.Page); } }
    }
    public bool IsSettings { get => _selected == SettingsItem; set { if (value) Selected = SettingsItem; } }

    public PageViewModel? Page { get => _page; private set => Set(ref _page, value); }
    public bool Busy { get => _busy; private set => Set(ref _busy, value); }
    public string BusyText { get => _busyText; private set => Set(ref _busyText, value); }
    public double Progress { get => _progress; private set => Set(ref _progress, value); }
    public Notice? Notice { get => _notice; set => Set(ref _notice, value); }
    public OperationInfo? Interrupted { get => _interrupted; private set => Set(ref _interrupted, value); }
    public Command DismissNotice { get; }
    public Command KeepInterrupted { get; }
    public Command RollbackInterrupted { get; }

    void CheckInterrupted() => Interrupted = Services.Engine.Interrupted().FirstOrDefault();

    public void Go(string id) => Selected = id == SettingsItem.Id ? SettingsItem : Items.FirstOrDefault(i => i.Id == id) ?? Items[0];

    /// <summary>Marca o item do menu a que pertence uma página interna, sem navegar até ele.</summary>
    public void Highlight(string id)
    {
        if (Set(ref _selected, Items.FirstOrDefault(i => i.Id == id), nameof(Selected))) Raise(nameof(IsSettings));
    }

    public void ShowRestore()
    {
        Highlight("inicio");
        Show(Restore);
    }

    /// <summary>Abre uma página que não está no menu (detalhe de tema, editor, restauração).</summary>
    public async void Show(PageViewModel page)
    {
        Page = page;
        try { await page.ActivateAsync(); }
        catch (Exception e) { Report(e); }
    }

    public void Report(Exception e)
    {
        Services.Log.Error("Operação não concluída", e);
        Notice = new(NoticeKind.Error, e is NexoException ? e.Message : Loc.T("Algo não saiu como esperado. Os detalhes foram gravados no registro local."));
    }

    public void Say(string text, NoticeKind kind = NoticeKind.Success) => Notice = new(kind, text);

    /// <summary>Executa uma operação do motor mostrando progresso, e resume o resultado com opção de desfazer.</summary>
    public async Task<OperationResult?> RunAsync(string title, Func<IProgress<BatchProgress>, Task<OperationResult>> work, string success, bool undo = true)
    {
        if (Busy) return null;
        (Busy, BusyText, Progress, Notice) = (true, title, 0, null);
        try
        {
            var progress = new Progress<BatchProgress>(p =>
            {
                Progress = p.Total == 0 ? 0 : (double)p.Done / p.Total;
                if (p.Current.Length > 0) BusyText = $"{title}: {p.Current}";
            });
            var result = await work(progress);
            Summarize(result, success, undo);
            await OfferExplorerRestartAsync(result);
            return result;
        }
        catch (Exception e) { Report(e); return null; }
        finally { Busy = false; if (Page is { } p) await Refresh(p); }
    }

    /// <summary>O ícone padrão de pasta, Início, Galeria e nuvens só mudam na tela quando o Explorador é reaberto.</summary>
    async Task OfferExplorerRestartAsync(OperationResult r)
    {
        if (Services.RestartExplorer is not { } restart || !r.Items.Any(i => i.Success && NeedsRestart(i.Kind, i.Key))) return;
        // Reaplicar o que já estava em vigor não muda nada na tela.
        if (r.OperationId is { } op && !Services.Engine.Journal.Changes(op).Any(c => NeedsRestart(c.Kind, c.Key) && c.Before != c.After)) return;
        if (!Services.Dialogs.Confirm(Loc.T("Reabrir o Explorador?"),
            Loc.T("O novo ícone aparece em todas as pastas depois que o Explorador for reaberto. A barra de tarefas some por alguns segundos e as pastas abertas voltam em seguida. Se houver cópia de arquivos em andamento, espere terminar. Sem reabrir, a mudança aparece quando você reiniciar o computador."),
            Loc.T("Reabrir agora"))) return;
        BusyText = Loc.T("Reabrindo o Explorador");
        if (!await Task.Run(restart)) Notice = new(NoticeKind.Warning, Loc.T("O Explorador não reabriu sozinho. Pressione Ctrl+Shift+Esc, escolha Executar nova tarefa e digite explorer."));
    }

    static bool NeedsRestart(string kind, string key) =>
        kind == ChangeKinds.AllFolders || kind == ChangeKinds.System && (key is "home" or "gallery" || key.StartsWith("cloud:", StringComparison.Ordinal));

    async Task Refresh(PageViewModel p)
    {
        try { await p.ActivateAsync(); }
        catch (Exception e) { Report(e); }
    }

    void Summarize(OperationResult r, string success, bool undo)
    {
        var undoCommand = undo && r.OperationId is { } id && r.Succeeded > 0
            ? new Command(async () => { await RunAsync(Loc.T("Desfazendo"), _ => Services.Engine.UndoAsync(id), Loc.T("Alteração desfeita."), undo: false); }) : null;
        var kept = r.Kept.ToList();
        var failed = r.Failures.Where(f => f.Outcome != RestoreOutcome.KeptExternalChange).ToList();
        string Lines(IEnumerable<ItemResult> items) => string.Join(Environment.NewLine, items.Select(i => $"{i.Label}: {i.Message}").Distinct().Take(8));
        if (r.Items.Count == 0) Notice = new(NoticeKind.Info, Loc.T("Não havia nada para alterar."));
        else if (kept.Count > 0)
            Notice = new(NoticeKind.Warning, Loc.T("{0} itens foram mantidos porque mudaram fora do Nexo Themes.", kept.Count), Lines(kept.Concat(failed)), Loc.T("Restaurar mesmo assim"),
                new Command(async () => { await RunAsync(Loc.T("Restaurando"), _ => Services.Engine.RestoreManyAsync([.. kept.Select(k => (k.Kind, k.Key))], force: true), Loc.T("Itens restaurados."), undo: false); }));
        else if (failed.Count == r.Items.Count) Notice = new(NoticeKind.Error, Loc.T("Nada foi alterado."), Lines(failed));
        else if (failed.Count > 0) Notice = new(NoticeKind.Warning, Loc.T("{0} de {1} itens foram alterados.", r.Succeeded, r.Items.Count), Lines(failed), undoCommand is null ? null : Loc.T("Desfazer"), undoCommand);
        else Notice = new(NoticeKind.Success, success, null, undoCommand is null ? null : Loc.T("Desfazer"), undoCommand);
    }

    /// <summary>Tarefa demorada que não altera o Windows (importar, gerar ícones).</summary>
    public async Task<T> WorkAsync<T>(string title, Func<T> work)
    {
        (Busy, BusyText, Progress) = (true, title, 0);
        try { return await Task.Run(work); }
        finally { Busy = false; }
    }
}
