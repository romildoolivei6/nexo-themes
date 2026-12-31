namespace NexoThemes.Core.Common;

public static class AppInfo
{
    public const string Name = "Nexo Themes";
    /// <summary>Repositório consultado pelo botão "Verificar atualizações".</summary>
    public const string RepositoryOwner = "romildoolivei6";
    public const string RepositoryName = "nexo-themes";
    public static Version Version { get; } = Normalize(typeof(AppInfo).Assembly.GetName().Version);
    public static string VersionText => Version.ToString(3);
    static Version Normalize(Version? v) => v is null ? new(1, 0, 0) : new(v.Major, v.Minor, Math.Max(0, v.Build));
}
