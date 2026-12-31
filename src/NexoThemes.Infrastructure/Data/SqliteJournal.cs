using NexoThemes.Core.Abstractions;
using NexoThemes.Core.Models;

namespace NexoThemes.Infrastructure.Data;

/// <summary>Histórico de alterações em SQLite. Ver docs/ARQUITETURA.md, seção "Diário".</summary>
public sealed class SqliteJournal : IChangeJournal, IDisposable
{
    readonly SqliteDatabase _db;

    public SqliteJournal(string path)
    {
        _db = new SqliteDatabase(path);
        _db.Execute("""
            CREATE TABLE IF NOT EXISTS operacao(
              id INTEGER PRIMARY KEY AUTOINCREMENT, quando INTEGER NOT NULL, titulo TEXT NOT NULL,
              tema TEXT, estado INTEGER NOT NULL)
            """);
        _db.Execute("""
            CREATE TABLE IF NOT EXISTS mudanca(
              id INTEGER PRIMARY KEY AUTOINCREMENT, operacao INTEGER NOT NULL REFERENCES operacao(id),
              tipo TEXT NOT NULL, alvo TEXT NOT NULL COLLATE NOCASE, rotulo TEXT NOT NULL,
              antes TEXT NOT NULL, depois TEXT, desejado TEXT NOT NULL, estado INTEGER NOT NULL, erro TEXT)
            """);
        _db.Execute("""
            CREATE TABLE IF NOT EXISTS original(
              tipo TEXT NOT NULL, alvo TEXT NOT NULL COLLATE NOCASE, rotulo TEXT NOT NULL,
              estado TEXT NOT NULL, quando INTEGER NOT NULL, PRIMARY KEY(tipo, alvo))
            """);
        _db.Execute("CREATE INDEX IF NOT EXISTS ix_mudanca_alvo ON mudanca(tipo, alvo, estado)");
        _db.Execute("PRAGMA user_version=1");
    }

    static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    static DateTimeOffset Time(long ms) => DateTimeOffset.FromUnixTimeMilliseconds(ms).ToLocalTime();

    public long Begin(string title, string? themeId) =>
        _db.Insert("INSERT INTO operacao(quando,titulo,tema,estado) VALUES(?,?,?,?)", Now, title, themeId, OperationStatus.Running);

    public long AddPending(long operationId, ChangeRequest r, string before)
    {
        long id = 0;
        _db.Transaction(() =>
        {
            // O original só é gravado uma vez: é o estado de antes do primeiro contato com o Nexo Themes.
            _db.Execute("INSERT OR IGNORE INTO original(tipo,alvo,rotulo,estado,quando) VALUES(?,?,?,?,?)", r.Kind, r.Key, r.Label, before, Now);
            id = _db.Insert("INSERT INTO mudanca(operacao,tipo,alvo,rotulo,antes,desejado,estado) VALUES(?,?,?,?,?,?,?)",
                operationId, r.Kind, r.Key, r.Label, before, r.Desired, ChangeStatus.Pending);
        });
        return id;
    }

    public void MarkApplied(long changeId, string after) => _db.Transaction(() =>
    {
        _db.Execute("""
            UPDATE mudanca SET estado=? WHERE estado=? AND id<>? AND EXISTS(
              SELECT 1 FROM mudanca n WHERE n.id=? AND n.tipo=mudanca.tipo AND n.alvo=mudanca.alvo)
            """, ChangeStatus.Superseded, ChangeStatus.Applied, changeId, changeId);
        _db.Execute("UPDATE mudanca SET estado=?, depois=? WHERE id=?", ChangeStatus.Applied, after, changeId);
    });

    public void MarkFailed(long changeId, string error) => _db.Transaction(() =>
    {
        _db.Execute("UPDATE mudanca SET estado=?, erro=? WHERE id=?", ChangeStatus.Failed, error, changeId);
        DropUnusedBaseline(changeId);
    });

    public void MarkReverted(long changeId) => _db.Transaction(() =>
    {
        _db.Execute("UPDATE mudanca SET estado=? WHERE id=?", ChangeStatus.Reverted, changeId);
        // A mudança anterior do mesmo alvo volta a ser a que está em vigor.
        _db.Execute("""
            UPDATE mudanca SET estado=? WHERE id=(
              SELECT MAX(p.id) FROM mudanca p JOIN mudanca r ON r.id=? AND p.tipo=r.tipo AND p.alvo=r.alvo
              WHERE p.id<r.id AND p.estado=?)
            """, ChangeStatus.Applied, changeId, ChangeStatus.Superseded);
        DropUnusedBaseline(changeId);
    });

