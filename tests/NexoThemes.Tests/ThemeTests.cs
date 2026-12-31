using System.Text.RegularExpressions;
using NexoThemes.Backup;
using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;
using NexoThemes.Infrastructure;
using NexoThemes.ThemeEngine;

namespace NexoThemes.Tests;

public class ThemeTests
{
    [Fact]
    public void Doze_temas_incluidos_com_arquivos()
    {
        using var lab = new Lab();
        var all = lab.Themes.BuiltIn();
        Assert.Equal(12, all.Count);
        Assert.All(all, t => { Assert.NotNull(t.CoverPath); Assert.Single(t.WallpaperPaths); });
        var t = lab.Themes.Materialize(all[2]);
        Assert.All(IconSlots.All, s => Assert.NotNull(t.IconPath(s.Id)));
    }

    [Fact]
    public void Planeja_so_os_componentes_pedidos()
    {
        using var lab = new Lab();
        lab.Windows.Folders.Add(new("folder.documents", "Documentos", lab.Temp["Documentos"]));
        lab.Windows.Folders.Add(new("folder.music", "Músicas", lab.Temp["Músicas"]));
        var t = lab.SampleTheme();
        string[] Kinds(ThemeComponents c) => [.. lab.Planner.Plan(t, c, false, false).Select(r => r.Kind)];
        Assert.Equal([ChangeKinds.Folder, ChangeKinds.Folder], Kinds(ThemeComponents.Folders));
        Assert.Equal([ChangeKinds.Drive], Kinds(ThemeComponents.Drives)); // sem ícone de pendrive nem de HD no tema; DVD nunca entra
        Assert.Equal([ChangeKinds.System], Kinds(ThemeComponents.System));
        Assert.Equal([ChangeKinds.Wallpaper], Kinds(ThemeComponents.Wallpaper));
        Assert.DoesNotContain(ChangeKinds.Wallpaper, Kinds(ThemeComponents.All & ~ThemeComponents.Wallpaper));
        Assert.DoesNotContain(ChangeKinds.Appearance, Kinds(ThemeComponents.All & ~ThemeComponents.Colors));
        Assert.Empty(Kinds(ThemeComponents.None));
    }

    [Fact]
    public void Todo_tema_alcanca_todas_as_pastas_e_a_barra_lateral()
    {
        using var lab = new Lab();
        lab.Windows.Windows11 = true;
        lab.Windows.OtherFolders.Add(new("folder.generic", "Contatos", lab.Temp["Contatos"]));
        lab.Windows.Clouds.Add(new("cloud:{018d5c66-4533-4307-9b53-224de2ed1fe6}", "OneDrive"));
        lab.Windows.Clouds.Add(new("cloud:{11111111-2222-3333-4444-555555555555}", "OneDrive - Empresa"));
        // O último é um tema feito no 1.0, que não traz os ícones novos.
        foreach (var t in lab.Themes.BuiltIn().Select(lab.Themes.Materialize).Append(lab.SampleTheme()))
        {
            var plan = lab.Planner.Plan(t, ThemeComponents.All, false, false);
            Assert.Equal(ChangeKinds.AllFolders, plan[^1].Kind); // recusar o administrador não impede o resto
            Assert.Contains(plan, r => r.Kind == ChangeKinds.Folder && r.Label == "Contatos");
            string[] keys = [.. plan.Where(r => r.Kind == ChangeKinds.System).Select(r => r.Key)];
            Assert.Contains("home", keys);
            Assert.Contains("gallery", keys);
            Assert.Equal(2, keys.Count(k => k.StartsWith("cloud:")));
            Assert.Contains(plan, r => r.Label == "OneDrive - Empresa");
        }
        Assert.DoesNotContain(lab.Planner.Plan(lab.SampleTheme(), ThemeComponents.All & ~ThemeComponents.AllFolders, false, false), r => r.Kind == ChangeKinds.AllFolders);
    }

