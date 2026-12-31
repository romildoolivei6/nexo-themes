using System.Diagnostics;
using System.Runtime.InteropServices;
using NexoThemes.Core.Abstractions;
using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;
using NexoThemes.WindowsIntegration.Native;

namespace NexoThemes.WindowsIntegration.Providers;

/// <summary>Papel de parede pela interface IDesktopWallpaper: por monitor, posição e apresentação de slides.</summary>
public sealed class WallpaperProvider(string originalsFolder) : IChangeProvider
{
    public const string Key = "desktop";
    const int StateSlideshow = 0x2, ShuffleOption = 0x1;
    const long MaxCopy = 200L * 1024 * 1024;

    public string Kind => ChangeKinds.Wallpaper;

    static T Use<T>(Func<IDesktopWallpaper, T> action)
    {
        var dw = (IDesktopWallpaper)new DesktopWallpaperClass();
        try { return action(dw); }
        finally { Marshal.FinalReleaseComObject(dw); }
    }

    public static WallpaperState Read() => Use(dw =>
    {
        var s = new WallpaperState();
        dw.GetPosition(out var pos);
        dw.GetBackgroundColor(out var color);
        s.Position = (WallpaperPosition)pos;
        s.BackgroundColor = color;
        foreach (var id in MonitorIds(dw))
            s.Monitors.Add(new(id, dw.GetWallpaper(id, out var p) == 0 ? Shell.TakeString(p) ?? "" : ""));
        if (dw.GetStatus(out var status) == 0 && (status & StateSlideshow) != 0 && dw.GetSlideshow(out var array) == 0 && array is not null)
        {
            s.Slideshow = true;
            s.SlideshowImages = Paths(array);
            if (dw.GetSlideshowOptions(out var options, out var tick) == 0)
            {
                s.SlideshowShuffle = (options & ShuffleOption) != 0;
                s.SlideshowIntervalMs = tick;
            }
        }
        return s;
    });

    /// <summary>Somente monitores ligados: os desconectados não têm retângulo.</summary>
    static List<string> MonitorIds(IDesktopWallpaper dw)
    {
        var list = new List<string>();
        dw.GetMonitorDevicePathCount(out var count);
        for (uint i = 0; i < count; i++)
            if (dw.GetMonitorDevicePathAt(i, out var p) == 0 && Shell.TakeString(p) is { Length: > 0 } id && dw.GetMonitorRECT(id, out var r) == 0 && r.Right > r.Left)
                list.Add(id);
        return list;
    }

    public static IReadOnlyList<MonitorInfo> Monitors() => Use(dw => MonitorIds(dw).Select((id, i) =>
    {
        dw.GetMonitorRECT(id, out var r);
        var path = dw.GetWallpaper(id, out var p) == 0 ? Shell.TakeString(p) : null;
        return new MonitorInfo(id, Loc.T("Monitor {0}", i + 1), r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, path);
    }).ToList());

    static List<string> Paths(IShellItemArray array)
    {
        var list = new List<string>();
        array.GetCount(out var n);
        for (uint i = 0; i < n; i++)
        {
            array.GetItemAt(i, out var item);
            if (item.GetDisplayName(0x80058000 /* caminho no disco */, out var p) == 0 && Shell.TakeString(p) is { } path) list.Add(path);
            Marshal.ReleaseComObject(item);
        }
        return list;
    }

    public string Capture(string key)
    {
        var s = Read();
        // O Windows regrava TranscodedWallpaper a cada troca; sem uma cópia, o papel de parede original se perderia.
        s.Copies = [];
        foreach (var path in s.Monitors.Select(m => m.Path).Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var info = new FileInfo(path);
            if (info.Length > MaxCopy) continue;
            var ext = info.Extension.Length is > 0 and <= 5 ? info.Extension : ".jpg";
            var copy = Path.Combine(originalsFolder, FileUtil.Sha256File(path)[..24] + ext);
            Directory.CreateDirectory(originalsFolder);
            if (!File.Exists(copy)) File.Copy(path, copy);
            s.Copies[path] = copy;
        }
        return Json.Write(s);
    }

    public void Apply(string key, string desired)
    {
        var s = Json.Read<WallpaperState>(desired);
        foreach (var p in s.Slideshow ? s.SlideshowImages : s.Monitors.Select(m => m.Path))
            if (!File.Exists(p)) throw new NexoException(Loc.T("A imagem não foi encontrada: {0}", Path.GetFileName(p)));
        Write(s);
    }

