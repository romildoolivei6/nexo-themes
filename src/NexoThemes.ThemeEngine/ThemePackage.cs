using System.IO.Compression;
using System.Text;
using System.Text.Json;
using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;
using NexoThemes.IconManager;

namespace NexoThemes.ThemeEngine;

/// <summary>
/// Formato .nexotheme: ZIP com manifest.json e recursos. Ver docs/FORMATO-NEXOTHEME.md.
/// O leitor trata todo pacote como hostil: nada é gravado fora da pasta temporária e nada é usado antes de validado.
/// </summary>
public static class ThemePackage
{
    public const string Extension = ".nexotheme";
    public const string ManifestName = "manifest.json";
    public const int MaxEntries = 400;
    public const long MaxPackage = 300L * 1024 * 1024;
    public const long MaxTotal = 600L * 1024 * 1024;
    public const long MaxManifest = 1024 * 1024;
    public const int MaxRatio = 200;

    /// <summary>Extensões aceitas e tamanho máximo de cada uma. Não há formato executável nem de script.</summary>
    static readonly Dictionary<string, long> Allowed = new()
    {
        [".ico"] = 8L << 20, [".cur"] = 8L << 20, [".ani"] = 24L << 20, [".png"] = 80L << 20, [".jpg"] = 80L << 20,
        [".jpeg"] = 80L << 20, [".bmp"] = 160L << 20, [".webp"] = 80L << 20, [".txt"] = 1L << 20,
    };

    static NexoException Fail(string message, params object?[] args) => new(Loc.T(message, args));

    // ---- escrita ----------------------------------------------------------

    public static void Export(Theme theme, string target)
    {
        var m = Portable(theme, out var files);
        var tmp = target + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp";
        try
        {
            using (var zip = ZipFile.Open(tmp, ZipArchiveMode.Create))
            {
                m.Files = [];
                foreach (var (relative, source) in files)
                {
                    var data = File.ReadAllBytes(source);
                    m.Files.Add(new() { Path = relative, Size = data.Length, Sha256 = FileUtil.Sha256(data) });
                    var level = Path.GetExtension(relative) is ".jpg" or ".png" or ".webp" ? CompressionLevel.NoCompression : CompressionLevel.Optimal;
                    using var s = zip.CreateEntry(relative, level).Open();
                    s.Write(data);
                }
                using var ms = zip.CreateEntry(ManifestName).Open();
                ms.Write(JsonSerializer.SerializeToUtf8Bytes(m, Json.Options));
            }
            File.Move(tmp, target, overwrite: true);
        }
        finally { File.Delete(tmp); }
    }

    /// <summary>Manifesto só com caminhos relativos e a lista de arquivos que ele usa.</summary>
    internal static ThemeManifest Portable(Theme theme, out Dictionary<string, string> files)
    {
        var m = theme.Manifest.Clone();
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string? Take(string? value, string folder, string name)
        {
            if (string.IsNullOrEmpty(value)) return null;
            var source = theme.Resolve(value);
            if (!File.Exists(source)) return null;
            var ext = Path.GetExtension(source).ToLowerInvariant();
            var relative = $"{folder}{name}{ext}";
            map[relative] = source;
            return relative;
        }
        m.Cover = Take(m.Cover, "", "cover");
        m.Icons = m.Icons.Select(i => (i.Key, Path: Take(i.Value, "icons/", i.Key))).Where(i => i.Path is not null).ToDictionary(i => i.Key, i => i.Path!);
        m.Wallpapers = [.. m.Wallpapers.Select((w, i) => Take(w, "wallpapers/", $"{i + 1:00}")).OfType<string>()];
        if (m.Cursors is { } c)
            c.Files = c.Files.Select(i => (i.Key, Path: Take(i.Value, "cursors/", i.Key.ToLowerInvariant()))).Where(i => i.Path is not null).ToDictionary(i => i.Key, i => i.Path!);
        // Quem abrir em uma versão anterior recebe o aviso certo, e não "ícone desconhecido".
        if (m.Icons.Keys.Any(IconSlots.AddedIn11.Contains) && (!Version.TryParse(m.MinAppVersion, out var min) || min < new Version(1, 1, 0))) m.MinAppVersion = "1.1.0";
        files = map;
        return m;
    }

    // ---- leitura ----------------------------------------------------------

