using NexoThemes.Backup;
using NexoThemes.Core.Abstractions;
using NexoThemes.Core.Models;
using NexoThemes.Infrastructure.Data;

namespace NexoThemes.Tests;

/// <summary>Backup, desfazer, restauração e recuperação após interrupção.</summary>
public class EngineTests
{
    static ChangeRequest R(string key, string value, string kind = "mem") => new(kind, key, key, value);

    static (PersonalizationEngine, MemoryProvider, SqliteJournal, TempFolder) Make()
    {
        var t = new TempFolder();
        var j = new SqliteJournal(t["historico.db"]);
        var p = new MemoryProvider("mem");
        return (new PersonalizationEngine(j, [p], new NullLog()), p, j, t);
    }

    [Fact]
    public async Task Aplica_em_lote_e_restaura_tudo()
    {
        var (e, p, j, t) = Make(); using var _ = t; using var __ = j;
        p.Values["a"] = "original";
        var r = await e.ApplyAsync("Lote", [R("a", "1"), R("b", "2"), R("ç com espaço", "3")]);
        Assert.True(r.AllSucceeded);
        Assert.Equal(1, p.Notifications);
        await e.RestoreAllAsync();
        Assert.Equal("original", p.Values["a"]);
        Assert.Single(p.Values);
        Assert.Empty(j.Baselines());
    }

    [Fact]
    public async Task Original_sobrevive_a_varias_trocas()
    {
        var (e, p, j, t) = Make(); using var _ = t; using var __ = j;
        p.Values["a"] = "original";
        foreach (var v in new[] { "1", "2", "3" }) await e.ApplyAsync(v, [R("a", v)]);
        await e.RestoreItemAsync("mem", "A"); // caminhos do Windows não diferenciam maiúsculas
        Assert.Equal("original", p.Values["a"]);
    }

    [Fact]
    public async Task Desfazer_volta_um_passo_por_vez()
    {
        var (e, p, j, t) = Make(); using var _ = t; using var __ = j;
        p.Values["a"] = "0";
        await e.ApplyAsync("1", [R("a", "1")]);
        await e.ApplyAsync("2", [R("a", "2")]);
        await e.UndoLastAsync();
        Assert.Equal("1", p.Values["a"]);
        await e.UndoLastAsync();
        Assert.Equal("0", p.Values["a"]);
        Assert.Null(e.LastUndoable());
        Assert.Empty(j.Baselines());
    }

    [Fact]
    public async Task Desfazer_tema_antigo_nao_toca_em_mudancas_posteriores()
    {
        var (e, p, j, t) = Make(); using var _ = t; using var __ = j;
        p.Values["a"] = "0"; p.Values["b"] = "0";
        var theme = await e.ApplyAsync("Tema", [R("a", "tema"), R("b", "tema")], "carbon");
        await e.ApplyAsync("Pasta", [R("a", "escolha do usuário")]);
        await e.UndoAsync(theme.OperationId!.Value);
        Assert.Equal("escolha do usuário", p.Values["a"]);
        Assert.Equal("0", p.Values["b"]);
    }

    [Fact]
    public async Task Mudanca_feita_fora_do_aplicativo_e_mantida_ate_forcar()
    {
        var (e, p, j, t) = Make(); using var _ = t; using var __ = j;
        p.Values["a"] = "0";
        await e.ApplyAsync("1", [R("a", "1")]);
        p.Values["a"] = "mudado nas Configurações";
        var r = await e.RestoreAllAsync();
        Assert.Single(r.Kept);
        Assert.Equal("mudado nas Configurações", p.Values["a"]);
        await e.RestoreManyAsync([("mem", "a")], force: true);
        Assert.Equal("0", p.Values["a"]);
    }

    [Fact]
    public async Task Falha_em_um_item_desfaz_so_ele_e_segue_o_lote()
    {
        var (e, p, j, t) = Make(); using var _ = t; using var __ = j;
        p.Values["ruim"] = "original";
        p.FailOnApply.Add("ruim");
        var r = await e.ApplyAsync("Lote", [R("a", "1"), R("ruim", "x"), R("c", "3")]);
        Assert.Equal(2, r.Succeeded);
        Assert.Equal("original", p.Values["ruim"]);
        Assert.Equal(OperationStatus.Partial, j.Operations()[0].Status);
        Assert.DoesNotContain(j.Baselines(), b => b.Key == "ruim");
    }

    /// <summary>Reproduz a queda: o diário tem o estado anterior, a mudança aconteceu, mas nada foi confirmado.</summary>
    static void Crash(SqliteJournal j, MemoryProvider p)
    {
        var op = j.Begin("Tema Neon", "neon");
        j.MarkApplied(j.AddPending(op, R("a", "1"), p.Capture("a")), "1"); p.Values["a"] = "1";
        j.AddPending(op, R("b", "2"), p.Capture("b")); p.Values["b"] = "pela metade";
    }

    [Fact]
    public async Task Queda_no_meio_permite_desfazer_ao_reabrir()
    {
        using var t = new TempFolder();
        var p = new MemoryProvider("mem"); p.Values["a"] = "A"; p.Values["b"] = "B";
        using (var j = new SqliteJournal(t["h.db"])) Crash(j, p);
        using var again = new SqliteJournal(t["h.db"]);
        var e = new PersonalizationEngine(again, [p], new NullLog());
        Assert.Equal("Tema Neon", Assert.Single(e.Interrupted()).Title);
        await e.RollbackInterruptedAsync();
        Assert.Equal(("A", "B"), (p.Values["a"], p.Values["b"]));
        Assert.Empty(e.Interrupted());
    }

    [Fact]
    public async Task Queda_no_meio_permite_manter_o_que_terminou()
    {
        using var t = new TempFolder();
        var p = new MemoryProvider("mem"); p.Values["a"] = "A"; p.Values["b"] = "B";
        using var j = new SqliteJournal(t["h.db"]);
        Crash(j, p);
        var e = new PersonalizationEngine(j, [p], new NullLog());
        await e.KeepInterruptedAsync();
        Assert.Equal(("1", "B"), (p.Values["a"], p.Values["b"]));
        Assert.Empty(e.Interrupted());
        await e.RestoreAllAsync();
        Assert.Equal("A", p.Values["a"]);
    }

    [Fact]
    public async Task Restaurar_tudo_funciona_mesmo_com_operacao_interrompida()
    {
        using var t = new TempFolder();
        var p = new MemoryProvider("mem"); p.Values["a"] = "A"; p.Values["b"] = "B";
        using var j = new SqliteJournal(t["h.db"]);
        Crash(j, p);
        await new PersonalizationEngine(j, [p], new NullLog()).RestoreAllAsync();
        Assert.Equal(("A", "B"), (p.Values["a"], p.Values["b"]));
    }
}
