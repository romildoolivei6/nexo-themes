using System.Diagnostics;
using System.IO.Pipes;
using System.Windows;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Threading;
using NexoThemes.Core.Abstractions;
using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using NexoThemes.IconManager;
using NexoThemes.Infrastructure;
using NexoThemes.UI.Controls;
using NexoThemes.UI.Services;
using NexoThemes.UI.ViewModels;
using NexoThemes.WindowsIntegration;
using NexoThemes.WindowsIntegration.Providers;

namespace NexoThemes.UI;

public partial class App : Application
{
    const string InstanceName = "NexoThemes.Instancia";
    Mutex? _mutex;
    AppServices? _services;
    ILog? _log;

    /// <summary>
    /// Linha de comando:
    /// <list type="bullet">
    /// <item><c>arquivo.nexotheme</c>: importa e mostra o tema.</item>
    /// <item><c>--pagina temas</c>: abre em uma página.</item>
    /// <item><c>--restaurar-tudo</c>: devolve o Windows ao estado original e encerra (usado pelo desinstalador).
    /// Com <c>--reabrir-explorador</c>, também reabre o Explorador para as pastas mostrarem o ícone original.</item>
    /// </list>
    /// </summary>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // O processo elevado faz uma única tarefa e sai, sem abrir janela nem ler dados do usuário.
        if (ElevatedDriveIcon.TryRun(e.Args) is { } code) { Shutdown(code); return; }

        var paths = new AppPaths();
        _log = new FileLog(paths.Logs);
        DispatcherUnhandledException += OnUnhandled;
        AppDomain.CurrentDomain.UnhandledException += (_, x) => _log.Error("Erro fatal", x.ExceptionObject as Exception);

        if (e.Args.Contains("--restaurar-tudo")) { RestoreAndExit(paths, e.Args.Contains("--reabrir-explorador")); return; }

        _mutex = new Mutex(true, InstanceName + "." + Environment.UserName, out var first);
        if (!first) { SendToFirst(e.Args); Shutdown(); return; }

        try { Start(paths, e.Args); }
        catch (Exception x)
        {
            _log.Error("Falha ao iniciar", x);
            MessageBox.Show("Não foi possível iniciar o Nexo Themes.\n\n" + x.Message, AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    AppServices Compose(AppPaths paths)
    {
        var settings = new SettingsStore(paths, _log!);
        settings.Load();
        Loc.Use(settings.Current.Language);
        var renderer = new SkiaRenderer();
        IChangeProvider[] providers =
        [
            new FolderIconProvider(), new DriveIconProvider(), new DriveIconAllUsersProvider(), new DefaultFolderIconProvider(), new SystemIconProvider(),
            new ShortcutIconProvider(), new WallpaperProvider(paths.Originals), new CursorProvider(), new AppearanceProvider(),
        ];
        return _services = new AppServices(paths, settings, _log!, renderer, new WindowsEnvironment(renderer), providers, Path.Combine(paths.InstallDirectory, "Recursos"));
    }

    void Start(AppPaths paths, string[] args)
    {
        var s = Compose(paths);
        s.Dialogs = new WindowsDialogs(s);
        s.RestartExplorer = () => ExplorerRestart.Run(s.Log);
        ImageLoader.Icons = s.IconFactory;
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(Loc.Language)));
        Appearance.Initialize(s.Settings.Current.Theme);
        // Comandos do modelo participam da reavaliação automática do WPF.
        CommandManager.RequerySuggested += Requery;
        SettingsViewModel.ApplyTheme = Appearance.Use;
        SettingsViewModel.GetStartup = () => StartupEntry.IsEnabled;
        SettingsViewModel.SetStartup = StartupEntry.Set;
        SettingsViewModel.Restart = Restart;
        SettingsViewModel.RunInstaller = file =>
        {
            Process.Start(new ProcessStartInfo(file, "/SILENT /CLOSEAPPLICATIONS /RELANCAR") { UseShellExecute = true })?.Dispose();
            Shutdown();
        };

        var main = new MainViewModel(s);
        var window = new Views.MainWindow(main);
        MainWindow = window;
        window.Show();
        main.Go("inicio");
        Handle(args);
        Listen();
        _log!.Info($"Nexo Themes {AppInfo.VersionText} em {s.Windows.Version.DisplayName}");
    }

