using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace NexoThemes.Infrastructure.Data;

public sealed class SqliteException(int code, string message) : Exception($"SQLite {code}: {message}")
{
    public int Code { get; } = code;
}

/// <summary>
/// Acesso mínimo ao SQLite que já vem no Windows 10 e 11 (winsqlite3.dll).
/// Evita distribuir mais uma biblioteca nativa. Todos os valores passam por parâmetros.
/// </summary>
public sealed class SqliteDatabase : IDisposable
{
    readonly Lock _gate = new();
    nint _db;

    public SqliteDatabase(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var rc = Native.Open(path, out _db, Native.ReadWrite | Native.Create | Native.FullMutex, 0);
        if (rc != 0)
        {
            var message = _db == 0 ? "falha ao abrir" : Error();
            Native.Close(_db);
            _db = 0;
            throw new SqliteException(rc, message);
        }
        Native.BusyTimeout(_db, 5000);
        // WAL com sincronização completa: o estado original chega ao disco antes de qualquer alteração no Windows.
        Execute("PRAGMA journal_mode=WAL");
        Execute("PRAGMA synchronous=FULL");
        Execute("PRAGMA foreign_keys=ON");
    }

    public int Execute(string sql, params object?[] args)
    {
        lock (_gate)
        {
            Run(sql, args, null);
            return Native.Changes(_db);
        }
    }

    public long Insert(string sql, params object?[] args)
    {
        lock (_gate)
        {
            Run(sql, args, null);
            return Native.LastInsertRowId(_db);
        }
    }

    public List<T> Query<T>(string sql, Func<Row, T> map, params object?[] args)
    {
        var list = new List<T>();
        lock (_gate) Run(sql, args, r => list.Add(map(r)));
        return list;
    }

    public void Transaction(Action body)
    {
        lock (_gate)
        {
            Run("BEGIN IMMEDIATE", [], null);
            try
            {
                body();
                Run("COMMIT", [], null);
            }
            catch
            {
                Run("ROLLBACK", [], null);
                throw;
            }
        }
    }

    void Run(string sql, object?[] args, Action<Row>? onRow)
    {
        ObjectDisposedException.ThrowIf(_db == 0, this);
        Check(Native.Prepare(_db, Utf8(sql), -1, out var stmt, 0));
        try
        {
            for (var i = 0; i < args.Length; i++) Bind(stmt, i + 1, args[i]);
            while (true)
            {
                var rc = Native.Step(stmt);
                if (rc == Native.Row) onRow?.Invoke(new Row(stmt));
                else if (rc == Native.Done) break;
                else throw new SqliteException(rc, Error());
            }
        }
        finally { Native.Finalize(stmt); }
    }

    void Bind(nint stmt, int index, object? value)
    {
        Check(value switch
        {
            null => Native.BindNull(stmt, index),
            string s => BindText(stmt, index, s),
            bool b => Native.BindInt64(stmt, index, b ? 1 : 0),
            double d => Native.BindDouble(stmt, index, d),
            Enum e => Native.BindInt64(stmt, index, Convert.ToInt64(e)),
            IConvertible n => Native.BindInt64(stmt, index, n.ToInt64(null)),
            _ => throw new NotSupportedException(value.GetType().Name),
        });
    }

    static int BindText(nint stmt, int index, string s)
    {
        var bytes = Encoding.UTF8.GetBytes(s);
        return Native.BindText(stmt, index, bytes.Length == 0 ? [0] : bytes, bytes.Length, Native.Transient);
    }

    static byte[] Utf8(string s) => Encoding.UTF8.GetBytes(s + "\0");
    string Error() => Marshal.PtrToStringUTF8(Native.ErrorMessage(_db)) ?? "";
    void Check(int rc) { if (rc != 0) throw new SqliteException(rc, Error()); }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_db == 0) return;
            Native.Close(_db);
            _db = 0;
        }
    }

    public readonly struct Row(nint stmt)
    {
        public long Long(int i) => Native.ColumnInt64(stmt, i);
        public int Int(int i) => (int)Long(i);
        public bool Bool(int i) => Long(i) != 0;
        public bool IsNull(int i) => Native.ColumnType(stmt, i) == 5;
        public string? TextOrNull(int i) => IsNull(i) ? null : Text(i);
        public string Text(int i)
        {
            var p = Native.ColumnText(stmt, i);
            return p == 0 ? "" : Marshal.PtrToStringUTF8(p, Native.ColumnBytes(stmt, i));
        }
    }

    static class Native
    {
        const string Lib = "winsqlite3";
        public const int ReadWrite = 2, Create = 4, FullMutex = 0x10000, Row = 100, Done = 101;
        public static readonly nint Transient = -1;

        static Native() => NativeLibrary.SetDllImportResolver(typeof(Native).Assembly, Resolve);

        // Fora do Windows (testes de desenvolvimento) usa a libsqlite3 do sistema.
        static nint Resolve(string name, Assembly assembly, DllImportSearchPath? path) =>
            name == Lib && !OperatingSystem.IsWindows() ? NativeLibrary.Load("libsqlite3.so.0") : 0;

        [DllImport(Lib, EntryPoint = "sqlite3_open_v2")] public static extern int Open([MarshalAs(UnmanagedType.LPUTF8Str)] string file, out nint db, int flags, nint vfs);
        [DllImport(Lib, EntryPoint = "sqlite3_close_v2")] public static extern int Close(nint db);
        [DllImport(Lib, EntryPoint = "sqlite3_busy_timeout")] public static extern int BusyTimeout(nint db, int ms);
        [DllImport(Lib, EntryPoint = "sqlite3_errmsg")] public static extern nint ErrorMessage(nint db);
        [DllImport(Lib, EntryPoint = "sqlite3_changes")] public static extern int Changes(nint db);
        [DllImport(Lib, EntryPoint = "sqlite3_last_insert_rowid")] public static extern long LastInsertRowId(nint db);
        [DllImport(Lib, EntryPoint = "sqlite3_prepare_v2")] public static extern int Prepare(nint db, byte[] sql, int bytes, out nint stmt, nint tail);
        [DllImport(Lib, EntryPoint = "sqlite3_step")] public static extern int Step(nint stmt);
        [DllImport(Lib, EntryPoint = "sqlite3_finalize")] public static extern int Finalize(nint stmt);
        [DllImport(Lib, EntryPoint = "sqlite3_bind_null")] public static extern int BindNull(nint stmt, int i);
        [DllImport(Lib, EntryPoint = "sqlite3_bind_int64")] public static extern int BindInt64(nint stmt, int i, long v);
        [DllImport(Lib, EntryPoint = "sqlite3_bind_double")] public static extern int BindDouble(nint stmt, int i, double v);
        [DllImport(Lib, EntryPoint = "sqlite3_bind_text")] public static extern int BindText(nint stmt, int i, byte[] v, int n, nint destructor);
        [DllImport(Lib, EntryPoint = "sqlite3_column_int64")] public static extern long ColumnInt64(nint stmt, int i);
        [DllImport(Lib, EntryPoint = "sqlite3_column_type")] public static extern int ColumnType(nint stmt, int i);
        [DllImport(Lib, EntryPoint = "sqlite3_column_text")] public static extern nint ColumnText(nint stmt, int i);
        [DllImport(Lib, EntryPoint = "sqlite3_column_bytes")] public static extern int ColumnBytes(nint stmt, int i);
    }
}
