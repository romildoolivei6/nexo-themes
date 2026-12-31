using System.IO.Compression;
using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;

namespace NexoThemes.Backup;

/// <summary>Cópia de segurança da biblioteca do usuário em um único arquivo .nexobackup (ZIP).</summary>
public static class LibraryArchive
{
    const string Marker = "nexo-backup.txt";
    const long MaxTotal = 8L * 1024 * 1024 * 1024;
    static readonly HashSet<string> Allowed = new(StringComparer.OrdinalIgnoreCase)
        { ".json", ".ico", ".png", ".jpg", ".jpeg", ".bmp", ".cur", ".ani", ".db", ".txt" };

    public static void Create(string library, string target)
    {
        var tmp = target + ".tmp";
        File.Delete(tmp);
        try
        {
            using (var zip = ZipFile.Open(tmp, ZipArchiveMode.Create))
            {
                using (var w = new StreamWriter(zip.CreateEntry(Marker).Open())) w.Write($"Nexo Themes {AppInfo.VersionText}");
                foreach (var file in Directory.EnumerateFiles(library, "*", SearchOption.AllDirectories))
                {
                    if (!Allowed.Contains(Path.GetExtension(file))) continue;
                    var entry = zip.CreateEntry(Path.GetRelativePath(library, file).Replace('\\', '/'), CompressionLevel.Fastest);
                    // O índice SQLite pode estar aberto pelo próprio aplicativo.
                    using var source = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    using var dest = entry.Open();
                    source.CopyTo(dest);
                }
            }
            File.Move(tmp, target, overwrite: true);
        }
        finally { File.Delete(tmp); }
    }

    /// <summary>Extrai para uma pasta vazia, validando cada caminho antes de gravar.</summary>
    public static void Extract(string archive, string emptyTarget)
    {
        using var zip = ZipFile.OpenRead(archive);
        if (zip.GetEntry(Marker) is null) throw new NexoException(Loc.T("Este arquivo não é um backup do Nexo Themes."));
        long total = 0;
        foreach (var e in zip.Entries)
        {
            if (e.FullName == Marker || e.FullName.EndsWith('/')) continue;
            var target = Path.GetFullPath(Path.Combine(emptyTarget, e.FullName));
            if (!FileUtil.IsInside(target, emptyTarget) || e.FullName.Contains(':') || !Allowed.Contains(Path.GetExtension(e.FullName)))
                throw new NexoException(Loc.T("O backup contém um arquivo não permitido: {0}", e.FullName));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using var source = e.Open();
            using var dest = new FileStream(target, FileMode.CreateNew);
            var buffer = new byte[81920];
            for (int n; (n = source.Read(buffer)) > 0;)
            {
                if ((total += n) > MaxTotal) throw new NexoException(Loc.T("O backup é grande demais."));
                dest.Write(buffer, 0, n);
            }
        }
    }
}
