using System.Text.Json;
using NexoThemes.Core.Abstractions;
using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;
using NexoThemes.IconManager;
using NexoThemes.Infrastructure;
using NexoThemes.Infrastructure.Data;
using NexoThemes.ThemeEngine.Art;

namespace NexoThemes.ThemeEngine;

/// <summary>Temas incluídos e do usuário: carregar, criar, duplicar, editar, excluir, importar e exportar.</summary>
public sealed class ThemeLibrary(AppPaths paths, string assetsFolder, IconFactory icons, IImageRenderer renderer, Func<LibraryIndex> index, ILog log)
{
    const string Kind = "theme";
    /// <summary>Aumente quando a arte mudar, para refazer o cache.</summary>
    const int ArtVersion = 1;

    readonly Lock _gate = new();
    readonly Dictionary<string, Theme> _builtIn = [];

    string CacheFolder(string id) => Path.Combine(paths.Cache, $"Temas-{ArtVersion}", id);

    public IReadOnlyList<ThemeRecipe> Recipes => BuiltInRecipes.All;

    /// <summary>Temas incluídos, sem gerar os ícones ainda. Rápido o bastante para a abertura do aplicativo.</summary>
    public IReadOnlyList<Theme> BuiltIn() => [.. BuiltInRecipes.All.Select(Describe)];

    Theme Describe(ThemeRecipe r)
    {
        lock (_gate)
        {
            if (_builtIn.TryGetValue(r.Id, out var t)) return t;
            var m = new ThemeManifest
            {
                Id = r.Id, Name = r.Name, Description = Loc.T(r.Description), Author = AppInfo.Name, ArtStyle = r.Id, Palette = r.Palette, ShortcutTiles = true,
                License = new() { Name = "CC BY 4.0", Url = "https://creativecommons.org/licenses/by/4.0/" },
                Cover = Path.Combine(assetsFolder, "covers", r.Id + ".jpg"),
                Wallpapers = [Path.Combine(assetsFolder, "wallpapers", r.Id + ".jpg")],
                Icons = IconSlots.All.ToDictionary(s => s.Id, s => $"icons/{s.Id}.ico"),
                Cursors = new() { Name = "Nexo " + r.Name, Files = CursorRoles.All.ToDictionary(c => c.Id, c => $"cursors/{c.Id.ToLowerInvariant()}{(CursorArt.IsAnimated(c.Id) ? ".ani" : ".cur")}") },
                Appearance = new() { Apps = r.Mode, System = r.Mode, Accent = r.Accent, Transparency = r.Transparency, AccentOnTitleBars = false, AccentOnTaskbar = false },
            };
            return _builtIn[r.Id] = new() { Manifest = m, Directory = CacheFolder(r.Id), Origin = ThemeOrigin.BuiltIn };
        }
    }

    readonly Dictionary<string, Lock> _materializing = [];

    /// <summary>Garante que ícones e cursores do tema incluído existam em disco. Pode ser chamado de qualquer thread de trabalho.</summary>
    public Theme Materialize(Theme theme)
    {
        if (theme.Origin != ThemeOrigin.BuiltIn) return theme;
        Lock gate;
        lock (_gate) gate = _materializing.TryGetValue(theme.Id, out var g) ? g : _materializing[theme.Id] = new();
        lock (gate)
        {
            var done = Path.Combine(theme.Directory, "pronto");
            if (File.Exists(done)) return theme;
            var m = theme.Manifest;
            foreach (var (slot, file) in m.Icons)
                FileUtil.WriteAtomic(theme.Resolve(file), icons.FromSvg(small => IconArt.Slot(slot, m.ArtStyle, m.Palette, small)));
            foreach (var (role, file) in m.Cursors!.Files)
                FileUtil.WriteAtomic(theme.Resolve(file), RenderCursor(role, m.ArtStyle, m.Palette));
            File.WriteAllText(done, AppInfo.VersionText);
            return theme;
        }
    }

    public byte[] RenderCursor(string role, string style, ThemePalette palette)
    {
        var hot = CursorArt.HotSpot(role);
        byte[] Frame(int f, int[] sizes)
        {
            var svg = CursorArt.Draw(role, style, palette, f);
            return IcoCodec.EncodeCursor(sizes.Select(s => renderer.RenderSvg(svg, s)), hot.X, hot.Y);
        }
        return CursorArt.IsAnimated(role)
            ? AniCodec.Encode([.. Enumerable.Range(0, CursorArt.AnimationFrames).Select(f => Frame(f, [32, 48, 64]))], 4)
            : Frame(0, IcoCodec.CursorSizes);
    }