    /// <summary>Valida e extrai para uma pasta nova dentro de <paramref name="workFolder"/>. Em caso de erro, não deixa resíduos.</summary>
    public static Theme Extract(string package, string workFolder)
    {
        var info = new FileInfo(package);
        if (!info.Exists) throw Fail("O arquivo não foi encontrado.");
        if (info.Length > MaxPackage) throw Fail("O pacote é grande demais.");
        var target = Path.Combine(workFolder, "importar-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(target);
        try
        {
            using var zip = ZipFile.OpenRead(package);
            var manifest = ReadManifest(zip);
            CheckManifest(manifest);
            ExtractFiles(zip, manifest, target);
            manifest.Files = null;
            WriteManifest(manifest, target);
            return new() { Manifest = manifest, Directory = target, Origin = ThemeOrigin.User };
        }
        catch (Exception e)
        {
            try { Directory.Delete(target, recursive: true); } catch (IOException) { }
            if (e is InvalidDataException) throw new NexoException(Loc.T("O arquivo não é um pacote .nexotheme válido."), e);
            throw;
        }
    }

    internal static void WriteManifest(ThemeManifest m, string folder) =>
        FileUtil.WriteAtomic(Path.Combine(folder, ManifestName), JsonSerializer.SerializeToUtf8Bytes(m, Json.Options));

    static ThemeManifest ReadManifest(ZipArchive zip)
    {
        if (zip.Entries.Count > MaxEntries) throw Fail("O pacote tem arquivos demais.");
        var entries = zip.Entries.Where(e => e.FullName == ManifestName).ToList();
        if (entries.Count != 1) throw Fail("O arquivo não é um pacote .nexotheme válido.");
        using var s = entries[0].Open();
        var data = ReadLimited(s, MaxManifest);
        try
        {
            using (var doc = JsonDocument.Parse(data, new() { MaxDepth = 24 }))
            {
                // A versão é lida antes do resto, para que formatos futuros gerem a mensagem certa.
                if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("formatVersion", out var v) || !v.TryGetInt32(out var version) || version < 1)
                    throw Fail("O arquivo não é um pacote .nexotheme válido.");
                if (version > ThemeManifest.CurrentFormat) throw Fail("Este tema foi feito para uma versão mais nova do Nexo Themes.");
            }
            return JsonSerializer.Deserialize<ThemeManifest>(data, Json.Options) ?? throw Fail("O arquivo não é um pacote .nexotheme válido.");
        }
        catch (JsonException e) { throw new NexoException(Loc.T("O manifesto do tema está corrompido."), e); }
    }

    public static void CheckManifest(ThemeManifest m)
    {
        if (string.IsNullOrWhiteSpace(m.Name) || m.Name.Length > 80) throw Fail("O nome do tema é inválido.");
        if ((m.Description?.Length ?? 0) > 2000 || (m.Author?.Length ?? 0) > 120) throw Fail("O manifesto do tema está corrompido.");
        if (Version.TryParse(m.MinAppVersion, out var min) && min > AppInfo.Version) throw Fail("Este tema exige o Nexo Themes {0} ou mais novo.", m.MinAppVersion);
        // Coleções nulas vindas de um JSON malformado.
        m.Icons ??= []; m.Wallpapers ??= []; m.License ??= new(); m.Palette ??= new(); m.Description ??= ""; m.Author ??= "";
        if (m.Icons.Keys.FirstOrDefault(k => !IconSlots.Exists(k)) is { } slot) throw Fail("Tipo de ícone desconhecido no tema: {0}", slot);
        if (m.Cursors is { } c)
        {
            c.Files ??= [];
            if (c.Files.Keys.FirstOrDefault(k => !CursorRoles.Exists(k)) is { } role) throw Fail("Tipo de cursor desconhecido: {0}", role);
            c.Name = Clean(c.Name, m.Name);
        }
        if (!Enum.IsDefined(m.WallpaperPosition)) m.WallpaperPosition = WallpaperPosition.Fill;
        m.SlideshowMinutes = Math.Clamp(m.SlideshowMinutes, 1, 1440);
        if (!Art.ArtStyles.Exists(m.ArtStyle ?? "")) m.ArtStyle = "minimal";
        m.Name = Clean(m.Name, "Tema");
        if (m.License.Url is { } url && !(Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme is "https" or "http")) m.License.Url = null;

        foreach (var (path, kinds) in References(m))
        {
            CheckPath(path);
            if (!kinds.Contains(Path.GetExtension(path).ToLowerInvariant())) throw Fail("O tema usa um tipo de arquivo não permitido: {0}", path);
        }
    }

    /// <summary>Nome de esquema vai para o Registro: sem caracteres de controle nem vírgulas.</summary>
    static string Clean(string? s, string fallback)
    {
        var t = new string([.. (s ?? "").Where(ch => !char.IsControl(ch) && ch != ',')]).Trim();
        return t.Length == 0 ? fallback : t.Length > 80 ? t[..80] : t;
    }

    static readonly string[] Images = [".png", ".jpg", ".jpeg", ".bmp", ".webp"];
    static IEnumerable<(string Path, string[] Kinds)> References(ThemeManifest m)
    {
        if (m.Cover is { } cover) yield return (cover, Images);
        foreach (var i in m.Icons.Values) yield return (i, [".ico"]);
        foreach (var w in m.Wallpapers) yield return (w, Images);
        foreach (var c in m.Cursors?.Files.Values.AsEnumerable() ?? []) yield return (c, [".cur", ".ani"]);
    }

