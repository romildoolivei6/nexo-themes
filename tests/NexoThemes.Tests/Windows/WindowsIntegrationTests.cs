using System.Text;
using Microsoft.Win32;
using NexoThemes.Backup;
using NexoThemes.Core.Abstractions;
using NexoThemes.Core.Common;
using NexoThemes.Core.Models;
using NexoThemes.IconManager;
using NexoThemes.WindowsIntegration;
using NexoThemes.WindowsIntegration.Providers;

namespace NexoThemes.Tests.Windows;

/// <summary>Só roda em Windows. Altera o perfil do usuário atual e devolve tudo ao final.</summary>
public sealed class WindowsFactAttribute : FactAttribute
{
    public WindowsFactAttribute() { if (!OperatingSystem.IsWindows()) Skip = "Exige Windows"; }
}

[Collection("Windows")]
public sealed class WindowsIntegrationTests : IDisposable
{
    readonly Lab _lab = new();
    readonly PersonalizationEngine _engine;
    readonly WindowsEnvironment _windows;

    public WindowsIntegrationTests()
    {
        _windows = new WindowsEnvironment(_lab.Renderer);
        _engine = new(_lab.Journal, [new FolderIconProvider(), new DriveIconProvider(), new DriveIconAllUsersProvider(), new DefaultFolderIconProvider(), new SystemIconProvider(),
            new ShortcutIconProvider(), new WallpaperProvider(_lab.Paths.Originals), new CursorProvider(), new AppearanceProvider()], new NullLog());
    }

    public void Dispose() { _engine.RestoreAllAsync(force: true).GetAwaiter().GetResult(); _lab.Dispose(); }

    string Icon(string color = "#C8553D") => _lab.Store.Persist(_lab.Ico(color), ".ico");
    static string Req(string icon) => Json.Write(new IconRequest(icon));
    async Task Apply(params ChangeRequest[] r)
    {
        var result = await _engine.ApplyAsync("teste", r);
        Assert.True(result.AllSucceeded, string.Join("; ", result.Failures.Select(f => $"{f.Label}: {f.Message}")));
    }
    async Task RestoreAll()
    {
        var r = await _engine.RestoreAllAsync();
        Assert.True(r.AllSucceeded, string.Join("; ", r.Failures.Select(f => $"{f.Label}: {f.Message}")));
    }

    [WindowsFact]
    public async Task Pasta_o_explorador_usa_o_icone_e_depois_volta()
    {
        var dir = _lab.Temp["Projetos & Família é ç"];
        Directory.CreateDirectory(dir);
        var icon = Icon();
        await Apply(new ChangeRequest(ChangeKinds.Folder, dir, "Projetos", Req(icon)));
        Assert.Equal(icon, WindowsEnvironment.ResolvedIcon(dir).File, ignoreCase: true);
        var ini = Path.Combine(dir, "desktop.ini");
        Assert.True(File.GetAttributes(ini).HasFlag(FileAttributes.Hidden | FileAttributes.System));
        await RestoreAll();
        Assert.False(File.Exists(ini));
        Assert.False(File.GetAttributes(dir).HasFlag(FileAttributes.ReadOnly));
        Assert.NotEqual(icon, WindowsEnvironment.ResolvedIcon(dir).File);
    }

    [WindowsFact]
    public async Task Pastas_do_usuario_mudam_no_explorador_e_voltam()
    {
        var folders = _windows.KnownFolders();
        Assert.Equal(6, folders.Count);
        // Cada pasta é lida na mesma resolução; a imagem precisa mudar para a nossa e depois voltar à original.
        byte[] Look(string path) => _lab.Renderer.DecodeSquare(_windows.ShellIconPng(path, 48)!, 48).Rgba;
        double Distance(byte[] a, byte[] b) => a.Zip(b, (x, y) => Math.Abs(x - y)).Average();
        var sample = _lab.Temp["amostra"];
        Directory.CreateDirectory(sample);
        var icon = Icon();
        await Apply(new ChangeRequest(ChangeKinds.Folder, sample, "amostra", Req(icon)));
        var ours = Look(sample);
        var before = folders.ToDictionary(f => f.Path, f => Look(f.Path));
        await Apply([.. folders.Select(f => new ChangeRequest(ChangeKinds.Folder, f.Path, f.Label, Req(icon)))]);
        Assert.All(folders, f => Assert.True(Distance(ours, Look(f.Path)) < 6, $"{f.Label} não mudou"));
        await RestoreAll();
        Assert.All(folders, f => Assert.True(Distance(before[f.Path], Look(f.Path)) < 6, $"{f.Label} não voltou"));
    }

