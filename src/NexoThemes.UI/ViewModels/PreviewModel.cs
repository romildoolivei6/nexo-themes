using NexoThemes.Core.Common;
using NexoThemes.Core.Models;
using NexoThemes.UI.Services;

namespace NexoThemes.UI.ViewModels;

/// <summary>Dados da miniatura de área de trabalho. Cada imagem é um caminho (string) ou um PNG em memória (byte[]).</summary>
public sealed class PreviewModel : ObservableObject
{
    public object? Wallpaper { get; init; }
    public WallpaperPosition Position { get; init; } = WallpaperPosition.Fill;
    public bool Dark { get; init; }
    public bool AppsDark { get; init; }
    public bool Transparency { get; init; } = true;
    public Rgb Accent { get; init; } = Rgb.Parse("#0078D4");
    public object? ThisPc { get; init; }
    public object? Bin { get; init; }
    public object? Documents { get; init; }
    public object? Downloads { get; init; }
    public object? Pictures { get; init; }
    public object? Music { get; init; }
    public object? Videos { get; init; }
    public object? Folder { get; init; }
    public object? Drive { get; init; }
    public object? Usb { get; init; }
    public object? Cursor { get; init; }

    /// <summary>Aparência atual do Windows, lida do próprio sistema. Chamar fora da thread de interface.</summary>
    public static PreviewModel FromWindows(AppServices s)
    {
        var look = s.Windows.CurrentAppearance();
        var known = s.Windows.KnownFolders().ToDictionary(k => k.Slot, k => k.Path);
        object? Icon(string slot) => known.TryGetValue(slot, out var p) ? s.Windows.ShellIconPng(p, 96) : null;
        WallpaperState wall;
        try { wall = s.Windows.CurrentWallpaper(); }
        catch (Exception e) { s.Log.Error("Leitura do papel de parede", e); wall = new(); }
        var cursors = s.Windows.CurrentCursors();
        var arrow = Environment.ExpandEnvironmentVariables(cursors.GetValueOrDefault("Arrow", ""));
        var system = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
        return new()
        {
            Wallpaper = wall.Monitors.Select(m => m.Path).FirstOrDefault(File.Exists), Position = wall.Position,
            Dark = look.System == AppearanceMode.Dark, AppsDark = look.Apps == AppearanceMode.Dark, Transparency = look.Transparency ?? true, Accent = look.Accent ?? Rgb.Parse("#0078D4"),
            ThisPc = s.Windows.ShellIconPng("thispc", 96), Bin = s.Windows.ShellIconPng("recycle", 96),
            Documents = Icon("folder.documents"), Downloads = Icon("folder.downloads"), Pictures = Icon("folder.pictures"), Music = Icon("folder.music"), Videos = Icon("folder.videos"),
            Folder = DefaultFolder(s), Drive = s.Windows.ShellIconPng(system, 96), Usb = null,
            Cursor = File.Exists(arrow) ? arrow : null,
        };
    }

    /// <summary>O Windows guarda o ícone padrão em memória por processo; depois de uma troca, vale o que foi aplicado.</summary>
    static object? DefaultFolder(AppServices s)
    {
        if (s.Engine.Journal.Current(ChangeKinds.AllFolders, "all") is { } c && Json.Read<IconRequest>(c.Desired).Icon is var icon && File.Exists(icon)) return icon;
        return s.Windows.ShellIconPng(s.Paths.Logs, 96);
    }

    /// <summary>Como o Windows ficaria: parte do estado atual e troca só os componentes escolhidos.</summary>
    public static PreviewModel FromTheme(Theme t, PreviewModel current, ThemeComponents c)
    {
        bool Has(ThemeComponents x) => c.HasFlag(x);
        object? F(string slot, object? now) => Has(ThemeComponents.Folders) ? t.IconPath(slot) ?? t.IconPath("folder.generic") ?? now : now;
        object? D(string slot, object? now) => Has(ThemeComponents.Drives) ? t.IconPath(slot) ?? now : now;
        object? S(string slot, object? now) => Has(ThemeComponents.System) ? t.IconPath(slot) ?? now : now;
        var a = Has(ThemeComponents.Colors) ? t.Manifest.Appearance : null;
        var wall = Has(ThemeComponents.Wallpaper) ? t.WallpaperPaths.FirstOrDefault() : null;
        var arrow = Has(ThemeComponents.Cursors) && t.Manifest.Cursors?.Files.GetValueOrDefault("Arrow") is { } file ? t.Resolve(file) : null;
        return new()
        {
            Wallpaper = wall ?? current.Wallpaper, Position = wall is null ? current.Position : t.Manifest.WallpaperPosition,
            Dark = a?.System is { } sys ? sys == AppearanceMode.Dark : current.Dark,
            AppsDark = a?.Apps is { } apps ? apps == AppearanceMode.Dark : current.AppsDark,
            Transparency = a?.Transparency ?? current.Transparency, Accent = a?.Accent ?? current.Accent,
            ThisPc = S("system.thispc", current.ThisPc), Bin = S("system.recycle.empty", current.Bin),
            Documents = F("folder.documents", current.Documents), Downloads = F("folder.downloads", current.Downloads), Pictures = F("folder.pictures", current.Pictures),
            Music = F("folder.music", current.Music), Videos = F("folder.videos", current.Videos),
            Folder = Has(ThemeComponents.AllFolders) ? t.IconPath("folder.generic") ?? current.Folder : current.Folder,
            Drive = D("drive.system", current.Drive), Usb = D("drive.usb", current.Usb),
            Cursor = arrow is not null && File.Exists(arrow) ? arrow : current.Cursor,
        };
    }
}
