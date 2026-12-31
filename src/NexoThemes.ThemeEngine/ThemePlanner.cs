using NexoThemes.Core.Abstractions;
using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;
using NexoThemes.IconManager;
using NexoThemes.Infrastructure;
using NexoThemes.ThemeEngine.Art;

namespace NexoThemes.ThemeEngine;

/// <summary>
/// Traduz "aplicar isto" em pedidos de alteração. Só monta o plano e copia os arquivos;
/// quem altera o Windows é o PersonalizationEngine.
/// </summary>
public sealed class ThemePlanner(IWindowsEnvironment windows, AppliedStore store, IconFactory icons, IChangeJournal journal, AppPaths paths)
{
    public static string DriveSlot(DriveMedia m) => m switch
    {
        DriveMedia.System => "drive.system", DriveMedia.Ssd => "drive.ssd", DriveMedia.External => "drive.external",
        DriveMedia.Usb => "drive.usb", DriveMedia.Network => "drive.network", _ => "drive.hdd",
    };

    public static readonly (string Key, string Slot)[] SystemSlots =
        [("thispc", "system.thispc"), ("network", "system.network"), ("userfiles", "system.userfiles")];

    public List<ChangeRequest> Plan(Theme theme, ThemeComponents components, bool includeCustomFolders, bool drivesForAllUsers)
    {
        var list = new List<ChangeRequest>();
        var m = theme.Manifest;
        if (components.HasFlag(ThemeComponents.Folders)) list.AddRange(Folders(theme, includeCustomFolders));
        if (components.HasFlag(ThemeComponents.AllFolders) && theme.IconPath("folder.generic") is { } folder)
            foreach (var f in windows.OtherProfileFolders()) list.Add(Folder(f.Path, folder, f.Label));
        if (components.HasFlag(ThemeComponents.Drives))
            foreach (var d in windows.Drives().Where(d => d.Media != DriveMedia.Optical))
                if ((theme.IconPath(DriveSlot(d.Media)) ?? theme.IconPath("drive.hdd")) is { } icon) list.Add(Drive(d, icon, drivesForAllUsers));
        if (components.HasFlag(ThemeComponents.System)) list.AddRange(System(theme));
        if (components.HasFlag(ThemeComponents.Shortcuts) && m.ShortcutTiles)
            foreach (var s in windows.DesktopShortcuts().Where(s => s.Writable))
                if (ShortcutTile(s, m.ArtStyle, m.Palette) is { } r) list.Add(r);
        if (components.HasFlag(ThemeComponents.Wallpaper) && theme.WallpaperPaths.ToList() is { Count: > 0 } walls)
            list.Add(walls.Count == 1 ? Wallpaper(walls[0], m.WallpaperPosition, null) : Slideshow(walls, m.WallpaperPosition, m.SlideshowMinutes, false));
        if (components.HasFlag(ThemeComponents.Cursors) && m.Cursors is { Files.Count: > 0 } c)
            list.Add(Cursors(c.Name, c.Files.ToDictionary(f => f.Key, f => theme.Resolve(f.Value)).Where(f => File.Exists(f.Value)).ToDictionary()));
        if (components.HasFlag(ThemeComponents.Colors) && m.Appearance is { IsEmpty: false } a) list.Add(Appearance(a));
        // Por último: é o que abre a confirmação de administrador, e recusá-la não impede o resto.
        if (components.HasFlag(ThemeComponents.AllFolders) && theme.IconPath("folder.generic") is { } all) list.Add(AllFolders(all));
        return list;
    }

    IEnumerable<ChangeRequest> Folders(Theme theme, bool includeCustom)
    {
        var known = windows.KnownFolders();
        foreach (var f in known)
            if ((theme.IconPath(f.Slot) ?? theme.IconPath("folder.generic")) is { } icon) yield return Folder(f.Path, icon, f.Label);
        if (!includeCustom || theme.IconPath("folder.generic") is not { } generic) yield break;
        foreach (var c in journal.AllCurrent().Where(c => c.Kind == ChangeKinds.Folder && Directory.Exists(c.Key) && !known.Any(k => k.Path.Equals(c.Key, StringComparison.OrdinalIgnoreCase))))
            yield return Folder(c.Key, generic, c.Label);
    }

    IEnumerable<ChangeRequest> System(Theme theme)
    {
        foreach (var (key, slot) in SystemSlots)
            if (theme.IconPath(slot) is { } icon) yield return SystemIcon(key, new() { [""] = icon });
        var bin = new Dictionary<string, string>();
        if (theme.IconPath("system.recycle.empty") is { } empty) bin["empty"] = empty;
        if (theme.IconPath("system.recycle.full") is { } full) bin["full"] = full;
        if (bin.Count > 0) yield return SystemIcon("recycle", bin);
        foreach (var key in new[] { "home", "gallery" })
            if (windows.HasNavigationItem(key) && NewSlot(theme, "system." + key) is { } icon) yield return SystemIcon(key, new() { [""] = icon });
        if (NewSlot(theme, "system.cloud") is { } cloud)
            foreach (var c in windows.CloudItems()) yield return SystemIcon(c.Key, new() { [""] = cloud }, c.Name);
    }