    [WindowsFact]
    public async Task Pasta_com_desktop_ini_volta_byte_a_byte()
    {
        var dir = _lab.Temp["Com ini"];
        Directory.CreateDirectory(dir);
        var ini = Path.Combine(dir, "desktop.ini");
        byte[] original = [0xFF, 0xFE, .. Encoding.Unicode.GetBytes("[.ShellClassInfo]\r\nInfoTip=Minha pasta\r\nIconResource=%SystemRoot%\\system32\\imageres.dll,-112\r\n")];
        File.WriteAllBytes(ini, original);
        File.SetAttributes(ini, FileAttributes.Hidden | FileAttributes.System);
        await Apply(new ChangeRequest(ChangeKinds.Folder, dir, "x", Req(Icon())));
        await Apply(new ChangeRequest(ChangeKinds.Folder, dir, "x", Req(Icon("#3BA55D"))));
        Assert.Contains("InfoTip=Minha pasta", Encoding.Unicode.GetString(File.ReadAllBytes(ini)));
        await RestoreAll();
        Assert.Equal(original, File.ReadAllBytes(ini));
    }

    [WindowsFact]
    public async Task Lote_de_120_pastas()
    {
        var icon = Icon();
        var dirs = Enumerable.Range(0, 120).Select(i => Directory.CreateDirectory(_lab.Temp[$"lote {i:000}"]).FullName).ToList();
        await Apply([.. dirs.Select(d => new ChangeRequest(ChangeKinds.Folder, d, d, Req(icon)))]);
        Assert.All(dirs, d => Assert.True(File.Exists(Path.Combine(d, "desktop.ini"))));
        await RestoreAll();
        Assert.All(dirs, d => Assert.False(File.Exists(Path.Combine(d, "desktop.ini"))));
    }

