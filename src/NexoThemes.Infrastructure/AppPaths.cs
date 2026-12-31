using NexoThemes.Core.Common;

namespace NexoThemes.Infrastructure;

/// <summary>
/// Onde cada coisa mora.
/// <list type="bullet">
/// <item><see cref="Root"/>: dados deste computador (histórico e ícones em uso). Nunca vai para o pendrive.</item>
/// <item><see cref="Library"/>: temas, ícones e papéis de parede do usuário. Pode ser movida.</item>
/// </list>
/// </summary>
public sealed class AppPaths
{
    public const string DataVariable = "NEXOTHEMES_DADOS";
    public const string PortableMarker = "portatil.txt";

    public string Root { get; }
    public string Library { get; private set; }
    public string DefaultLibrary { get; }
    public string InstallDirectory { get; }
    public bool IsPortable { get; }

    public string SettingsFile => Path.Combine(IsPortable ? Path.Combine(InstallDirectory, "Dados") : Root, "configuracoes.json");
    public string JournalFile => Path.Combine(Root, "historico.db");
    /// <summary>Arquivos que o Windows está usando. Persistem mesmo com o aplicativo desinstalado.</summary>
    public string Applied => Path.Combine(Root, "Aplicados");
    public string Originals => Path.Combine(Root, "Originais");
    public string Cache => Path.Combine(Root, "Cache");
    public string Logs => Path.Combine(Root, "Registros");
    public string Updates => Path.Combine(Root, "Atualizacoes");

    public string LibraryIndex => Path.Combine(Library, "biblioteca.db");
    public string UserThemes => Path.Combine(Library, "Temas");
    public string UserIcons => Path.Combine(Library, "Icones");
    public string UserWallpapers => Path.Combine(Library, "Papeis de parede");
    public string UserCursors => Path.Combine(Library, "Cursores");

    public AppPaths(string? root = null, string? installDirectory = null)
    {
        InstallDirectory = Path.TrimEndingDirectorySeparator(installDirectory ?? AppContext.BaseDirectory);
        IsPortable = File.Exists(Path.Combine(InstallDirectory, PortableMarker));
        Root = Path.GetFullPath(root
            ?? Environment.GetEnvironmentVariable(DataVariable)
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NexoThemes"));
        DefaultLibrary = IsPortable ? Path.Combine(InstallDirectory, "Dados", "Biblioteca") : Path.Combine(Root, "Biblioteca");
        Library = DefaultLibrary;
    }

    public void UseLibrary(string? path)
    {
        Library = string.IsNullOrWhiteSpace(path) ? DefaultLibrary : Path.GetFullPath(path);
        EnsureCreated();
    }

    public void EnsureCreated()
    {
        foreach (var d in new[] { Root, Applied, Originals, Cache, Logs, Library, UserThemes, UserIcons, UserWallpapers, UserCursors })
            Directory.CreateDirectory(d);
    }

    /// <summary>Copia a biblioteca para o novo local. A troca só vale depois que tudo foi copiado; a origem permanece.</summary>
    public void CopyLibraryTo(string target)
    {
        target = Path.GetFullPath(target);
        if (FileUtil.IsInside(target, Library) || FileUtil.IsInside(Library, target))
            throw new NexoException(Core.Localization.Loc.T("Escolha uma pasta fora da biblioteca atual."));
        if (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any())
            throw new NexoException(Core.Localization.Loc.T("A pasta escolhida precisa estar vazia."));
        FileUtil.CopyDirectory(Library, target);
    }
}
