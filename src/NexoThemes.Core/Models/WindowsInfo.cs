namespace NexoThemes.Core.Models;

public enum DriveMedia { System, Ssd, Hdd, External, Usb, Network, Optical, Unknown }

public sealed record DriveDescription(string Letter, string Name, DriveMedia Media, long TotalBytes, long FreeBytes, bool Ready)
{
    public string Root => Letter + ":\\";
}

public sealed record KnownFolderInfo(string Slot, string Label, string Path);
/// <summary>Item de nuvem na barra lateral do Explorador, como o OneDrive pessoal e o da empresa.</summary>
public sealed record CloudItem(string Key, string Name);
public sealed record ShortcutInfo(string Path, string Name, bool Writable);
public sealed record MonitorInfo(string Id, string Label, int X, int Y, int Width, int Height, string? Wallpaper);

public sealed record WindowsVersionInfo(int Build, bool IsWindows11, string DisplayName)
{
    public bool SupportsMica => Build >= 22000;
    /// <summary>Windows 10 versão 1809, a mais antiga com as opções de cor usadas aqui.</summary>
    public bool IsSupported => Build >= 17763;
}
