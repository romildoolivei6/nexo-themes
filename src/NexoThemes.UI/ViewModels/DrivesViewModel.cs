using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;

namespace NexoThemes.UI.ViewModels;

public sealed record DriveItem(DriveDescription Drive, object? Icon, string Type, string Capacity, double Used, string? Limitation, bool Customized)
{
    public string Name => Drive.Name;
    public string Letter => Drive.Letter + ":";
    public bool Editable => Drive.Media != DriveMedia.Optical;
}

public sealed class DrivesViewModel : PageViewModel
{
    readonly MainViewModel _main;
    IReadOnlyList<DriveItem> _drives = [];

    public DrivesViewModel(MainViewModel main)
    {
        _main = main;
        Choose = Command.Of<DriveItem>(ChooseAsync, d => d.Editable);
        Restore = Command.Of<DriveItem>(d => main.RunAsync(Loc.T("Restaurando"), _ => main.Services.Engine.RestoreManyAsync(
            [(ChangeKinds.Drive, d.Drive.Letter), (ChangeKinds.DriveAllUsers, d.Drive.Letter)], false), Loc.T("Ícone original restaurado."), undo: false), d => d.Customized);
        Refresh = new(ActivateAsync);
    }

    public override string Title => Loc.T("Discos e unidades");
    public IReadOnlyList<DriveItem> Drives { get => _drives; private set => Set(ref _drives, value); }
    public Command Choose { get; }
    public Command Restore { get; }
    public Command Refresh { get; }

    public bool AllUsers
    {
        get => _main.Services.Settings.Current.DrivesForAllUsers;
        set { _main.Services.Settings.Current.DrivesForAllUsers = value; _main.Services.Settings.Save(); Raise(); }
    }

    static string TypeOf(DriveMedia m) => Loc.T(m switch
    {
        DriveMedia.System => "Disco do Windows", DriveMedia.Ssd => "SSD", DriveMedia.Hdd => "HD", DriveMedia.External => "Unidade externa",
        DriveMedia.Usb => "Pendrive ou cartão", DriveMedia.Network => "Unidade de rede", DriveMedia.Optical => "Unidade óptica", _ => "Outra unidade",
    });

    static string? LimitationOf(DriveMedia m) => m switch
    {
        DriveMedia.Usb or DriveMedia.External => Loc.T("O ícone acompanha a letra, não o dispositivo."),
        DriveMedia.Network => Loc.T("Vale enquanto a unidade usar esta letra."),
        DriveMedia.Optical => Loc.T("O Windows usa o ícone do disco inserido."),
        _ => null,
    };

    static string Size(long bytes) => bytes >= 1L << 40 ? $"{bytes / (double)(1L << 40):0.0} TB" : bytes >= 1L << 30 ? $"{bytes / (double)(1L << 30):0} GB" : $"{bytes / (double)(1L << 20):0} MB";

    public override async Task ActivateAsync()
    {
        var s = _main.Services;
        Drives = await Task.Run(() => s.Windows.Drives().Select(d =>
        {
            var change = s.Engine.Journal.Current(ChangeKinds.Drive, d.Letter) ?? s.Engine.Journal.Current(ChangeKinds.DriveAllUsers, d.Letter);
            object? icon = change is null ? s.Windows.ShellIconPng(d.Root, 96) : Json.Read<IconRequest>(change.Desired).Icon;
            return new DriveItem(d, icon, TypeOf(d.Media), d.Ready ? Loc.T("{0} livres de {1}", Size(d.FreeBytes), Size(d.TotalBytes)) : Loc.T("Sem mídia ou desconectada"),
                d.TotalBytes > 0 ? 1 - (double)d.FreeBytes / d.TotalBytes : 0, LimitationOf(d.Media), change is not null);
        }).ToList());
        Command.Requery();
    }

    async Task ChooseAsync(DriveItem item)
    {
        var s = _main.Services;
        if (s.Dialogs.PickIcon(Loc.T("Ícone de {0}", $"{item.Name} ({item.Letter})"), IconCategory.Drive) is not { } icon) return;
        await _main.RunAsync(Loc.T("Aplicando"), _ => s.Engine.ApplyAsync(Loc.T("Unidade {0}", item.Letter), [s.Planner.Drive(item.Drive, icon, AllUsers)]), Loc.T("Ícone da unidade {0} alterado.", item.Letter));
    }
}
