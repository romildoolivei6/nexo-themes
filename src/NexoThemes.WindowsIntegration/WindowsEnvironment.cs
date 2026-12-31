using System.Runtime.InteropServices;
using NexoThemes.Core.Abstractions;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;
using NexoThemes.WindowsIntegration.Native;
using NexoThemes.WindowsIntegration.Providers;

namespace NexoThemes.WindowsIntegration;

public sealed class WindowsEnvironment(IImageRenderer renderer) : IWindowsEnvironment
{
    static readonly (string Slot, string Label, Guid Id)[] Known =
    [
        ("folder.documents", "Documentos", new("FDD39AD0-238F-46AF-ADB4-6C85480369C7")),
        ("folder.downloads", "Downloads", new("374DE290-123F-4565-9164-39C4925E467B")),
        ("folder.pictures", "Imagens", new("33E28130-4E1E-4676-835A-98395C3BC3BB")),
        ("folder.music", "Músicas", new("4BD8D571-6D19-48D3-BE97-422220080E43")),
        ("folder.videos", "Vídeos", new("18989B1D-99B5-455B-841C-AB7C74E4DDFC")),
        ("folder.desktop", "Área de Trabalho", new("B4BFCC3A-DB2C-424C-B029-7FE99A87C641")),
    ];

    public WindowsVersionInfo Version { get; } = DetectVersion();

    static WindowsVersionInfo DetectVersion()
    {
        var build = Environment.OSVersion.Version.Build;
        var eleven = build >= 22000;
        return new(build, eleven, $"Windows {(eleven ? 11 : 10)} ({build})");
    }

    public IReadOnlyList<KnownFolderInfo> KnownFolders() =>
        [.. Known.Select(k => (k, Path: Shell.KnownFolder(k.Id))).Where(x => x.Path is not null && Directory.Exists(x.Path))
            .Select(x => new KnownFolderInfo(x.k.Slot, Loc.T(x.k.Label), x.Path!))];

    public IReadOnlyList<DriveDescription> Drives()
    {
        var system = Path.GetPathRoot(Environment.SystemDirectory)?[..1] ?? "C";
        var list = new List<DriveDescription>();
        foreach (var d in DriveInfo.GetDrives())
        {
            var letter = d.Name[..1].ToUpperInvariant();
            var media = d.DriveType switch
            {
                DriveType.Network => DriveMedia.Network,
                DriveType.CDRom => DriveMedia.Optical,
                DriveType.Removable => DriveMedia.Usb,
                DriveType.Fixed when letter.Equals(system, StringComparison.OrdinalIgnoreCase) => DriveMedia.System,
                DriveType.Fixed => DetectFixed(letter),
                _ => DriveMedia.Unknown,
            };
            // IsReady em rede desconectada pode demorar; a tela chama este método fora da thread de interface.
            var ready = d.IsReady;
            string name = "";
            long total = 0, free = 0;
            if (ready)
                try { name = d.VolumeLabel; total = d.TotalSize; free = d.TotalFreeSpace; }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ready = false; }
            list.Add(new(letter, name.Length > 0 ? name : DefaultName(media), media, total, free, ready));
        }
        return list;
    }

    static string DefaultName(DriveMedia m) => m switch
    {
        DriveMedia.Usb => Loc.T("Unidade USB"),
        DriveMedia.Network => Loc.T("Unidade de rede"),
        DriveMedia.Optical => Loc.T("Unidade óptica"),
        _ => Loc.T("Disco Local"),
    };

    /// <summary>Consulta o barramento e a existência de busca mecânica. Acesso zero: não exige administrador.</summary>
    static DriveMedia DetectFixed(string letter)
    {
        using var h = NativeMethods.CreateFile($@"\\.\{letter}:", 0, 3, 0, 3, 0, 0);
        if (h.IsInvalid) return DriveMedia.Hdd;
        var buffer = new byte[1024];
        var query = new NativeMethods.STORAGE_PROPERTY_QUERY { PropertyId = 0 };
        var size = Marshal.SizeOf<NativeMethods.STORAGE_PROPERTY_QUERY>();
        if (NativeMethods.DeviceIoControl(h, NativeMethods.IOCTL_STORAGE_QUERY_PROPERTY, ref query, size, buffer, buffer.Length, out var n, 0) && n >= 32)
        {
            var bus = BitConverter.ToInt32(buffer, 28);
            if (bus is 7 or 4) return DriveMedia.External; // USB ou FireWire
            if (bus == 17) return DriveMedia.Ssd;          // NVMe
        }
        query.PropertyId = 7; // StorageDeviceSeekPenaltyProperty
        if (NativeMethods.DeviceIoControl(h, NativeMethods.IOCTL_STORAGE_QUERY_PROPERTY, ref query, size, buffer, buffer.Length, out n, 0) && n >= 9)
            return buffer[8] == 0 ? DriveMedia.Ssd : DriveMedia.Hdd;
        return DriveMedia.Hdd;
    }

    public IReadOnlyList<ShortcutInfo> DesktopShortcuts()
    {
        var list = new List<ShortcutInfo>();
        void Add(string? folder, bool writable)
        {
            if (folder is null || !Directory.Exists(folder)) return;
            foreach (var f in Directory.EnumerateFiles(folder))
                if (Path.GetExtension(f).ToLowerInvariant() is ".lnk" or ".url")
                    list.Add(new(f, Path.GetFileNameWithoutExtension(f), writable));
        }
        Add(Shell.KnownFolder(Known[^1].Id), true);
        // Área de trabalho pública: alterar exigiria administrador e afetaria os outros usuários.
        Add(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), false);
        return [.. list.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    public IReadOnlyList<MonitorInfo> Monitors() => WallpaperProvider.Monitors();
    public AppearanceSettings CurrentAppearance() => AppearanceProvider.Read();
    public WallpaperState CurrentWallpaper() => WallpaperProvider.Read();
    public Dictionary<string, string> CurrentCursors() => CursorProvider.Read();
    public string? FolderRestriction(string path) => FolderRules.Restriction(path);

    public byte[]? ShellIconPng(string pathOrSystemKey, int size)
    {
        var name = SystemIconProvider.Clsids.TryGetValue(pathOrSystemKey, out var clsid) ? "::" + clsid : pathOrSystemKey;
        if (Shell.ItemImage(name, size) is not var (w, h, bgra)) return null;
        var opaque = true;
        for (var i = 3; i < bgra.Length && opaque; i += 4) opaque = bgra[i] == 0;
        var rgba = new byte[bgra.Length];
        for (var i = 0; i < bgra.Length; i += 4)
        {
            // O Shell devolve alfa pré-multiplicado; ícones antigos vêm sem canal alfa.
            int a = opaque ? 255 : bgra[i + 3];
            byte Un(byte v) => a == 0 ? (byte)0 : (byte)Math.Min(255, v * 255 / a);
            (rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]) = (Un(bgra[i + 2]), Un(bgra[i + 1]), Un(bgra[i]), (byte)a);
        }
        return renderer.EncodePng(new RasterImage(w, h, rgba));
    }

    /// <summary>Caminho do ícone que o Explorador resolve hoje; usado nos testes de integração.</summary>
    public static (string File, int Index) ResolvedIcon(string path) => Shell.IconLocation(path);
}
