using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;
using NexoThemes.Updater;

namespace NexoThemes.UI.ViewModels;

public sealed class SettingsViewModel : PageViewModel
{
    readonly MainViewModel _main;
    Option<AppTheme> _theme;
    Option<string> _language;
    string _updateStatus = "";
    double _downloadProgress;
    bool _downloading;
    UpdateInfo? _update;

    /// <summary>Pontos preenchidos pela camada de interface: aplicar o tema do aplicativo, inicialização e reinício.</summary>
    public static Action<AppTheme> ApplyTheme { get; set; } = _ => { };
    public static Func<bool> GetStartup { get; set; } = () => false;
    public static Action<bool> SetStartup { get; set; } = _ => { };
    public static Action Restart { get; set; } = () => { };
    public static Action<string> RunInstaller { get; set; } = _ => { };

    public SettingsViewModel(MainViewModel main)
    {
        _main = main;
        var s = main.Services;
        Themes = [new(AppTheme.System, Loc.T("Automático")), new(AppTheme.Light, Loc.T("Claro")), new(AppTheme.Dark, Loc.T("Escuro"))];
        Languages = [new(Loc.Portuguese, "Português (Brasil)"), new(Loc.English, "English (United States)")];
        _theme = Themes.First(t => t.Value == s.Settings.Current.Theme);
        _language = Languages.FirstOrDefault(l => l.Value == s.Settings.Current.Language) ?? Languages[0];
        RestartNow = new(() => Restart());
        OpenRestore = new(() => main.Show(main.Restore));
        OpenLibrary = new(() => s.Dialogs.OpenFolder(s.Paths.Library));
        OpenLogs = new(() => s.Dialogs.OpenFolder(s.Paths.Logs));
        ChangeLibrary = new(async () =>
        {
            if (s.Dialogs.PickFolders(Loc.T("Nova pasta da biblioteca (vazia)"), false) is not [var target]) return;
            await main.WorkAsync(Loc.T("Copiando a biblioteca"), () => { s.RelocateLibrary(target); return 0; });
            Raise(nameof(LibraryPath));
            main.Say(Loc.T("Biblioteca copiada para a nova pasta. A pasta antiga foi mantida."));
        });
        ExportBackup = new(async () =>
        {
            if (s.Dialogs.SaveFile(Loc.T("Salvar backup da biblioteca"), Loc.T("Backup do Nexo Themes") + "|*.nexobackup", $"Nexo Themes {DateTime.Now:yyyy-MM-dd}.nexobackup") is not { } target) return;
            await main.WorkAsync(Loc.T("Salvando backup"), () => { s.ExportLibrary(target); return 0; });
            main.Say(Loc.T("Backup salvo."));
        });
        ImportBackup = new(async () =>
        {
            if (s.Dialogs.PickFiles(Loc.T("Abrir backup"), Loc.T("Backup do Nexo Themes") + "|*.nexobackup", false) is not [var file]) return;
            if (!s.Dialogs.Confirm(Loc.T("Restaurar biblioteca"), Loc.T("A biblioteca atual será substituída pela do backup. Uma cópia da atual fica guardada ao lado."), Loc.T("Restaurar"))) return;
            await main.WorkAsync(Loc.T("Restaurando biblioteca"), () => { s.ImportLibrary(file); return 0; });
            main.Say(Loc.T("Biblioteca restaurada."));
        });
        CleanCache = new(async () =>
        {
            var j = s.Engine.Journal;
            var removed = await Task.Run(() => s.Applied.CleanUnused([.. j.AllCurrent().SelectMany(c => new[] { c.Before, c.After ?? "", c.Desired }), .. j.Baselines().Select(b => b.Original),
                .. j.Operations().SelectMany(o => j.Changes(o.Id)).Where(c => c.Status is ChangeStatus.Superseded or ChangeStatus.Pending).SelectMany(c => new[] { c.Before, c.Desired })]));
            main.Say(removed == 0 ? Loc.T("Não havia arquivos sem uso.") : Loc.T("{0} arquivos sem uso removidos.", removed));
        });
        CheckUpdates = new(CheckAsync, () => !_downloading);
        InstallUpdate = new(InstallAsync, () => Update is not null && !_downloading);
        OpenRelease = new(() => { if (Update is { } u) s.Dialogs.OpenUrl(u.PageUrl); });
    }

    public override string Title => Loc.T("Configurações");
    public IReadOnlyList<Option<AppTheme>> Themes { get; }
    public IReadOnlyList<Option<string>> Languages { get; }
    public Option<AppTheme> Theme { get => _theme; set { if (value is not null && Set(ref _theme, value)) { _main.Services.Settings.Current.Theme = value.Value; _main.Services.Settings.Save(); ApplyTheme(value.Value); } } }
    public Option<string> Language { get => _language; set { if (value is not null && Set(ref _language, value)) { _main.Services.Settings.Current.Language = value.Value; _main.Services.Settings.Save(); Raise(nameof(NeedsRestart)); } } }
    public bool NeedsRestart => Language.Value != Loc.Language;
    public bool Startup { get => GetStartup(); set { SetStartup(value); Raise(); } }
    public string LibraryPath => _main.Services.Paths.Library;
    public string Version => Loc.T("Versão {0}", AppInfo.VersionText);
    public string WindowsName => _main.Services.Windows.Version.DisplayName;
    public bool Portable => _main.Services.Paths.IsPortable;
    public string UpdateStatus { get => _updateStatus; private set => Set(ref _updateStatus, value); }
    public double DownloadProgress { get => _downloadProgress; private set => Set(ref _downloadProgress, value); }
    public bool Downloading { get => _downloading; private set { if (Set(ref _downloading, value)) Command.Requery(); } }
    public UpdateInfo? Update { get => _update; private set { if (Set(ref _update, value)) { Raise(nameof(HasUpdate)); Raise(nameof(UpdateNotes)); Command.Requery(); } } }
    public bool HasUpdate => Update is not null;
    public string UpdateNotes => Update?.Notes ?? "";

    public Command RestartNow { get; }
    public Command OpenRestore { get; }
    public Command OpenLibrary { get; }
    public Command OpenLogs { get; }
    public Command ChangeLibrary { get; }
    public Command ExportBackup { get; }
    public Command ImportBackup { get; }
    public Command CleanCache { get; }
    public Command CheckUpdates { get; }
    public Command InstallUpdate { get; }
    public Command OpenRelease { get; }

    async Task CheckAsync()
    {
        (Update, UpdateStatus) = (null, Loc.T("Consultando o GitHub…"));
        try
        {
            Update = await _main.Services.Updater.CheckAsync();
            UpdateStatus = Update is null ? Loc.T("Você já tem a versão mais recente.") : Loc.T("A versão {0} está disponível.", Update.Version.ToString(3));
        }
        catch (NexoException e) { UpdateStatus = e.Message; }
    }

    async Task InstallAsync()
    {
        var s = _main.Services;
        if (Update is not { } u) return;
        if (Portable) { s.Dialogs.OpenUrl(u.PageUrl); return; } // a versão portátil é trocada manualmente
        if (!s.Dialogs.Confirm(Loc.T("Instalar atualização"), Loc.T("Baixar e instalar a versão {0}? O Nexo Themes será fechado. Suas configurações e temas são mantidos.", u.Version.ToString(3)), Loc.T("Instalar"))) return;
        Downloading = true;
        try
        {
            var file = await s.Updater.DownloadAsync(u, s.Paths.Updates, new Progress<double>(p => DownloadProgress = p));
            RunInstaller(file);
        }
        finally { Downloading = false; }
    }
}
