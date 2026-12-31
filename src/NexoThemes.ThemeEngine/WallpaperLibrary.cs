using NexoThemes.Core.Abstractions;
using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;
using NexoThemes.IconManager;
using NexoThemes.Infrastructure;
using NexoThemes.Infrastructure.Data;
using NexoThemes.ThemeEngine.Art;

namespace NexoThemes.ThemeEngine;

/// <summary>Galeria de papéis de parede incluídos e importados, com coleções e favoritos.</summary>
public sealed class WallpaperLibrary(AppPaths paths, string assetsFolder, IImageRenderer renderer, Func<LibraryIndex> index)
{
    const string Kind = "wallpaper";
    public const string DefaultCollection = "Nexo Themes";
    public const string ImportedCollection = "Importados";

    public IReadOnlyList<LibraryWallpaper> All()
    {
        var fav = index().Favorites(Kind);
        var groups = index().Collections();
        string Group(string id, string fallback) => groups.GetValueOrDefault(id, fallback);
        var builtIn = BuiltInRecipes.All.Select(r => ("nexo-" + r.Id, r.Name, Path.Combine(assetsFolder, "wallpapers", r.Id + ".jpg")))
            .Where(x => File.Exists(x.Item3))
            .Select(x => new LibraryWallpaper(x.Item1, x.Name, Group(x.Item1, DefaultCollection), x.Item3, 3840, 2160, false, fav.Contains(x.Item1)));
        var user = index().Items(Kind).Select(i => new LibraryWallpaper(i.Id, i.Name, Group(i.Id, i.Group), Path.Combine(paths.UserWallpapers, i.File), i.Width, i.Height, true, fav.Contains(i.Id)))
            .Where(w => File.Exists(w.Path));
        return [.. user, .. builtIn];
    }

    /// <summary>JPG, PNG e BMP são copiados sem perda; WebP é convertido porque nem todo Windows 10 o aceita como papel de parede.</summary>
    public LibraryWallpaper Import(string file, string? collection = null)
    {
        var info = new FileInfo(file);
        if (!info.Exists || info.Length is 0 or > 200L * 1024 * 1024) throw new NexoException(Loc.T("O arquivo está vazio ou é grande demais: {0}", info.Name));
        var data = File.ReadAllBytes(file);
        var ext = ImageProbe.Detect(data);
        if (ext is not (".jpg" or ".png" or ".bmp" or ".webp")) throw new NexoException(Loc.T("Formato não suportado. Use JPG, PNG, BMP ou WebP."));
        var (w, h) = renderer.Measure(data); // decodifica de fato: um arquivo corrompido para aqui
        if (ext == ".webp") { data = renderer.Convert(data, ImageProbe.MaxSide, ImageProbe.MaxSide, jpeg: true, 95); ext = ".jpg"; }
        var id = "w-" + FileUtil.Sha256(data)[..20];
        FileUtil.WriteAtomic(Path.Combine(paths.UserWallpapers, id + ext), data);
        var name = Path.GetFileNameWithoutExtension(file);
        index().Save(new(id, Kind, name, collection ?? ImportedCollection, "", "", id + ext, w, h));
        if (collection is not null) index().SetCollection(id, collection);
        return new(id, name, collection ?? ImportedCollection, Path.Combine(paths.UserWallpapers, id + ext), w, h, true, false);
    }

    public void Remove(LibraryWallpaper w)
    {
        if (!w.Imported) return;
        index().Remove(Kind, w.Id);
        File.Delete(w.Path);
    }

    public void SetFavorite(string id, bool on) => index().SetFavorite(Kind, id, on);
    public void SetCollection(string id, string name) => index().SetCollection(id, name.Trim());
}

/// <summary>Conjuntos de cursores dos temas e os criados a partir de arquivos CUR e ANI.</summary>
public sealed class CursorLibrary(AppPaths paths, ThemeLibrary themes)
{
    const string SetFile = "conjunto.json";
    sealed record Stored(string Name, Dictionary<string, string> Files);

    public IReadOnlyList<CursorSet> BuiltIn() => [.. themes.BuiltIn().Select(themes.Materialize)
        .Select(t => new CursorSet(t.Id, t.Name, t.Manifest.Cursors!.Files.ToDictionary(f => f.Key, f => t.Resolve(f.Value)), false))];