    [Fact]
    public void Icones_aplicados_ficam_em_pasta_persistente()
    {
        using var lab = new Lab();
        var source = lab.Write("origem.ico", lab.Ico());
        var request = lab.Planner.Folder(lab.Temp.Path, source);
        File.Delete(source);
        var applied = Json.Read<IconRequest>(request.Desired).Icon;
        Assert.True(File.Exists(applied));
        Assert.True(FileUtil.IsInside(applied, lab.Paths.Applied));
    }

    [Fact]
    public void Um_monitor_por_vez_nao_mexe_nos_outros()
    {
        using var lab = new Lab();
        var (a, b) = (lab.Write("a.png", lab.Png(64)), lab.Write("b.png", lab.Png(64, "#FF0000")));
        lab.Windows.Wallpaper = new() { Monitors = [new("M1", a), new("M2", a)] };
        var s = Json.Read<WallpaperState>(lab.Planner.Wallpaper(b, WallpaperPosition.Fit, "M2").Desired);
        Assert.Equal(lab.Store.Persist(a), s.Monitors[0].Path);
        Assert.Equal(lab.Store.Persist(b), s.Monitors[1].Path);
    }

    [Fact]
    public void Moldura_de_atalho_nao_se_acumula()
    {
        using var lab = new Lab();
        lab.Windows.Icon = lab.Png(256, "#00FF00");
        var s = new ShortcutInfo(lab.Temp["App.lnk"], "App", true);
        var palette = lab.Themes.Recipes[0].Palette;
        var first = lab.Planner.ShortcutTile(s, "midnight", palette)!;
        lab.Journal.MarkApplied(lab.Journal.AddPending(lab.Journal.Begin("x", null), first, "original"), "x");
        lab.Windows.Icon = lab.Png(256, "#FF0000"); // agora o Shell já devolve o ícone emoldurado
        Assert.Equal(first.Desired, lab.Planner.ShortcutTile(s, "midnight", palette)!.Desired);
    }

    [Fact]
    public void Duplicar_editar_e_excluir()
    {
        using var lab = new Lab();
        var copy = lab.Themes.Duplicate(lab.Themes.Find("carbon")!);
        Assert.Equal("Carbon (cópia)", copy.Name);
        Assert.Equal("Carbon (cópia 2)", lab.Themes.Duplicate(lab.Themes.Find("carbon")!).Name);
        copy.Manifest.Name = "Meu Carbon";
        var edited = lab.Themes.Save(copy.Manifest, copy.Directory, copy.Id); // salvar sobre si mesmo
        Assert.Equal(copy.Id, edited.Id);
        Assert.All(edited.Manifest.Icons.Keys, k => Assert.NotNull(edited.IconPath(k)));
        Assert.Contains(lab.Themes.User(), t => t.Name == "Meu Carbon");
        lab.Themes.Delete(edited);
        lab.Themes.Delete(lab.Themes.Find("neon")!); // tema incluído não pode ser excluído
        Assert.NotNull(lab.Themes.Find("neon"));
        Assert.Single(lab.Themes.User());
    }

    [Fact]
    public void Backup_da_biblioteca_ida_e_volta()
    {
        using var lab = new Lab();
        lab.SampleTheme("Guardado");
        lab.Index.SetFavorite("theme", "guardado", true);
        var file = lab.Temp["copia.nexobackup"];
        LibraryArchive.Create(lab.Paths.Library, file);
        var target = lab.Temp["restaurada"];
        LibraryArchive.Extract(file, target);
        Assert.True(File.Exists(Path.Combine(target, "Temas", "guardado", "manifest.json")));
        Assert.Throws<NexoException>(() => { using var other = new Lab(); var pkg = other.Temp["x.nexotheme"]; other.Themes.Export(other.SampleTheme(), pkg); LibraryArchive.Extract(pkg, other.Temp["y"]); });
    }