    static void Write(WallpaperState s)
    {
        Send(s);
        // O Explorador troca a imagem em segundo plano. Ler antes disso registraria o estado antigo como se fosse o novo.
        for (var wait = Stopwatch.StartNew(); wait.ElapsedMilliseconds < 6000 && !Reached(s, Read()); ) Thread.Sleep(60);
    }

    static bool Reached(WallpaperState wanted, WallpaperState now)
    {
        if (wanted.Slideshow) return now.Slideshow && now.SlideshowImages.Count == wanted.SlideshowImages.Count;
        if (now.Slideshow) return false;
        var single = wanted.Monitors.Count == 1 && wanted.Monitors[0].MonitorId.Length == 0 ? wanted.Monitors[0].Path : null;
        return now.Monitors.All(m => (single ?? wanted.Monitors.FirstOrDefault(w => w.MonitorId == m.MonitorId)?.Path ?? m.Path).Equals(m.Path, StringComparison.OrdinalIgnoreCase));
    }

    static void Send(WallpaperState s) => Use(dw =>
    {
        dw.SetBackgroundColor(s.BackgroundColor);
        if (s.Slideshow && s.SlideshowImages.Count > 0)
        {
            SetSlideshow(dw, s);
            return 0;
        }
        var present = MonitorIds(dw);
        dw.SetPosition((int)s.Position);
        var single = s.Monitors.Count == 1 && s.Monitors[0].MonitorId.Length == 0;
        if (single) dw.SetWallpaper(null, s.Monitors[0].Path);
        else if (s.Monitors.All(m => m.Path.Length == 0)) // apenas cor sólida
            NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETDESKWALLPAPER, 0, "", NativeMethods.SPIF_UPDATEINIFILE | NativeMethods.SPIF_SENDCHANGE);
        else
            foreach (var m in s.Monitors.Where(m => m.Path.Length > 0 && present.Contains(m.MonitorId))) dw.SetWallpaper(m.MonitorId, m.Path);
        return 0;
    });

    static void SetSlideshow(IDesktopWallpaper dw, WallpaperState s)
    {
        var pidls = new List<nint>();
        IShellItemArray? array = null;
        try
        {
            foreach (var path in s.SlideshowImages)
                if (NativeMethods.SHParseDisplayName(path, 0, out var pidl, 0, out _) == 0) pidls.Add(pidl);
            if (pidls.Count == 0) throw new NexoException(Loc.T("Nenhuma imagem da apresentação foi encontrada."));
            Marshal.ThrowExceptionForHR(NativeMethods.SHCreateShellItemArrayFromIDLists((uint)pidls.Count, [.. pidls], out array));
            dw.SetPosition((int)s.Position);
            dw.SetSlideshow(array);
            dw.SetSlideshowOptions(s.SlideshowShuffle ? ShuffleOption : 0, Math.Max(60_000, s.SlideshowIntervalMs));
        }
        finally
        {
            foreach (var p in pidls) Marshal.FreeCoTaskMem(p);
            if (array is not null) Marshal.ReleaseComObject(array);
        }
    }

    static bool Same(WallpaperState a, WallpaperState b)
    {
        if (a.Slideshow != b.Slideshow) return false;
        if (a.Slideshow) return a.SlideshowImages.SequenceEqual(b.SlideshowImages, StringComparer.OrdinalIgnoreCase);
        return a.Monitors.All(m => b.Monitors.FirstOrDefault(x => x.MonitorId == m.MonitorId) is not { } o
            || o.Path.Equals(m.Path, StringComparison.OrdinalIgnoreCase));
    }

    public RestoreOutcome Restore(string key, string original, string? applied, bool force)
    {
        var before = Json.Read<WallpaperState>(original);
        if (!force && applied is not null && !Same(Json.Read<WallpaperState>(applied), Read())) return RestoreOutcome.KeptExternalChange;

        string Available(string path) =>
            // A cópia tem prioridade quando o original é o arquivo temporário que o Windows reescreve.
            path.Length == 0 ? "" : before.Copies?.TryGetValue(path, out var copy) == true && File.Exists(copy) && (!File.Exists(path) || path.Contains(@"\Microsoft\Windows\Themes\", StringComparison.OrdinalIgnoreCase)) ? copy
            : File.Exists(path) ? path : "";

        before.Monitors = [.. before.Monitors.Select(m => m with { Path = Available(m.Path) })];
        before.SlideshowImages = [.. before.SlideshowImages.Where(p => File.Exists(p) || Directory.Exists(p))];
        if (before.SlideshowImages.Count == 0) before.Slideshow = false;
        Write(before);
        return RestoreOutcome.Restored;
    }

    public void NotifyShell(IReadOnlyCollection<string> keys) { }
}