    public IReadOnlyList<CursorSet> User()
    {
        var list = new List<CursorSet>();
        if (!Directory.Exists(paths.UserCursors)) return list;
        foreach (var dir in Directory.EnumerateDirectories(paths.UserCursors))
        {
            var file = Path.Combine(dir, SetFile);
            if (!File.Exists(file)) continue;
            try
            {
                var s = Json.Read<Stored>(File.ReadAllText(file));
                list.Add(new(Path.GetFileName(dir), s.Name, s.Files.Where(f => CursorRoles.Exists(f.Key))
                    .ToDictionary(f => f.Key, f => Path.Combine(dir, Path.GetFileName(f.Value))).Where(f => File.Exists(f.Value)).ToDictionary(), true));
            }
            catch (Exception e) when (e is IOException or System.Text.Json.JsonException) { }
        }
        return list;
    }

    public CursorSet Create(string name, IReadOnlyDictionary<string, string> files)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new NexoException(Loc.T("Dê um nome ao conjunto de cursores."));
        if (files.Count == 0) throw new NexoException(Loc.T("Escolha pelo menos um cursor."));
        var id = FileUtil.Slug(name) + "-" + Guid.NewGuid().ToString("N")[..6];
        var dir = Path.Combine(paths.UserCursors, id);
        var stored = new Dictionary<string, string>();
        var ready = files.ToDictionary(f => f.Key, f => (Data: Validate(f.Value), Ext: Path.GetExtension(f.Value).ToLowerInvariant()));
        foreach (var (role, f) in ready)
        {
            var target = role.ToLowerInvariant() + f.Ext;
            FileUtil.WriteAtomic(Path.Combine(dir, target), f.Data);
            stored[role] = target;
        }
        FileUtil.WriteAtomic(Path.Combine(dir, SetFile), System.Text.Encoding.UTF8.GetBytes(Json.Write(new Stored(name.Trim(), stored))));
        return new(id, name.Trim(), stored.ToDictionary(s => s.Key, s => Path.Combine(dir, s.Value)), true);
    }

    public static byte[] Validate(string file)
    {
        var info = new FileInfo(file);
        if (!info.Exists || info.Length is 0 or > 24 * 1024 * 1024) throw new NexoException(Loc.T("O arquivo está vazio ou é grande demais: {0}", info.Name));
        var data = File.ReadAllBytes(file);
        var ext = info.Extension.ToLowerInvariant();
        if (ext is not (".cur" or ".ani") || ImageProbe.Detect(data) != ext) throw new NexoException(Loc.T("Formato não suportado. Use CUR ou ANI."));
        if (ext == ".ani") AniCodec.Decode(data); else IcoCodec.ReadEntries(data, cursor: true);
        return data;
    }

    public void Delete(CursorSet set)
    {
        var dir = Path.Combine(paths.UserCursors, set.Id);
        if (set.Imported && set.Id.Length > 0 && Path.GetFileName(set.Id) == set.Id && Directory.Exists(dir)) Directory.Delete(dir, true);
    }

    static readonly (string Role, string[] Words)[] Hints =
    [
        ("AppStarting", ["appstarting", "working", "background", "segundo plano"]), ("Wait", ["wait", "busy", "ocupado", "loading"]),
        ("Help", ["help", "ajuda"]), ("Crosshair", ["cross", "precision", "precis"]), ("IBeam", ["beam", "text"]), ("NWPen", ["pen", "handwriting", "manuscrito"]),
        ("No", ["unavail", "forbidden", "indispon", "_no", "-no"]), ("SizeNS", ["sizens", "size_ns", "ns", "vert"]), ("SizeWE", ["sizewe", "size_we", "ew", "horz", "horiz"]),
        ("SizeNWSE", ["nwse", "dgn1", "diag1", "diagonal1"]), ("SizeNESW", ["nesw", "dgn2", "diag2", "diagonal2"]), ("SizeAll", ["sizeall", "move", "mover"]),
        ("UpArrow", ["up", "alternate", "alternativ"]), ("Hand", ["link", "hand", "vinculo"]), ("Pin", ["pin", "location"]), ("Person", ["person", "pessoa"]),
        ("Arrow", ["arrow", "normal", "default", "pointer", "seta", "select"]),
    ];

    /// <summary>Sugere o papel de cada arquivo pelo nome; o usuário pode corrigir na tela.</summary>
    public static Dictionary<string, string> GuessRoles(IEnumerable<string> files)
    {
        var map = new Dictionary<string, string>();
        foreach (var file in files)
        {
            var name = Path.GetFileNameWithoutExtension(file).ToLowerInvariant().Replace(" ", "");
            var role = Hints.OrderByDescending(h => h.Words.Max(w => name.Contains(w.Replace(" ", "")) ? w.Length : 0))
                .First() is var best && best.Words.Any(w => name.Contains(w.Replace(" ", ""))) ? best.Role : null;
            if (role is not null) map.TryAdd(role, file);
        }
        return map;
    }
}
