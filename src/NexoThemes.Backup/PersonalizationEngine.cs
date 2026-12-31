using System.Runtime.InteropServices;
using NexoThemes.Core.Abstractions;
using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;

namespace NexoThemes.Backup;

/// <summary>
/// Único caminho pelo qual o Nexo Themes altera o Windows.
/// Ordem fixa para cada item: capturar → gravar no diário → aplicar → confirmar.
/// Se o processo cair no meio, o diário já tem o estado original.
/// </summary>
public sealed class PersonalizationEngine(IChangeJournal journal, IEnumerable<IChangeProvider> providers, ILog log)
{
    readonly Dictionary<string, IChangeProvider> _providers = providers.ToDictionary(p => p.Kind);
    readonly SemaphoreSlim _gate = new(1, 1);

    public IChangeJournal Journal => journal;

    /// <summary>Disparado depois de qualquer operação, para as telas se atualizarem.</summary>
    public event Action? Changed;

    public Task<OperationResult> ApplyAsync(string title, IReadOnlyList<ChangeRequest> requests, string? themeId = null,
        IProgress<BatchProgress>? progress = null, CancellationToken cancel = default) => RunAsync(() =>
    {
        if (requests.Count == 0) return new OperationResult(null, []);
        var op = journal.Begin(title, themeId);
        var results = new List<ItemResult>();
        try
        {
            foreach (var r in requests)
            {
                if (cancel.IsCancellationRequested) break;
                progress?.Report(new(results.Count, requests.Count, r.Label));
                results.Add(ApplyOne(op, r));
            }
        }
        finally
        {
            Notify(results.Where(i => i.Success).Select(i => (i.Kind, i.Key)));
            var ok = results.Count(i => i.Success);
            journal.Complete(op, ok == 0 ? OperationStatus.Failed : ok == requests.Count ? OperationStatus.Applied : OperationStatus.Partial);
        }
        progress?.Report(new(results.Count, requests.Count, ""));
        return new OperationResult(op, results);
    });

    ItemResult ApplyOne(long op, ChangeRequest r)
    {
        var provider = Provider(r.Kind);
        long? change = null;
        string? before = null;
        try
        {
            before = provider.Capture(r.Key);
            change = journal.AddPending(op, r, before);
            provider.Apply(r.Key, r.Desired);
            journal.MarkApplied(change.Value, provider.Capture(r.Key));
            return new(r.Kind, r.Key, r.Label, true, null);
        }
        catch (Exception e)
        {
            log.Error($"Falha ao aplicar {r.Kind} em {r.Key}", e);
            if (change is { } id)
            {
                // Desfaz o que tiver sido alterado pela metade antes de seguir com os demais itens.
                var undone = true;
                try { provider.Restore(r.Key, before!, null, force: true); }
                catch (Exception re) { undone = false; log.Error($"Falha ao desfazer {r.Kind} em {r.Key}", re); }
                if (undone) journal.MarkFailed(id, e.Message);
            }
            return new(r.Kind, r.Key, r.Label, false, Describe(e));
        }
    }

    /// <summary>Volta um item ao estado original, anterior ao primeiro uso do Nexo Themes.</summary>
    public Task<OperationResult> RestoreItemAsync(string kind, string key, bool force = false) =>
        RestoreBaselinesAsync(b => b.Kind == kind && b.Key.Equals(key, StringComparison.OrdinalIgnoreCase), force, null);

    /// <summary>Volta tudo que o Nexo Themes alterou ao estado original.</summary>
    public Task<OperationResult> RestoreAllAsync(bool force = false, IProgress<BatchProgress>? progress = null) =>
        RestoreBaselinesAsync(_ => true, force, progress);

    public Task<OperationResult> RestoreManyAsync(IReadOnlyCollection<(string Kind, string Key)> items, bool force) =>
        RestoreBaselinesAsync(b => items.Any(i => i.Kind == b.Kind && i.Key.Equals(b.Key, StringComparison.OrdinalIgnoreCase)), force, null);

    Task<OperationResult> RestoreBaselinesAsync(Func<BaselineRecord, bool> filter, bool force, IProgress<BatchProgress>? progress) => RunAsync(() =>
    {
        var items = journal.Baselines().Where(filter).ToList();
        var results = new List<ItemResult>();
        foreach (var b in items)
        {
            progress?.Report(new(results.Count, items.Count, b.Label));
            var current = journal.Current(b.Kind, b.Key);
            // Sem mudança confirmada, houve interrupção no meio da aplicação: o original vale sem comparação.
            results.Add(RestoreOne(b.Kind, b.Key, b.Label, b.Original, current?.After, force || current is null, () => journal.Forget(b.Kind, b.Key)));
        }
        Notify(results.Where(i => i.Success).Select(i => (i.Kind, i.Key)));
        progress?.Report(new(items.Count, items.Count, ""));
        return new OperationResult(null, results);
    });

    /// <summary>Desfaz uma operação, sem tocar em itens que receberam mudanças posteriores.</summary>
    public Task<OperationResult> UndoAsync(long operationId, bool force = false) => RunAsync(() => UndoCore(operationId, force));

