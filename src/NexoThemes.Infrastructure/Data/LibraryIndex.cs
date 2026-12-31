namespace NexoThemes.Infrastructure.Data;

public sealed record IndexedItem(string Id, string Kind, string Name, string Group, string Style, string Color, string File, int Width, int Height);

/// <summary>Índice da biblioteca do usuário: itens importados e favoritos.</summary>
public sealed class LibraryIndex : IDisposable
{
    readonly SqliteDatabase _db;

    public LibraryIndex(string path)
    {
        _db = new SqliteDatabase(path);
        _db.Execute("""
            CREATE TABLE IF NOT EXISTS item(
              id TEXT PRIMARY KEY, tipo TEXT NOT NULL, nome TEXT NOT NULL, grupo TEXT NOT NULL, estilo TEXT NOT NULL,
              cor TEXT NOT NULL, arquivo TEXT NOT NULL, largura INTEGER NOT NULL, altura INTEGER NOT NULL, quando INTEGER NOT NULL)
            """);
        _db.Execute("CREATE TABLE IF NOT EXISTS favorito(tipo TEXT NOT NULL, id TEXT NOT NULL, PRIMARY KEY(tipo,id))");
        _db.Execute("CREATE TABLE IF NOT EXISTS colecao(id TEXT PRIMARY KEY, grupo TEXT NOT NULL)");
    }

    public void Save(IndexedItem i) => _db.Execute(
        "INSERT OR REPLACE INTO item(id,tipo,nome,grupo,estilo,cor,arquivo,largura,altura,quando) VALUES(?,?,?,?,?,?,?,?,?,?)",
        i.Id, i.Kind, i.Name, i.Group, i.Style, i.Color, i.File, i.Width, i.Height, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

    public IReadOnlyList<IndexedItem> Items(string kind) => _db.Query(
        "SELECT id,tipo,nome,grupo,estilo,cor,arquivo,largura,altura FROM item WHERE tipo=? ORDER BY quando DESC",
        r => new IndexedItem(r.Text(0), r.Text(1), r.Text(2), r.Text(3), r.Text(4), r.Text(5), r.Text(6), r.Int(7), r.Int(8)), kind);

    public void Remove(string kind, string id)
    {
        _db.Execute("DELETE FROM item WHERE tipo=? AND id=?", kind, id);
        _db.Execute("DELETE FROM favorito WHERE tipo=? AND id=?", kind, id);
        _db.Execute("DELETE FROM colecao WHERE id=?", id);
    }

    public HashSet<string> Favorites(string kind) => [.. _db.Query("SELECT id FROM favorito WHERE tipo=?", r => r.Text(0), kind)];
    public void SetFavorite(string kind, string id, bool on) => _db.Execute(
        on ? "INSERT OR IGNORE INTO favorito(tipo,id) VALUES(?,?)" : "DELETE FROM favorito WHERE tipo=? AND id=?", kind, id);

    /// <summary>Coleção escolhida pelo usuário para um papel de parede, inclusive os que já vêm no aplicativo.</summary>
    public Dictionary<string, string> Collections() =>
        _db.Query("SELECT id,grupo FROM colecao", r => (r.Text(0), r.Text(1))).ToDictionary(x => x.Item1, x => x.Item2);
    public void SetCollection(string id, string group) => _db.Execute("INSERT OR REPLACE INTO colecao(id,grupo) VALUES(?,?)", id, group);

    public void Dispose() => _db.Dispose();
}
