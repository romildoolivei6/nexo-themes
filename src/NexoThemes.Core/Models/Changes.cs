namespace NexoThemes.Core.Models;

/// <summary>Tipos de alteração que o aplicativo sabe fazer e desfazer.</summary>
public static class ChangeKinds
{
    public const string Folder = "folder-icon";
    /// <summary>Ícone padrão, usado por toda pasta sem ícone próprio.</summary>
    public const string AllFolders = "default-folder-icon";
    public const string Drive = "drive-icon";
    public const string DriveAllUsers = "drive-icon-all-users";
    public const string System = "system-icon";
    public const string Shortcut = "shortcut-icon";
    public const string Wallpaper = "wallpaper";
    public const string Cursors = "cursors";
    public const string Appearance = "appearance";
}

/// <param name="Kind">Um dos valores de <see cref="ChangeKinds"/>.</param>
/// <param name="Key">Alvo dentro do tipo: caminho da pasta, letra da unidade etc.</param>
/// <param name="Label">Nome mostrado ao usuário.</param>
/// <param name="Desired">Estado desejado, em JSON, no formato do provedor.</param>
public sealed record ChangeRequest(string Kind, string Key, string Label, string Desired);

public enum OperationStatus { Running, Applied, Partial, Failed, Reverted }
public enum ChangeStatus { Pending, Applied, Failed, Reverted, Superseded }

public sealed record OperationInfo(long Id, DateTimeOffset At, string Title, string? ThemeId, OperationStatus Status, int Items);

public sealed record ChangeRecord(
    long Id, long OperationId, string Kind, string Key, string Label,
    string Before, string? After, string Desired, ChangeStatus Status, string? Error);

/// <summary>Primeiro valor original de um alvo, anterior a qualquer mudança do Nexo Themes.</summary>
public sealed record BaselineRecord(string Kind, string Key, string Label, string Original, DateTimeOffset At);

public enum RestoreOutcome
{
    /// <summary>Voltou ao valor registrado.</summary>
    Restored,
    /// <summary>Alguém mudou o item fora do Nexo Themes; a mudança do usuário foi mantida.</summary>
    KeptExternalChange,
    /// <summary>O alvo não existe mais (pasta apagada, unidade desconectada).</summary>
    TargetMissing,
}

public sealed record ItemResult(string Kind, string Key, string Label, bool Success, string? Message, RestoreOutcome? Outcome = null);

public sealed record OperationResult(long? OperationId, IReadOnlyList<ItemResult> Items)
{
    public int Succeeded => Items.Count(i => i.Success);
    public IEnumerable<ItemResult> Failures => Items.Where(i => !i.Success);
    public IEnumerable<ItemResult> Kept => Items.Where(i => i.Outcome == RestoreOutcome.KeptExternalChange);
    public bool AllSucceeded => Items.All(i => i.Success);
}

public sealed record BatchProgress(int Done, int Total, string Current);

// ---- estados desejados -------------------------------------------------

public sealed record IconRequest(string Icon);

/// <summary>Um ou mais valores do ícone do sistema ("" = padrão, "empty" e "full" para a Lixeira).</summary>
public sealed record SystemIconRequest(Dictionary<string, string> Icons);

public sealed record CursorRequest(string SchemeName, Dictionary<string, string> Files);

public sealed record MonitorWallpaper(string MonitorId, string Path);

public sealed class WallpaperState
{
    public List<MonitorWallpaper> Monitors { get; set; } = [];
    public WallpaperPosition Position { get; set; } = WallpaperPosition.Fill;
    public uint BackgroundColor { get; set; }
    public bool Slideshow { get; set; }
    public List<string> SlideshowImages { get; set; } = [];
    public uint SlideshowIntervalMs { get; set; }
    public bool SlideshowShuffle { get; set; }
    /// <summary>Caminho original → cópia guardada, para o caso de o arquivo original sumir.</summary>
    public Dictionary<string, string>? Copies { get; set; }
}
