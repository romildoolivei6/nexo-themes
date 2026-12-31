using NexoThemes.Core.Common;

namespace NexoThemes.Infrastructure;

/// <summary>
/// Guarda uma cópia de tudo que o Windows passa a usar. O nome vem do conteúdo, então mover ou apagar
/// o arquivo de origem não quebra a personalização e o cache de ícones nunca mostra a versão antiga.
/// </summary>
public sealed class AppliedStore(AppPaths paths)
{
    public string Persist(string source) => Persist(File.ReadAllBytes(source), Path.GetExtension(source));

    public string Persist(byte[] data, string extension)
    {
        // O arquivo TranscodedWallpaper do Windows não tem extensão, mas é sempre JPG.
        extension = extension.Length == 0 ? ".jpg" : extension.ToLowerInvariant();
        var folder = extension switch { ".ico" => "Icones", ".cur" or ".ani" => "Cursores", _ => "Papeis de parede" };
        var target = Path.Combine(paths.Applied, folder, FileUtil.Sha256(data)[..24] + extension);
        if (!File.Exists(target)) FileUtil.WriteAtomic(target, data);
        return target;
    }

    /// <summary>Remove cópias que nenhum estado em vigor ou original menciona.</summary>
    public int CleanUnused(IReadOnlyCollection<string> referencedJson)
    {
        var removed = 0;
        if (!Directory.Exists(paths.Applied)) return 0;
        foreach (var f in Directory.EnumerateFiles(paths.Applied, "*", SearchOption.AllDirectories))
        {
            var name = Path.GetFileName(f);
            if (referencedJson.Any(j => j.Contains(name, StringComparison.OrdinalIgnoreCase))) continue;
            if (File.GetLastWriteTimeUtc(f) > DateTime.UtcNow.AddHours(-1)) continue;
            try { File.Delete(f); removed++; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        return removed;
    }
}