    public IReadOnlyList<Theme> User()
    {
        var list = new List<Theme>();
        if (!Directory.Exists(paths.UserThemes)) return list;
        foreach (var dir in Directory.EnumerateDirectories(paths.UserThemes))
        {
            var file = Path.Combine(dir, ThemePackage.ManifestName);
            if (!File.Exists(file)) continue;
            try
            {
                var m = JsonSerializer.Deserialize<ThemeManifest>(File.ReadAllBytes(file), Json.Options)!;
                ThemePackage.CheckManifest(m);
                m.Id = Path.GetFileName(dir);
                list.Add(new() { Manifest = m, Directory = dir, Origin = ThemeOrigin.User });
            }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or NexoException) { log.Error($"Tema ignorado: {dir}", e); }
        }
        return [.. list.OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    public Theme? Find(string? id) => id is null ? null : BuiltIn().Concat(User()).FirstOrDefault(t => t.Id == id);

    string NewId(string name)
    {
        var slug = FileUtil.Slug(name);
        for (var n = 1; ; n++)
        {
            var id = n == 1 ? slug : $"{slug}-{n}";
            if (BuiltInRecipes.All.All(r => r.Id != id) && !Directory.Exists(Path.Combine(paths.UserThemes, id))) return id;
        }
    }

    /// <summary>
    /// Grava um tema do usuário. O manifesto pode apontar para arquivos em qualquer lugar;
    /// todos são copiados para a pasta do tema. Passe <paramref name="existingId"/> para substituir um tema já salvo.
    /// </summary>
    public Theme Save(ThemeManifest manifest, string sourceDirectory, string? existingId = null)
    {
        if (string.IsNullOrWhiteSpace(manifest.Name)) throw new NexoException(Loc.T("Dê um nome ao tema."));
        var source = new Theme { Manifest = manifest, Directory = sourceDirectory, Origin = ThemeOrigin.User };
        var m = ThemePackage.Portable(source, out var files);
        m.Files = null;
        m.Id = existingId ?? NewId(m.Name);
        m.FormatVersion = ThemeManifest.CurrentFormat;
        ThemePackage.CheckManifest(m);
        var target = Path.Combine(paths.UserThemes, m.Id);
        var staging = Path.Combine(paths.UserThemes, ".novo-" + Guid.NewGuid().ToString("N"));
        try
        {
            foreach (var (relative, file) in files)
            {
                var to = Path.Combine(staging, relative.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                File.Copy(file, to, overwrite: true);
            }
            ThemePackage.WriteManifest(m, staging);
            Swap(staging, target);
        }
        finally { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
        return new() { Manifest = m, Directory = target, Origin = ThemeOrigin.User };
    }

    /// <summary>Troca a pasta inteira: ou o tema antigo continua, ou o novo entra completo.</summary>
    static void Swap(string staging, string target)
    {
        if (!Directory.Exists(target)) { Directory.Move(staging, target); return; }
        var old = target + ".antigo-" + Guid.NewGuid().ToString("N")[..8];
        Directory.Move(target, old);
        try { Directory.Move(staging, target); }
        catch { Directory.Move(old, target); throw; }
        try { Directory.Delete(old, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { File.Delete(Path.Combine(old, ThemePackage.ManifestName)); }
    }

    public Theme Duplicate(Theme theme)
    {
        Materialize(theme);
        var m = theme.Manifest.Clone();
        var names = User().Select(t => t.Name).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        var name = Loc.T("{0} (cópia)", theme.Name);
        for (var n = 2; names.Contains(name); n++) name = Loc.T("{0} (cópia {1})", theme.Name, n);
        m.Name = name;
        m.CreatedAt = DateTimeOffset.UtcNow;
        return Save(m, theme.Directory);
    }

    public void Delete(Theme theme)
    {
        if (theme.Origin != ThemeOrigin.User || !FileUtil.IsInside(theme.Directory, paths.UserThemes) || Path.GetFullPath(theme.Directory) == Path.GetFullPath(paths.UserThemes)) return;
        Directory.Delete(theme.Directory, true);
        index().SetFavorite(Kind, theme.Id, false);
    }

    public void Export(Theme theme, string target) => ThemePackage.Export(Materialize(theme), target);

    public Theme Import(string package)
    {
        var extracted = ThemePackage.Extract(package, paths.Cache);
        try { return Save(extracted.Manifest, extracted.Directory); }
        finally { try { Directory.Delete(extracted.Directory, true); } catch (IOException) { } }
    }

    /// <summary>Capa recortada a partir de um papel de parede ou imagem qualquer.</summary>
    public string CreateCover(string image)
    {
        var data = renderer.Convert(File.ReadAllBytes(image), 960, 960, jpeg: true, 86);
        var file = Path.Combine(paths.Cache, "capa-" + FileUtil.Sha256(data)[..16] + ".jpg");
        FileUtil.WriteAtomic(file, data);
        return file;
    }

    public HashSet<string> Favorites() => index().Favorites(Kind);
    public void SetFavorite(string id, bool on) => index().SetFavorite(Kind, id, on);

    /// <summary>Ícones dos temas incluídos, para a biblioteca de ícones.</summary>
    public IEnumerable<LibraryIcon> BuiltInIcons(HashSet<string> favorites)
    {
        foreach (var t in BuiltIn())
        {
            Materialize(t);
            var color = t.Manifest.ArtStyle is "cyber" or "neon" ? t.Manifest.Palette.Accent : t.Manifest.Palette.Primary;
            foreach (var s in IconSlots.All)
            {
                var id = $"{t.Id}/{s.Id}";
                var category = s.Category switch { IconCategory.Folder => "Pastas", IconCategory.Drive => "Unidades", _ => "Sistema" };
                yield return new(id, Loc.T(s.Label), category, t.Name, color, t.Resolve(t.Manifest.Icons[s.Id]), false, favorites.Contains(id));
            }
        }
    }
}
