using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;
using NexoThemes.ThemeEngine;

namespace NexoThemes.UI.ViewModels;

public sealed class MyThemesViewModel : PageViewModel
{
    readonly MainViewModel _main;
    IReadOnlyList<ThemeCard> _cards = [];

    public MyThemesViewModel(MainViewModel main)
    {
        _main = main;
        var s = main.Services;
        New = new(() => main.Show(new EditorViewModel(main, null)));
        Import = new(() => ImportFilesAsync(s.Dialogs.PickFiles(Loc.T("Importar tema"), Loc.T("Tema do Nexo Themes") + "|*.nexotheme", true)));
        Open = Command.Of<ThemeCard>(c => main.Themes.Open(c.Theme));
        Edit = Command.Of<ThemeCard>(c => main.Show(new EditorViewModel(main, c.Theme)));
        Duplicate = Command.Of<ThemeCard>(async c => { await main.WorkAsync(Loc.T("Duplicando"), () => s.Themes.Duplicate(c.Theme)); await ActivateAsync(); });
        Export = Command.Of<ThemeCard>(async c =>
        {
            if (s.Dialogs.SaveFile(Loc.T("Exportar tema"), Loc.T("Tema do Nexo Themes") + "|*.nexotheme", FileUtil.SafeName(c.Name, "tema") + ThemePackage.Extension) is not { } target) return;
            await main.WorkAsync(Loc.T("Exportando"), () => { s.Themes.Export(c.Theme, target); return 0; });
            main.Say(Loc.T("Tema exportado."));
        });
        Delete = Command.Of<ThemeCard>(async c =>
        {
            if (!s.Dialogs.Confirm(Loc.T("Excluir tema"), Loc.T("Excluir {0}? O que já foi aplicado no Windows não muda.", c.Name), Loc.T("Excluir"), true)) return;
            await Task.Run(() => s.Themes.Delete(c.Theme));
            await ActivateAsync();
        });
    }

    public override string Title => Loc.T("Meus temas");
    public IReadOnlyList<ThemeCard> Cards { get => _cards; private set { Set(ref _cards, value); Raise(nameof(IsEmpty)); } }
    public bool IsEmpty => Cards.Count == 0;
    public Command New { get; }
    public Command Import { get; }
    public Command Open { get; }
    public Command Edit { get; }
    public Command Duplicate { get; }
    public Command Export { get; }
    public Command Delete { get; }

    public override async Task ActivateAsync() => Cards = await Task.Run(() =>
    {
        var fav = _main.Services.Themes.Favorites();
        return _main.Services.Themes.User().Select(t => new ThemeCard(t, fav.Contains(t.Id))).ToList();
    });

    /// <summary>Usado pelo seletor, pelo arrastar e soltar e pela abertura de um .nexotheme no Explorador.</summary>
    public async Task ImportFilesAsync(IReadOnlyList<string> files)
    {
        if (files.Count == 0) return;
        Theme? last = null;
        foreach (var f in files) last = await _main.WorkAsync(Loc.T("Verificando {0}", Path.GetFileName(f)), () => _main.Services.Themes.Import(f));
        await ActivateAsync();
        if (last is not null) _main.Themes.Open(last);
    }
}