    static void Requery(object? s, EventArgs e) => Command.Requery();

    void Handle(string[] args)
    {
        if (MainWindow is not Views.MainWindow { DataContext: MainViewModel main } window) return;
        var page = Array.IndexOf(args, "--pagina");
        if (page >= 0 && page + 1 < args.Length)
        {
            if (args[page + 1] == "restauracao") main.ShowRestore();
            else if (args[page + 1].StartsWith("tema:", StringComparison.Ordinal) && _services!.Themes.Find(args[page + 1][5..]) is { } theme) main.Themes.Open(theme);
            else if (args[page + 1] == "editor") { main.Highlight("meus-temas"); main.Show(new EditorViewModel(main, null)); }
            else main.Go(args[page + 1]);
        }
        var packages = args.Where(a => a.EndsWith(ThemeEngine.ThemePackage.Extension, StringComparison.OrdinalIgnoreCase) && File.Exists(a)).ToList();
        if (packages.Count > 0) _ = ImportAsync(main, packages);
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        window.Activate();
    }

    static async Task ImportAsync(MainViewModel main, List<string> files)
    {
        try { await main.MyThemes.ImportFilesAsync(files); }
        catch (Exception e) { main.Report(e); }
    }

    // ---- uma única janela por usuário --------------------------------------

    static string PipeName => InstanceName + "." + Process.GetCurrentProcess().SessionId;

    static void SendToFirst(string[] args)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            pipe.Connect(2000);
            using var w = new BinaryWriter(pipe);
            w.Write(args.Length);
            foreach (var a in args) w.Write(File.Exists(a) ? Path.GetFullPath(a) : a);
        }
        catch (Exception e) when (e is IOException or TimeoutException or UnauthorizedAccessException) { }
    }

    async void Listen()
    {
        while (true)
        {
            try
            {
                await using var pipe = new NamedPipeServerStream(PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync();
                var args = await Task.Run(() =>
                {
                    using var r = new BinaryReader(pipe, System.Text.Encoding.UTF8, leaveOpen: true);
                    return Enumerable.Range(0, Math.Clamp(r.ReadInt32(), 0, 64)).Select(_ => r.ReadString()).ToArray();
                });
                Handle(args);
            }
            catch (Exception e) when (e is IOException or EndOfStreamException or UnauthorizedAccessException) { _log?.Error("Canal entre janelas", e); await Task.Delay(1000); }
        }
    }

    void Restart()
    {
        _mutex?.ReleaseMutex();
        _mutex?.Dispose();
        _mutex = null;
        Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { ArgumentList = { "--pagina", "configuracoes" } })?.Dispose();
        Shutdown();
    }

    // ---- restauração sem janela --------------------------------------------

    void RestoreAndExit(AppPaths paths, bool reopenExplorer)
    {
        var code = 0;
        try
        {
            if (File.Exists(paths.JournalFile))
            {
                var s = Compose(paths);
                var result = s.Engine.RestoreAllAsync(force: false).GetAwaiter().GetResult();
                StartupEntry.Set(false);
                code = result.Failures.Any(f => f.Outcome is null) ? 2 : 0;
                _log!.Info($"Restauração completa: {result.Succeeded} de {result.Items.Count}");
                if (reopenExplorer) ExplorerRestart.Run(_log);
            }
        }
        catch (Exception e) { _log!.Error("Restauração completa", e); code = 1; }
        Shutdown(code);
    }

    void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _log?.Error("Erro não tratado", e.Exception);
        if (MainWindow is Views.MainWindow { DataContext: MainViewModel main }) { main.Report(e.Exception); e.Handled = true; }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Appearance.Shutdown();
        _services?.Dispose();
        _mutex?.Dispose();
        base.OnExit(e);
    }
}