    public OperationInfo? LastUndoable() =>
        journal.Operations(50).FirstOrDefault(o => o.Status is OperationStatus.Applied or OperationStatus.Partial
            && journal.Changes(o.Id).Any(c => c.Status == ChangeStatus.Applied));

    public Task<OperationResult> UndoLastAsync(bool force = false) => RunAsync(() =>
        LastUndoable() is { } op ? UndoCore(op.Id, force) : new OperationResult(null, []));

    OperationResult UndoCore(long operationId, bool force)
    {
        var results = new List<ItemResult>();
        foreach (var c in journal.Changes(operationId).Reverse())
        {
            if (c.Status is not (ChangeStatus.Applied or ChangeStatus.Pending)) continue;
            results.Add(RestoreOne(c.Kind, c.Key, c.Label, c.Before, c.After, force || c.Status == ChangeStatus.Pending, () => journal.MarkReverted(c.Id)));
        }
        Notify(results.Where(i => i.Success).Select(i => (i.Kind, i.Key)));
        var left = journal.Changes(operationId).Any(c => c.Status is ChangeStatus.Applied or ChangeStatus.Pending or ChangeStatus.Superseded);
        if (!left) journal.Complete(operationId, OperationStatus.Reverted);
        else if (results.Count > 0) journal.Complete(operationId, OperationStatus.Partial);
        return new OperationResult(operationId, results);
    }

    ItemResult RestoreOne(string kind, string key, string label, string original, string? applied, bool force, Action settled)
    {
        try
        {
            var outcome = Provider(kind).Restore(key, original, applied, force);
            // Um item mantido por ter mudado fora do aplicativo continua no histórico, para poder ser forçado depois.
            if (outcome != RestoreOutcome.KeptExternalChange) settled();
            return new(kind, key, label, outcome != RestoreOutcome.KeptExternalChange, outcome switch
            {
                RestoreOutcome.KeptExternalChange => Loc.T("Alterado fora do Nexo Themes; mantido como está."),
                RestoreOutcome.TargetMissing => Loc.T("O item não existe mais."),
                _ => null,
            }, outcome);
        }
        catch (Exception e)
        {
            log.Error($"Falha ao restaurar {kind} em {key}", e);
            return new(kind, key, label, false, Describe(e));
        }
    }

    /// <summary>Operações que não terminaram por queda de energia ou encerramento do processo.</summary>
    public IReadOnlyList<OperationInfo> Interrupted() => journal.Interrupted();

    public Task<OperationResult> RollbackInterruptedAsync() => RunAsync(() =>
        new OperationResult(null, [.. journal.Interrupted().SelectMany(o => UndoCore(o.Id, force: true).Items)]));

    /// <summary>Mantém o que já havia sido aplicado e desfaz apenas o item que ficou pela metade.</summary>
    public Task<OperationResult> KeepInterruptedAsync() => RunAsync(() =>
    {
        var results = new List<ItemResult>();
        foreach (var op in journal.Interrupted())
        {
            foreach (var c in journal.Changes(op.Id).Where(c => c.Status == ChangeStatus.Pending))
                results.Add(RestoreOne(c.Kind, c.Key, c.Label, c.Before, null, true, () => journal.MarkFailed(c.Id, "interrompida")));
            var any = journal.Changes(op.Id).Any(c => c.Status == ChangeStatus.Applied);
            journal.Complete(op.Id, any ? OperationStatus.Partial : OperationStatus.Failed);
        }
        return new OperationResult(null, results);
    });

    void Notify(IEnumerable<(string Kind, string Key)> items)
    {
        foreach (var g in items.GroupBy(i => i.Kind))
        {
            try { Provider(g.Key).NotifyShell([.. g.Select(i => i.Key)]); }
            catch (Exception e) { log.Error($"Falha ao avisar o Windows sobre {g.Key}", e); }
        }
    }

    IChangeProvider Provider(string kind) => _providers.TryGetValue(kind, out var p) ? p
        : throw new NexoException(Loc.T("Tipo de personalização desconhecido: {0}", kind));

    static string Describe(Exception e) => e switch
    {
        NexoException => e.Message,
        UnauthorizedAccessException => Loc.T("O Windows negou o acesso a este item."),
        DirectoryNotFoundException or FileNotFoundException => Loc.T("O item não foi encontrado."),
        IOException => Loc.T("O item está em uso ou inacessível."),
        _ => Loc.T("Não foi possível concluir ({0}).", e.GetType().Name),
    };

    /// <summary>
    /// Executa em uma thread STA própria: a interface continua livre e os objetos COM do Shell funcionam como esperam.
    /// </summary>
    async Task<OperationResult> RunAsync(Func<OperationResult> work)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var tcs = new TaskCompletionSource<OperationResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            var culture = Thread.CurrentThread.CurrentUICulture;
            var thread = new Thread(() =>
            {
                try { tcs.SetResult(work()); }
                catch (Exception e) { tcs.SetException(e); }
            }) { IsBackground = false, Name = "Nexo.Personalizacao", CurrentUICulture = culture };
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            var result = await tcs.Task.ConfigureAwait(false);
            Changed?.Invoke();
            return result;
        }
        finally { _gate.Release(); }
    }
}
