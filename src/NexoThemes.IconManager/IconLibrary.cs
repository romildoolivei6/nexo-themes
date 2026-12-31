using NexoThemes.Core.Abstractions;
using NexoThemes.Core.Common;
using NexoThemes.Core.Models;
using NexoThemes.Infrastructure;
using NexoThemes.Infrastructure.Data;

namespace NexoThemes.IconManager;

/// <summary>Biblioteca de ícones: os que vêm nos temas e os importados ou criados pelo usuário.</summary>
public sealed class IconLibrary(AppPaths paths, Func<LibraryIndex> index, IconFactory factory, IImageRenderer renderer)
{
    const string Kind = "icon";
    public const string ImportedCategory = "Importados";
    public const string CreatedCategory = "Criados";

    public IReadOnlyList<LibraryIcon> Imported()
    {
        var fav = index().Favorites(Kind);
        return [.. index().Items(Kind)
            .Select(i => new LibraryIcon(i.Id, i.Name, i.Group, i.Style, Rgb.TryParse(i.Color, out var c) ? c : default, Path.Combine(paths.UserIcons, i.File), true, fav.Contains(i.Id)))
            .Where(i => File.Exists(i.Path))];
    }

    public LibraryIcon Import(string file) => Add(factory.FromFile(file), Path.GetFileNameWithoutExtension(file), ImportedCategory, "");

    public LibraryIcon Add(byte[] ico, string name, string category, string style, Rgb? color = null)
    {
        var id = "u-" + FileUtil.Sha256(ico)[..20];
        var file = id + ".ico";
        FileUtil.WriteAtomic(Path.Combine(paths.UserIcons, file), ico);
        var c = color ?? renderer.DominantColor(factory.PreviewPng(ico, 64));
        index().Save(new(id, Kind, name, category, style, c.ToHex(), file, 256, 256));
        return new(id, name, category, style, c, Path.Combine(paths.UserIcons, file), true, index().Favorites(Kind).Contains(id));
    }

    public void Remove(LibraryIcon icon)
    {
        if (!icon.Imported) return;
        index().Remove(Kind, icon.Id);
        File.Delete(icon.Path);
    }

    public HashSet<string> Favorites() => index().Favorites(Kind);
    public void SetFavorite(string id, bool on) => index().SetFavorite(Kind, id, on);
}