    /// <summary>Aceita somente caminhos relativos simples, válidos em qualquer pasta do Windows.</summary>
    public static void CheckPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Length > 180) throw Fail("O pacote contém um caminho inválido.");
        // Barras invertidas, dois-pontos (unidades e fluxos alternativos) e curingas nunca são legítimos aqui.
        if (path.Any(c => c < 32 || "\\:*?\"<>|".Contains(c)) || path.StartsWith('/')) throw Fail("O pacote contém um caminho inseguro: {0}", path);
        foreach (var part in path.Split('/'))
            if (part.Length == 0 || part is "." or ".." || part.EndsWith('.') || part.EndsWith(' ') || part.StartsWith(' ') || FileUtil.IsReserved(part))
                throw Fail("O pacote contém um caminho inseguro: {0}", path);
        if (path.Split('/').Length > 4) throw Fail("O pacote contém um caminho inválido.");
    }

    static void ExtractFiles(ZipArchive zip, ThemeManifest m, string target)
    {
        var declared = new Dictionary<string, PackageFile>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in m.Files ?? throw Fail("O pacote não traz a lista de verificação dos arquivos."))
            if (f is null || !declared.TryAdd(f.Path ?? "", f)) throw Fail("O manifesto do tema está corrompido.");

        long total = 0;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in zip.Entries)
        {
            if (e.FullName == ManifestName) continue;
            if (e.FullName.EndsWith('/') && e.Length == 0) continue; // apenas uma pasta
            CheckPath(e.FullName);
            // Bits altos = modo Unix; 0xA000 indica vínculo simbólico.
            if ((e.ExternalAttributes >> 16 & 0xF000) == 0xA000) throw Fail("O pacote contém um caminho inseguro: {0}", e.FullName);
            var ext = Path.GetExtension(e.FullName).ToLowerInvariant();
            if (!Allowed.TryGetValue(ext, out var limit)) throw Fail("O pacote contém um tipo de arquivo não permitido: {0}", e.FullName);
            if (!seen.Add(e.FullName)) throw Fail("O pacote contém arquivos repetidos.");
            if (!declared.TryGetValue(e.FullName, out var expected)) throw Fail("O pacote contém um arquivo não declarado: {0}", e.FullName);
            if (e.Length > limit || expected.Size > limit) throw Fail("Um arquivo do pacote é grande demais: {0}", e.FullName);
            if (e.CompressedLength > 0 && e.Length > 1 << 20 && e.Length / e.CompressedLength > MaxRatio) throw Fail("O pacote usa compactação suspeita e foi recusado.");

            byte[] data;
            // O tamanho declarado no ZIP pode mentir; a leitura para no limite real.
            using (var s = e.Open()) data = ReadLimited(s, limit);
            if ((total += data.LongLength) > MaxTotal) throw Fail("O pacote é grande demais.");
            if (data.LongLength != expected.Size || !FileUtil.Sha256(data).Equals(expected.Sha256, StringComparison.OrdinalIgnoreCase))
                throw Fail("Um arquivo do pacote foi alterado ou está corrompido: {0}", e.FullName);
            CheckContent(e.FullName, ext, data);

            var file = Path.GetFullPath(Path.Combine(target, e.FullName.Replace('/', Path.DirectorySeparatorChar)));
            if (!FileUtil.IsInside(file, target)) throw Fail("O pacote contém um caminho inseguro: {0}", e.FullName);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            using var o = new FileStream(file, FileMode.CreateNew);
            o.Write(data);
        }
        foreach (var f in declared.Keys) if (!seen.Contains(f)) throw Fail("Falta um arquivo no pacote: {0}", f);
        foreach (var (path, _) in References(m)) if (!seen.Contains(path)) throw Fail("Falta um arquivo no pacote: {0}", path);
    }

    /// <summary>O conteúdo precisa corresponder à extensão; a estrutura de ícones e cursores é conferida por inteiro.</summary>
    static void CheckContent(string name, string ext, byte[] data)
    {
        if (ext == ".txt")
        {
            try { new UTF8Encoding(false, throwOnInvalidBytes: true).GetCharCount(data); }
            catch (DecoderFallbackException) { throw Fail("O conteúdo não corresponde ao tipo do arquivo: {0}", name); }
            return;
        }
        if (ImageProbe.Detect(data) != (ext == ".jpeg" ? ".jpg" : ext)) throw Fail("O conteúdo não corresponde ao tipo do arquivo: {0}", name);
        switch (ext)
        {
            case ".ico": IcoCodec.ReadEntries(data, cursor: false); break;
            case ".cur": IcoCodec.ReadEntries(data, cursor: true); break;
            case ".ani": AniCodec.Decode(data); break;
            default: if (ImageProbe.Size(data) is null) throw Fail("Um arquivo do pacote é grande demais: {0}", name); break;
        }
    }

    static byte[] ReadLimited(Stream s, long limit)
    {
        using var ms = new MemoryStream();
        var buffer = new byte[81920];
        for (int n; (n = s.Read(buffer)) > 0;)
        {
            if (ms.Length + n > limit) throw Fail("O pacote usa compactação suspeita e foi recusado.");
            ms.Write(buffer, 0, n);
        }
        return ms.ToArray();
    }
}
