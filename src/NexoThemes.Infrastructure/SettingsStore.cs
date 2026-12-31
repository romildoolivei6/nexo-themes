using System.Text.Json;
using NexoThemes.Core.Abstractions;
using NexoThemes.Core.Common;
using NexoThemes.Core.Models;

namespace NexoThemes.Infrastructure;

public sealed class SettingsStore(AppPaths paths, ILog log)
{
    public AppSettings Current { get; private set; } = new();

    public AppSettings Load()
    {
        try
        {
            if (File.Exists(paths.SettingsFile))
                Current = JsonSerializer.Deserialize<AppSettings>(File.ReadAllBytes(paths.SettingsFile), Json.Options) ?? new();
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            log.Error("Configurações ilegíveis; usando os valores padrão", e);
            Current = new();
        }
        return Current;
    }

    public void Save()
    {
        try { FileUtil.WriteAtomic(paths.SettingsFile, JsonSerializer.SerializeToUtf8Bytes(Current, Json.Options)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { log.Error("Não foi possível salvar as configurações", e); }
    }
}