    [Fact]
    public void Versao_portatil_guarda_a_biblioteca_ao_lado_do_programa()
    {
        using var t = new TempFolder();
        Directory.CreateDirectory(t["app"]);
        File.WriteAllText(Path.Combine(t["app"], AppPaths.PortableMarker), "");
        var p = new AppPaths(t["dados"], t["app"]);
        Assert.True(FileUtil.IsInside(p.Library, t["app"]));
        Assert.True(FileUtil.IsInside(p.Applied, t["dados"])); // o que o Windows usa fica sempre no computador
    }

    [Fact]
    public void Limpeza_preserva_arquivos_em_uso()
    {
        using var lab = new Lab();
        string a = lab.Store.Persist(lab.Ico("#111111"), ".ico"), b = lab.Store.Persist(lab.Ico("#222222"), ".ico");
        foreach (var f in new[] { a, b }) File.SetLastWriteTimeUtc(f, DateTime.UtcNow.AddDays(-2));
        Assert.Equal(1, lab.Store.CleanUnused([Json.Write(new IconRequest(a))]));
        Assert.True(File.Exists(a) && !File.Exists(b));
    }

    [Theory]
    [InlineData("Tema: Azul/Verde?", "Tema- Azul-Verde")]
    [InlineData("CON", "item")]
    [InlineData("  ...  ", "item")]
    public void Nomes_de_arquivo_seguros(string text, string expected) => Assert.Equal(expected, FileUtil.SafeName(text));

    [Fact]
    public void Todo_texto_da_interface_tem_traducao()
    {
        var used = new HashSet<string>();
        foreach (var f in Directory.EnumerateFiles(Lab.Sources, "*.*", SearchOption.AllDirectories).Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")))
        {
            var text = f.EndsWith(".xaml") || f.EndsWith(".cs") ? File.ReadAllText(f) : "";
            if (f.EndsWith(".xaml")) foreach (Match m in Regex.Matches(text, @"\{s:T '([^']+)'\}")) used.Add(m.Groups[1].Value);
            if (f.EndsWith(".cs"))
            {
                foreach (Match m in Regex.Matches(text, @"(?:Loc\.T|Fail)\(""((?:[^""\\]|\\.)*)""")) used.Add(m.Groups[1].Value);
                foreach (Match block in Regex.Matches(text, @"Loc\.T\(\w+ switch\s*\{(.*?)\}\)", RegexOptions.Singleline))
                    foreach (Match m in Regex.Matches(block.Groups[1].Value, @"=> ""([^""]+)""")) used.Add(m.Groups[1].Value);
                foreach (Match m in Regex.Matches(text, @"C\(ThemeComponents\.\w+, ""([^""]+)"", ""([^""]+)""")) { used.Add(m.Groups[1].Value); used.Add(m.Groups[2].Value); }
            }
        }
        foreach (var c in new[] { "Pastas", "Unidades", "Sistema", "Criados", "Importados" }) used.Add(c);
        foreach (var s in IconSlots.All) used.Add(s.Label);
        foreach (var (_, label) in CursorRoles.All) used.Add(label);
        foreach (var g in ThemeEngine.Art.Glyphs.All) used.Add(g.Label);
        foreach (var c in ColorFamilies.All) used.Add(c);
        foreach (var r in ThemeEngine.Art.BuiltInRecipes.All) used.Add(r.Description);
        var map = Loc.Load(Loc.English);
        var missing = used.Where(u => !map.ContainsKey(u)).Order().ToList();
        Assert.True(missing.Count == 0, $"Faltam {missing.Count} traduções:\n" + string.Join("\n", missing));
        // Marcadores de formatação iguais nos dois idiomas.
        Assert.All(map, kv => Assert.Equal(Regex.Matches(kv.Key, @"\{\d\}").Select(m => m.Value).Order(), Regex.Matches(kv.Value, @"\{\d\}").Select(m => m.Value).Order()));
    }
}