    void DropUnusedBaseline(long changeId) => _db.Execute("""
        DELETE FROM original WHERE EXISTS(SELECT 1 FROM mudanca c WHERE c.id=? AND c.tipo=original.tipo AND c.alvo=original.alvo)
          AND NOT EXISTS(SELECT 1 FROM mudanca m WHERE m.tipo=original.tipo AND m.alvo=original.alvo AND m.estado IN (?,?,?))
        """, changeId, ChangeStatus.Applied, ChangeStatus.Pending, ChangeStatus.Superseded);

    public void Complete(long operationId, OperationStatus status) =>
        _db.Execute("UPDATE operacao SET estado=? WHERE id=?", status, operationId);

    const string OperationColumns = "SELECT o.id,o.quando,o.titulo,o.tema,o.estado,(SELECT COUNT(*) FROM mudanca m WHERE m.operacao=o.id) FROM operacao o ";
    static OperationInfo MapOperation(SqliteDatabase.Row r) => new(r.Long(0), Time(r.Long(1)), r.Text(2), r.TextOrNull(3), (OperationStatus)r.Int(4), r.Int(5));

    public IReadOnlyList<OperationInfo> Operations(int limit = 200) =>
        _db.Query(OperationColumns + "ORDER BY o.id DESC LIMIT ?", MapOperation, limit);
    public IReadOnlyList<OperationInfo> Interrupted() =>
        _db.Query(OperationColumns + "WHERE o.estado=? ORDER BY o.id DESC", MapOperation, OperationStatus.Running);

    const string ChangeColumns = "SELECT id,operacao,tipo,alvo,rotulo,antes,depois,desejado,estado,erro FROM mudanca ";
    static ChangeRecord MapChange(SqliteDatabase.Row r) => new(r.Long(0), r.Long(1), r.Text(2), r.Text(3), r.Text(4), r.Text(5),
        r.TextOrNull(6), r.Text(7), (ChangeStatus)r.Int(8), r.TextOrNull(9));

    public IReadOnlyList<ChangeRecord> Changes(long operationId) =>
        _db.Query(ChangeColumns + "WHERE operacao=? ORDER BY id", MapChange, operationId);
    public ChangeRecord? Current(string kind, string key) =>
        _db.Query(ChangeColumns + "WHERE tipo=? AND alvo=? AND estado=? ORDER BY id DESC LIMIT 1", MapChange, kind, key, ChangeStatus.Applied).FirstOrDefault();
    public IReadOnlyList<ChangeRecord> AllCurrent() =>
        _db.Query(ChangeColumns + "WHERE estado=? ORDER BY id DESC", MapChange, ChangeStatus.Applied);

    static BaselineRecord MapBaseline(SqliteDatabase.Row r) => new(r.Text(0), r.Text(1), r.Text(2), r.Text(3), Time(r.Long(4)));
    public IReadOnlyList<BaselineRecord> Baselines() =>
        _db.Query("SELECT tipo,alvo,rotulo,estado,quando FROM original ORDER BY quando", MapBaseline);
    public BaselineRecord? Baseline(string kind, string key) =>
        _db.Query("SELECT tipo,alvo,rotulo,estado,quando FROM original WHERE tipo=? AND alvo=?", MapBaseline, kind, key).FirstOrDefault();

    public void Forget(string kind, string key) => _db.Transaction(() =>
    {
        _db.Execute("UPDATE mudanca SET estado=? WHERE tipo=? AND alvo=? AND estado IN (?,?,?)",
            ChangeStatus.Reverted, kind, key, ChangeStatus.Applied, ChangeStatus.Superseded, ChangeStatus.Pending);
        _db.Execute("DELETE FROM original WHERE tipo=? AND alvo=?", kind, key);
        _db.Execute("""
            UPDATE operacao SET estado=? WHERE estado IN (?,?) AND NOT EXISTS(
              SELECT 1 FROM mudanca m WHERE m.operacao=operacao.id AND m.estado IN (?,?,?))
            """, OperationStatus.Reverted, OperationStatus.Applied, OperationStatus.Partial,
            ChangeStatus.Applied, ChangeStatus.Superseded, ChangeStatus.Pending);
    });

    public void Dispose() => _db.Dispose();
}