    /// <summary>Temas feitos no 1.0 não têm estes ícones; eles são desenhados no estilo e nas cores do próprio tema.</summary>
    string? NewSlot(Theme theme, string slot)
    {
        if (theme.IconPath(slot) is { } ready) return ready;
        var m = theme.Manifest;
        if (!Version.TryParse(m.MinAppVersion, out var min) || min >= new Version(1, 1, 0) || !m.Icons.Keys.Any(k => k.StartsWith("system.", StringComparison.Ordinal))) return null;
        return store.Persist(icons.FromSvg(small => IconArt.Slot(slot, m.ArtStyle, m.Palette, small)), ".ico");
    }

    public ChangeRequest AllFolders(string icon) =>
        new(ChangeKinds.AllFolders, "all", Loc.T("Todas as pastas"), Json.Write(new IconRequest(store.Persist(icon))));

    public ChangeRequest Folder(string path, string icon, string? label = null)
    {
        path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        return new(ChangeKinds.Folder, path, label ?? Path.GetFileName(path), Json.Write(new IconRequest(store.Persist(icon))));
    }

    public ChangeRequest Drive(DriveDescription d, string icon, bool allUsers) =>
        new(allUsers ? ChangeKinds.DriveAllUsers : ChangeKinds.Drive, d.Letter, $"{d.Name} ({d.Letter}:)", Json.Write(new IconRequest(store.Persist(icon))));

    public ChangeRequest SystemIcon(string key, Dictionary<string, string> values, string? label = null) =>
        new(ChangeKinds.System, key, label ?? SystemLabel(key), Json.Write(new SystemIconRequest(values.ToDictionary(v => v.Key, v => store.Persist(v.Value)))));

    public static string SystemLabel(string key) => Loc.T(key switch
    {
        "thispc" => "Este Computador", "recycle" => "Lixeira", "network" => "Rede", "userfiles" => "Arquivos do usuário",
        "home" => "Início do Explorador", "gallery" => "Galeria", _ => key,
    });

    public ChangeRequest Shortcut(ShortcutInfo s, string icon) =>
        new(ChangeKinds.Shortcut, s.Path, s.Name, Json.Write(new IconRequest(store.Persist(icon))));

    public ChangeRequest? ShortcutTile(ShortcutInfo s, string style, ThemePalette palette)
    {
        if (OriginalShortcutImage(s) is not { } original) return null;
        var ico = icons.Compose(small => IconArt.Tile(style, palette, small), original);
        return new(ChangeKinds.Shortcut, s.Path, s.Name, Json.Write(new IconRequest(store.Persist(ico, ".ico"))));
    }

    /// <summary>
    /// Imagem do ícone de fábrica do atalho. Se ele já estiver personalizado, usa a imagem guardada na primeira vez,
    /// para não empilhar uma moldura sobre a outra.
    /// </summary>
    byte[]? OriginalShortcutImage(ShortcutInfo s)
    {
        var cache = Path.Combine(paths.Originals, "Atalhos", FileUtil.Sha256(global::System.Text.Encoding.UTF8.GetBytes(s.Path.ToUpperInvariant()))[..24] + ".png");
        if (journal.Baseline(ChangeKinds.Shortcut, s.Path) is not null) return File.Exists(cache) ? File.ReadAllBytes(cache) : null;
        if (windows.ShellIconPng(s.Path, 256) is not { } png) return null;
        FileUtil.WriteAtomic(cache, png);
        return png;
    }

    public ChangeRequest Wallpaper(string image, WallpaperPosition position, string? monitorId)
    {
        var file = store.Persist(image);
        var current = windows.CurrentWallpaper();
        var state = new WallpaperState { Position = position, BackgroundColor = current.BackgroundColor };
        if (monitorId is null) state.Monitors.Add(new("", file));
        else
        {
            // Trocar um monitor não pode mexer nos outros; se havia apresentação, eles ficam com a imagem atual.
            state.Monitors.AddRange(current.Monitors.Select(m => m.MonitorId == monitorId ? m with { Path = file }
                : m with { Path = m.Path.Length > 0 && File.Exists(m.Path) ? store.Persist(m.Path) : m.Path }));
        }
        return new(ChangeKinds.Wallpaper, "desktop", Loc.T("Papel de parede"), Json.Write(state));
    }

    public ChangeRequest Slideshow(IEnumerable<string> images, WallpaperPosition position, int minutes, bool shuffle) =>
        new(ChangeKinds.Wallpaper, "desktop", Loc.T("Apresentação de slides"), Json.Write(new WallpaperState
        {
            Position = position, BackgroundColor = windows.CurrentWallpaper().BackgroundColor, Slideshow = true, SlideshowShuffle = shuffle,
            SlideshowImages = [.. images.Select(store.Persist).Distinct()], SlideshowIntervalMs = (uint)Math.Clamp(minutes, 1, 1440) * 60_000,
        }));

    public ChangeRequest Cursors(string name, Dictionary<string, string> files) =>
        new(ChangeKinds.Cursors, "scheme", Loc.T("Cursores"), Json.Write(new CursorRequest(name, files.ToDictionary(f => f.Key, f => store.Persist(f.Value)))));

    public ChangeRequest Appearance(AppearanceSettings a) => new(ChangeKinds.Appearance, "colors", Loc.T("Cores do Windows"), Json.Write(a));
}
