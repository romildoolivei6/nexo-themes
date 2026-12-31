using NexoThemes.Core.Abstractions;

namespace NexoThemes.Infrastructure;

/// <summary>Registro local em texto, com um arquivo por dia e limpeza após 14 dias. Nada é enviado.</summary>
public sealed class FileLog : ILog
{
    readonly string _dir;
    readonly Lock _gate = new();

    public FileLog(string directory)
    {
        _dir = directory;
        try
        {
            Directory.CreateDirectory(_dir);
            foreach (var f in Directory.EnumerateFiles(_dir, "nexo-*.log"))
                if (File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddDays(-14)) File.Delete(f);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public void Info(string message) => Write("INFO", message);
    public void Error(string message, Exception? ex = null) => Write("ERRO", ex is null ? message : $"{message}: {ex}");

    void Write(string level, string text)
    {
        try
        {
            lock (_gate)
                File.AppendAllText(Path.Combine(_dir, $"nexo-{DateTime.Now:yyyy-MM-dd}.log"), $"{DateTime.Now:HH:mm:ss.fff} {level} {text}{Environment.NewLine}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
