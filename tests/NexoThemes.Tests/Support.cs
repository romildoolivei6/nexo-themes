using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using NexoThemes.Backup;
using NexoThemes.Core.Abstractions;
using NexoThemes.Core.Common;
using NexoThemes.Core.Models;
using NexoThemes.IconManager;
using NexoThemes.Infrastructure;
using NexoThemes.Infrastructure.Data;
using NexoThemes.ThemeEngine;

namespace NexoThemes.Tests;

/// <summary>Pasta temporária com espaço, acento e caracteres especiais no caminho, apagada ao final.</summary>
public sealed class TempFolder : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"Nexo teste ção & [{Guid.NewGuid():N}]");
    public TempFolder() => Directory.CreateDirectory(Path);
    public string this[string name] => System.IO.Path.Combine(Path, name);
    public void Dispose()
    {
        try
        {
            foreach (var f in Directory.EnumerateFiles(Path, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
            Directory.Delete(Path, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}

public sealed class NullLog : ILog
{
    public void Info(string message) { }
    public void Error(string message, Exception? ex = null) { }
}

/// <summary>Provedor em memória que se comporta como os do Windows, com falhas sob encomenda.</summary>
public sealed class MemoryProvider(string kind) : IChangeProvider
{
    public Dictionary<string, string> Values { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> FailOnApply { get; } = [];
    /// <summary>Simula queda: a exceção foge do motor sem que ele possa desfazer.</summary>
    public string? CrashOn { get; set; }
    public int Notifications { get; private set; }
    public string Kind => kind;
    public string Capture(string key) => Values.GetValueOrDefault(key, "(nada)");
    public void Apply(string key, string desired)
    {
        if (FailOnApply.Contains(key)) { Values[key] = "pela metade"; throw new IOException("em uso"); }
        Values[key] = desired;
    }
    public RestoreOutcome Restore(string key, string original, string? applied, bool force)
    {
        if (!force && applied is not null && Capture(key) != applied) return RestoreOutcome.KeptExternalChange;
        if (original == "(nada)") Values.Remove(key); else Values[key] = original;
        return RestoreOutcome.Restored;
    }
    public void NotifyShell(IReadOnlyCollection<string> keys) => Notifications++;
}

public sealed class FakeWindows : IWindowsEnvironment
{
    public WindowsVersionInfo Version => new(26100, true, "Windows 11 (26100)");
    public List<KnownFolderInfo> Folders { get; } = [];
    public List<DriveDescription> DriveList { get; } = [new("C", "Sistema", DriveMedia.System, 100, 50, true), new("E", "Pen", DriveMedia.Usb, 10, 5, true), new("F", "DVD", DriveMedia.Optical, 0, 0, false)];
    public List<ShortcutInfo> Shortcuts { get; } = [];
    public WallpaperState Wallpaper { get; set; } = new() { Monitors = [new("M1", ""), new("M2", "")] };
    public byte[]? Icon { get; set; }
    public IReadOnlyList<KnownFolderInfo> KnownFolders() => Folders;
    public List<KnownFolderInfo> OtherFolders { get; } = [];
    public List<CloudItem> Clouds { get; } = [];
    public bool Windows11 { get; set; }
    public IReadOnlyList<KnownFolderInfo> OtherProfileFolders() => OtherFolders;
    public IReadOnlyList<CloudItem> CloudItems() => Clouds;
    public bool HasNavigationItem(string systemKey) => Windows11;
    public IReadOnlyList<DriveDescription> Drives() => DriveList;
    public IReadOnlyList<ShortcutInfo> DesktopShortcuts() => Shortcuts;
    public IReadOnlyList<MonitorInfo> Monitors() => [new("M1", "Monitor 1", 0, 0, 1920, 1080, null), new("M2", "Monitor 2", 1920, 0, 2560, 1440, null)];
    public AppearanceSettings CurrentAppearance() => new();
    public WallpaperState CurrentWallpaper() => Wallpaper;
    public Dictionary<string, string> CurrentCursors() => [];
    public string? FolderRestriction(string path) => null;
    public byte[]? ShellIconPng(string pathOrSystemKey, int size) => Icon;
}

/// <summary>Conjunto completo de serviços sobre uma pasta temporária.</summary>
public sealed class Lab : IDisposable
{
    public TempFolder Temp { get; } = new();
    public AppPaths Paths { get; }
    public IImageRenderer Renderer { get; } = new SkiaRenderer();
    public IconFactory Factory { get; }
    public LibraryIndex Index { get; }
    public ThemeLibrary Themes { get; }
    public SqliteJournal Journal { get; }
    public AppliedStore Store { get; }
    public FakeWindows Windows { get; } = new();
    public ThemePlanner Planner { get; }

    public Lab()
    {
        Paths = new AppPaths(Temp["dados"], Temp["programa"]);
        Paths.EnsureCreated();
        Directory.CreateDirectory(Temp["programa"]);
        Factory = new(Renderer);
        Index = new(Paths.LibraryIndex);
        Journal = new(Paths.JournalFile);
        Store = new(Paths);
        Themes = new(Paths, System.IO.Path.Combine(Sources, "..", "assets"), Factory, Renderer, () => Index, new NullLog());
        Planner = new(Windows, Store, Factory, Journal, Paths);
    }

    public static string Sources => typeof(Lab).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "Fontes").Value!;

    public static string Svg(string color = "#1E9BD7") => $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 100 100\"><rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" rx=\"12\" fill=\"{color}\"/></svg>";
    public byte[] Png(int size = 64, string color = "#1E9BD7") => Renderer.EncodePng(Renderer.RenderSvg(Svg(color), size));
    public byte[] Ico(string color = "#1E9BD7") => Factory.FromSvg(_ => Svg(color));

    public string Write(string name, byte[] data)
    {
        var p = Temp[name];
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(p)!);
        File.WriteAllBytes(p, data);
        return p;
    }

    /// <summary>Tema pequeno e válido, salvo na biblioteca do usuário.</summary>
    public Theme SampleTheme(string name = "Exemplo")
    {
        var wall = Write("fundo.png", Png(200));
        var m = new ThemeManifest
        {
            Name = name, Author = "Teste", ArtStyle = "ocean", Cover = wall, Wallpapers = [wall],
            Icons = new() { ["folder.generic"] = Write("p.ico", Ico()), ["folder.documents"] = Write("d.ico", Ico("#C8553D")), ["drive.system"] = Write("c.ico", Ico("#3BA55D")), ["system.recycle.empty"] = Write("l.ico", Ico("#222222")), ["system.recycle.full"] = Write("l2.ico", Ico("#444444")) },
            Cursors = new() { Name = "Exemplo", Files = new() { ["Arrow"] = Write("a.cur", IcoCodec.EncodeCursor([Renderer.RenderSvg(Svg(), 32)], 0, 0)) } },
            Appearance = new() { Apps = AppearanceMode.Dark, Accent = Rgb.Parse("#0A7EA4") },
        };
        return Themes.Save(m, Temp.Path);
    }

    /// <summary>Reescreve um pacote válido, para montar as versões hostis.</summary>
    public string Tamper(string package, Action<Dictionary<string, byte[]>, ThemeManifest> change, bool fixInventory = true)
    {
        var files = new Dictionary<string, byte[]>();
        using (var zip = ZipFile.OpenRead(package))
            foreach (var e in zip.Entries) { using var s = e.Open(); using var ms = new MemoryStream(); s.CopyTo(ms); files[e.FullName] = ms.ToArray(); }
        var m = JsonSerializer.Deserialize<ThemeManifest>(files["manifest.json"], Json.Options)!;
        files.Remove("manifest.json");
        change(files, m);
        if (fixInventory) m.Files = [.. files.Select(f => new PackageFile { Path = f.Key, Size = f.Value.Length, Sha256 = FileUtil.Sha256(f.Value) })];
        var target = Temp[$"hostil-{Guid.NewGuid():N}.nexotheme"];
        using (var zip = ZipFile.Open(target, ZipArchiveMode.Create))
        {
            foreach (var (name, data) in files) { using var s = zip.CreateEntry(name).Open(); s.Write(data); }
            using var ms = zip.CreateEntry("manifest.json").Open();
            ms.Write(JsonSerializer.SerializeToUtf8Bytes(m, Json.Options));
        }
        return target;
    }

    public void Dispose() { Index.Dispose(); Journal.Dispose(); Temp.Dispose(); }
}