    [WindowsFact]
    public async Task Recusa_pastas_do_sistema()
    {
        var system = Environment.GetFolderPath(Environment.SpecialFolder.System);
        var r = await _engine.ApplyAsync("x", [new(ChangeKinds.Folder, system, "System32", Req(Icon()))]);
        Assert.False(r.AllSucceeded);
        Assert.NotNull(FolderRules.Restriction(@"C:\"));
        Assert.NotNull(FolderRules.Restriction(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)));
        Assert.Null(FolderRules.Restriction(_lab.Temp.Path));
    }

    [WindowsFact]
    public async Task Unidade_o_explorador_usa_o_icone_e_a_chave_some_ao_restaurar()
    {
        var icon = Icon();
        await Apply(new ChangeRequest(ChangeKinds.Drive, "C", "C:", Req(icon)));
        Assert.Equal(icon, WindowsEnvironment.ResolvedIcon(@"C:\").File, ignoreCase: true);
        await RestoreAll();
        using var k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\Applications\Explorer.exe\Drives\C");
        Assert.Null(k);
    }

    [WindowsFact]
    public async Task Unidade_para_todos_os_usuarios()
    {
        if (!ElevatedDriveIcon.IsElevated) return; // sem administrador, o Windows abriria a confirmação do UAC
        await Apply(new ChangeRequest(ChangeKinds.DriveAllUsers, "C", "C:", Req(Icon())));
        using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\DriveIcons\C\DefaultIcon"))
            Assert.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), (string)k!.GetValue("")!);
        await RestoreAll();
        using var after = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\DriveIcons\C");
        Assert.Null(after);
    }

    [WindowsFact]
    public async Task Demais_pastas_do_perfil_mudam_e_voltam()
    {
        var folders = _windows.OtherProfileFolders();
        Assert.NotEmpty(folders);
        var icon = Icon();
        await Apply([.. folders.Select(f => new ChangeRequest(ChangeKinds.Folder, f.Path, f.Label, Req(icon)))]);
        // Lido em outro processo: este já guardou os ícones anteriores em memória. O console troca acentos, então vale só o nome.
        var name = Path.GetFileName(icon);
        Assert.All(folders, f => Assert.True(Fresh(f.Path).Contains(name, StringComparison.OrdinalIgnoreCase), $"{f.Label}: {Fresh(f.Path)}"));
        await RestoreAll();
        Assert.All(folders, f => Assert.False(Fresh(f.Path).Contains(name, StringComparison.OrdinalIgnoreCase), f.Label));
    }

    [WindowsFact]
    public async Task Todas_as_pastas_e_volta_ao_que_era()
    {
        if (!ElevatedDriveIcon.IsElevated) return;
        const string key = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Shell Icons";
        object? Value(string name) { using var k = Registry.LocalMachine.OpenSubKey(key); return k?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames); }
        var before = new DefaultFolderIconProvider().Capture("all");
        await Apply(new ChangeRequest(ChangeKinds.AllFolders, "all", "Todas", Req(Icon())));
        var file = ((string)Value("3")!).Split(',')[0];
        Assert.True(File.Exists(file));
        Assert.Equal(Value("3"), Value("4"));
        Assert.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), file);
        // Um processo novo lê o ícone padrão como o Explorador lê ao abrir.
        var folder = Directory.CreateDirectory(_lab.Temp["pasta comum"]).FullName;
        Assert.Contains(Path.GetFileNameWithoutExtension(file), Fresh(folder), StringComparison.OrdinalIgnoreCase);
        await Apply(new ChangeRequest(ChangeKinds.AllFolders, "all", "Todas", Req(Icon("#3BA55D"))));
        Assert.False(File.Exists(file)); // o ícone que saiu de uso é apagado
        await RestoreAll();
        Assert.Equal(before, new DefaultFolderIconProvider().Capture("all"));

        // Um valor que já existia volta igual.
        using (var k = Registry.LocalMachine.CreateSubKey(key)) k.SetValue("3", @"%SystemRoot%\System32\imageres.dll,3", RegistryValueKind.ExpandString);
        await Apply(new ChangeRequest(ChangeKinds.AllFolders, "all", "Todas", Req(Icon())));
        await RestoreAll();
        Assert.Equal(@"%SystemRoot%\System32\imageres.dll,3", Value("3"));
        Assert.Null(Value("4"));
        using (var k = Registry.LocalMachine.OpenSubKey(key, true)) k!.DeleteValue("3");
    }

    /// <summary>Local do ícone que um processo recém-aberto resolve para a pasta.</summary>
    static string Fresh(string folder)
    {
        const string script = """
            Add-Type @'
            using System; using System.Runtime.InteropServices;
            public class S {
              [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] public struct File { public IntPtr h; public int i; public uint a; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string t; }
              [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] public struct Stock { public int cb; public IntPtr h; public int a; public int b; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name; }
              [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SHGetFileInfo(string p, uint a, ref File f, int c, uint flags);
              [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHGetStockIconInfo(int id, uint flags, ref Stock s);
              public static string Read(string p) {
                var f = new File(); SHGetFileInfo(p, 0, ref f, Marshal.SizeOf(f), 0x1000);
                var s = new Stock(); s.cb = Marshal.SizeOf(s); SHGetStockIconInfo(3, 0, ref s);
                return f.Name + "|" + s.Name; } }
            '@
            [S]::Read($env:PASTA)
            """;
        var start = new System.Diagnostics.ProcessStartInfo("powershell.exe") { RedirectStandardOutput = true, UseShellExecute = false, ArgumentList = { "-NoProfile", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(script)) } };
        start.Environment["PASTA"] = folder;
        using var p = System.Diagnostics.Process.Start(start)!;
        var text = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return text;
    }

    [WindowsFact]
    public async Task Inicio_galeria_e_nuvem()
    {
        // Registra uma nuvem do mesmo jeito que o OneDrive da empresa se registra.
        const string id = "{5b1d7a3e-9c42-4f0e-8d56-0a7c4e1b2f93}", space = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace\" + id, cls = @"Software\Classes\CLSID\" + id;
        try
        {
            using (var k = Registry.CurrentUser.CreateSubKey(space)) k.SetValue("", "OneDrive - Empresa");
            using (var k = Registry.CurrentUser.CreateSubKey(cls + @"\Instance\InitPropertyBag")) k.SetValue("TargetFolderPath", _lab.Temp.Path);
            Assert.Contains(_windows.CloudItems(), c => c.Key == "cloud:" + id && c.Name == "OneDrive - Empresa");
            Assert.Equal(Environment.OSVersion.Version.Build >= 22621, _windows.HasNavigationItem("gallery"));
            var icon = Icon();
            string[] keys = [.. new[] { "home", "gallery" }.Where(_windows.HasNavigationItem), "cloud:" + id];
            await Apply([.. keys.Select(k => new ChangeRequest(ChangeKinds.System, k, k, Json.Write(new SystemIconRequest(new() { [""] = icon }))))]);
            using (var k = Registry.CurrentUser.OpenSubKey($@"Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID\{id}\DefaultIcon")) Assert.Equal(icon + ",0", k!.GetValue(""));
            await RestoreAll();
            using (var k = Registry.CurrentUser.OpenSubKey($@"Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID\{id}\DefaultIcon")) Assert.Null(k);
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(space, false);
            Registry.CurrentUser.DeleteSubKeyTree(cls, false);
        }
    }

    [WindowsFact]
    public void Processo_elevado_recusa_argumentos_estranhos()
    {
        Assert.Null(ElevatedDriveIcon.TryRun(["--outra-coisa"]));
        foreach (var args in new string[][] { [ElevatedDriveIcon.SetVerb, "CC", "x"], [ElevatedDriveIcon.SetVerb, @"..\C", "x"], [ElevatedDriveIcon.SetVerb], [ElevatedDriveIcon.SetVerb, "C", @"C:\Windows\explorer.exe"],
            [ElevatedDriveIcon.SetFoldersVerb], [ElevatedDriveIcon.SetFoldersVerb, @"C:\Windows\explorer.exe"], [ElevatedDriveIcon.ClearFoldersVerb], [ElevatedDriveIcon.ClearFoldersVerb, "-"] })
            Assert.NotEqual(0, ElevatedDriveIcon.TryRun(args));
    }

    [WindowsFact]
    public async Task Icones_do_sistema_incluindo_lixeira()
    {
        string empty = Icon("#111111"), full = Icon("#222222"), pc = Icon("#333333");
        await Apply(new(ChangeKinds.System, "recycle", "Lixeira", Json.Write(new SystemIconRequest(new() { ["empty"] = empty, ["full"] = full }))),
            new(ChangeKinds.System, "thispc", "PC", Json.Write(new SystemIconRequest(new() { [""] = pc }))));
        using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID\{645FF040-5081-101B-9F08-00AA002F954E}\DefaultIcon")!)
        {
            Assert.Equal(empty + ",0", k.GetValue("empty"));
            Assert.Equal(SystemIconProvider.IsRecycleBinEmpty() ? empty + ",0" : full + ",0", k.GetValue(""));
        }
        await RestoreAll();
    }

    [WindowsFact]
    public async Task Atalho_mantem_o_destino_e_volta_igual()
    {
        var lnk = _lab.Temp["Bloco de Notas.lnk"];
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        dynamic s = shell.CreateShortcut(lnk);
        s.TargetPath = Path.Combine(Environment.SystemDirectory, "notepad.exe");
        s.Save();
        var original = File.ReadAllBytes(lnk);
        var icon = Icon();
        await Apply(new ChangeRequest(ChangeKinds.Shortcut, lnk, "Notas", Req(icon)));
        dynamic after = shell.CreateShortcut(lnk);
        Assert.StartsWith(icon, (string)after.IconLocation);
        Assert.EndsWith("notepad.exe", ((string)after.TargetPath).ToLowerInvariant());
        await RestoreAll();
        Assert.Equal(original, File.ReadAllBytes(lnk));
    }

    static object? Color(string name) { using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"); return k?.GetValue(name); }

    [WindowsFact]
    public async Task Cores_aplicam_e_restauram_sem_tocar_no_que_o_usuario_mudou()
    {
        var before = new AppearanceProvider().Capture("colors");
        await Apply(new ChangeRequest(ChangeKinds.Appearance, "colors", "Cores", Json.Write(new AppearanceSettings { Apps = AppearanceMode.Dark, Accent = Rgb.Parse("#C8553D") })));
        Assert.Equal(0, Color("AppsUseLightTheme"));
        Assert.Equal(Rgb.Parse("#C8553D"), AppearanceProvider.Read().Accent);
        await RestoreAll();
        Assert.Equal(before, new AppearanceProvider().Capture("colors"));

        await Apply(new ChangeRequest(ChangeKinds.Appearance, "colors", "Cores", Json.Write(new AppearanceSettings { Apps = AppearanceMode.Dark, Accent = Rgb.Parse("#3F7A3A") })));
        const string dwm = @"Software\Microsoft\Windows\DWM";
        // O usuário escolhe outra cor em Configurações, que grava todos os valores do grupo.
        using (var k = Registry.CurrentUser.CreateSubKey(dwm)) k.SetValue("AccentColor", unchecked((int)0xFF112233), RegistryValueKind.DWord);
        using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent"))
        {
            k.SetValue("AccentColorMenu", unchecked((int)0xFF112233), RegistryValueKind.DWord);
            k.SetValue("AccentPalette", AppearanceProvider.BuildPalette(Rgb.Parse("#332211")), RegistryValueKind.Binary);
        }
        var r = await _engine.RestoreAllAsync();
        Assert.Single(r.Kept);
        using (var k = Registry.CurrentUser.OpenSubKey(dwm)) Assert.Equal(unchecked((int)0xFF112233), k!.GetValue("AccentColor"));
        await _engine.RestoreAllAsync(force: true);
        Assert.Equal(before, new AppearanceProvider().Capture("colors"));
    }

    [WindowsFact]
    public async Task Cursores_estaticos_e_animados()
    {
        var before = new CursorProvider().Capture("scheme");
        var t = _lab.Themes.Materialize(_lab.Themes.Find("neon")!);
        await Apply(_lab.Planner.Cursors("Nexo Neon", t.Manifest.Cursors!.Files.ToDictionary(f => f.Key, f => t.Resolve(f.Value))));
        var now = CursorProvider.Read();
        Assert.EndsWith(".ani", now["Wait"]);
        Assert.All(now.Values, v => Assert.True(File.Exists(v)));
        // O próprio Windows consegue abrir cada arquivo gerado.
        foreach (var f in now.Values) Assert.True(Native.LoadImage(0, f, 2, 0, 0, 0x10) != 0, f);
        await RestoreAll();
        Assert.Equal(before, new CursorProvider().Capture("scheme"));
    }

    [WindowsFact]
    public async Task Papel_de_parede_e_apresentacao_de_slides()
    {
        var images = new[] { "midnight", "retro" }.Select(n => Path.Combine(Lab.Sources, "..", "assets", "wallpapers", n + ".jpg")).ToList();
        var planner = new ThemeEngine.ThemePlanner(_windows, _lab.Store, _lab.Factory, _lab.Journal, _lab.Paths);
        var before = WallpaperProvider.Read();
        await Apply(planner.Wallpaper(images[0], WallpaperPosition.Fit, null));
        var one = WallpaperProvider.Read();
        Assert.Equal(WallpaperPosition.Fit, one.Position);
        Assert.All(one.Monitors, m => Assert.Equal(_lab.Store.Persist(images[0]), m.Path, ignoreCase: true));

        await Apply(planner.Slideshow(images, WallpaperPosition.Fill, 10, shuffle: true));
        var show = WallpaperProvider.Read();
        Assert.True(show.Slideshow);
        Assert.Equal(2, show.SlideshowImages.Count);
        Assert.Equal(600_000u, show.SlideshowIntervalMs);

        await _engine.UndoLastAsync();
        Assert.False(WallpaperProvider.Read().Slideshow);
        await RestoreAll();
        Assert.Equal(before.Position, WallpaperProvider.Read().Position);
    }

    [WindowsFact]
    public async Task Tema_completo_aplica_e_volta()
    {
        var planner = new ThemeEngine.ThemePlanner(_windows, _lab.Store, _lab.Factory, _lab.Journal, _lab.Paths);
        var plan = planner.Plan(_lab.Themes.Materialize(_lab.Themes.Find("aurora")!), ThemeComponents.All, false, false);
        Assert.True(plan.Count >= 8);
        await Apply([.. plan]);
        await RestoreAll();
        Assert.Empty(_lab.Journal.Baselines());
    }

    [WindowsFact]
    public void Consulta_do_ambiente()
    {
        Assert.NotEmpty(_windows.KnownFolders());
        Assert.Contains(_windows.Drives(), d => d.Letter == "C" && d.Media == DriveMedia.System && d.TotalBytes > 0);
        Assert.NotEmpty(_windows.Monitors());
        Assert.Equal(".png", ImageProbe.Detect(_windows.ShellIconPng("thispc", 96)));
        Assert.Equal(".png", ImageProbe.Detect(_windows.ShellIconPng(@"C:\Windows", 48)));
    }

    static class Native
    {
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        public static extern nint LoadImage(nint instance, string name, uint type, int w, int h, uint flags);
    }
}

[CollectionDefinition("Windows", DisableParallelization = true)]
public sealed class WindowsCollection;
