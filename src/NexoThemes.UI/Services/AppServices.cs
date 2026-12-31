using NexoThemes.Backup;
using NexoThemes.Core.Abstractions;
using NexoThemes.IconManager;
using NexoThemes.Infrastructure;
using NexoThemes.Infrastructure.Data;
using NexoThemes.ThemeEngine;
using NexoThemes.Updater;

namespace NexoThemes.UI.Services;

/// <summary>Raiz de composição: cria os serviços uma vez e os entrega aos ViewModels.</summary>
public sealed class AppServices : IDisposable
{
    public AppPaths Paths { get; }
    public SettingsStore Settings { get; }
    public ILog Log { get; }
    public IWindowsEnvironment Windows { get; }
    public IImageRenderer Renderer { get; }
    public IconFactory IconFactory { get; }
    public IconPainter Painter { get; }
    public IconLibrary Icons { get; }
    public ThemeLibrary Themes { get; }
    public WallpaperLibrary Wallpapers { get; }
    public CursorLibrary Cursors { get; }
    public AppliedStore Applied { get; }
    public ThemePlanner Planner { get; }
    public PersonalizationEngine Engine { get; }
    public UpdateService Updater { get; }
    public IDialogs Dialogs { get; set; } = null!;
    /// <summary>Reabre o Explorador do Windows; devolve falso se a barra de tarefas não voltou.</summary>
    public Func<bool>? RestartExplorer { get; set; }

    readonly SqliteJournal _journal;
    LibraryIndex _index;

    public AppServices(AppPaths paths, SettingsStore settings, ILog log, IImageRenderer renderer, IWindowsEnvironment windows, IEnumerable<IChangeProvider> providers, string assetsFolder)
    {
        (Paths, Settings, Log, Renderer, Windows) = (paths, settings, log, renderer, windows);
        paths.UseLibrary(settings.Current.LibraryPath);
        _journal = new SqliteJournal(paths.JournalFile);
        _index = new LibraryIndex(paths.LibraryIndex);
        IconFactory = new(renderer);
        Painter = new(IconFactory);
        Icons = new(paths, () => _index, IconFactory, renderer);
        Themes = new(paths, assetsFolder, IconFactory, renderer, () => _index, log);
        Wallpapers = new(paths, assetsFolder, renderer, () => _index);
        Cursors = new(paths, Themes);
        Applied = new(paths);
        Planner = new(windows, Applied, IconFactory, _journal, paths);
        Engine = new(_journal, providers, log);
        Updater = new();
    }

    /// <summary>Move a biblioteca para outra pasta: copia, troca o índice e só então grava a preferência.</summary>
    public void RelocateLibrary(string? target)
    {
        var destination = target ?? Paths.DefaultLibrary;
        _index.Dispose();
        try
        {
            if (!Directory.Exists(destination) || !File.Exists(Path.Combine(destination, "biblioteca.db"))) Paths.CopyLibraryTo(destination);
            Paths.UseLibrary(target);
            Settings.Current.LibraryPath = target;
            Settings.Save();
        }
        finally { _index = new LibraryIndex(Paths.LibraryIndex); }
    }

    public void ExportLibrary(string file) => LibraryArchive.Create(Paths.Library, file);

    /// <summary>Restaura a cópia em uma pasta nova e guarda a biblioteca atual ao lado.</summary>
    public void ImportLibrary(string file)
    {
        var staging = Path.Combine(Paths.Cache, "restaurar-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try
        {
            LibraryArchive.Extract(file, staging);
            using (var check = new LibraryIndex(Path.Combine(staging, "biblioteca.db"))) check.Items("icon");
            _index.Dispose();
            var previous = Paths.Library + ".anterior";
            try
            {
                if (Directory.Exists(previous)) Directory.Delete(previous, true);
                Directory.Move(Paths.Library, previous);
                try { Core.Common.FileUtil.CopyDirectory(staging, Paths.Library); }
                catch { if (Directory.Exists(Paths.Library)) Directory.Delete(Paths.Library, true); Directory.Move(previous, Paths.Library); throw; }
            }
            finally { Paths.EnsureCreated(); _index = new LibraryIndex(Paths.LibraryIndex); }
        }
        finally { try { Directory.Delete(staging, true); } catch (IOException) { } }
    }

    public void Dispose()
    {
        _index.Dispose();
        _journal.Dispose();
    }
}
