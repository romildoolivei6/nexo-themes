using System.IO.Compression;
using System.Text;
using NexoThemes.Core.Common;
using NexoThemes.Core.Models;
using NexoThemes.ThemeEngine;

namespace NexoThemes.Tests;

/// <summary>Formato .nexotheme: ida e volta, e recusa de pacotes inválidos ou hostis.</summary>
public class PackageTests
{
    static string Exported(Lab lab)
    {
        var file = lab.Temp["tema válido.nexotheme"];
        lab.Themes.Export(lab.SampleTheme(), file);
        return file;
    }

    static NexoException Refused(Lab lab, string file)
    {
        var before = lab.Themes.User().Count;
        var e = Assert.Throws<NexoException>(() => lab.Themes.Import(file));
        Assert.Equal(before, lab.Themes.User().Count);
        Assert.Empty(Directory.EnumerateDirectories(lab.Paths.Cache, "importar-*")); // sem resíduos
        return e;
    }

    [Fact]
    public void Exportar_e_importar_preserva_o_tema()
    {
        using var lab = new Lab();
        var t = lab.Themes.Import(Exported(lab));
        Assert.Equal("Exemplo", t.Name);
        Assert.Equal(5, t.Manifest.Icons.Count);
        Assert.All(t.Manifest.Icons.Keys, k => Assert.NotNull(t.IconPath(k)));
        Assert.Single(t.WallpaperPaths);
        Assert.Equal(AppearanceMode.Dark, t.Manifest.Appearance!.Apps);
        Assert.NotNull(t.CoverPath);
        Assert.NotEqual(lab.Themes.User()[0].Id, lab.Themes.User()[1].Id); // importar não substitui o existente
    }

    [Fact]
    public void Exporta_tema_incluido_completo()
    {
        using var lab = new Lab();
        var file = lab.Temp["retro.nexotheme"];
        lab.Themes.Export(lab.Themes.Find("retro")!, file);
        var t = lab.Themes.Import(file);
        Assert.Equal(IconSlots.All.Count, t.Manifest.Icons.Count);
        Assert.Equal(CursorRoles.All.Count, t.Manifest.Cursors!.Files.Count);
    }

    [Theory]
    [InlineData("../fora.png")]
    [InlineData("..\\fora.png")]
    [InlineData("/raiz.png")]
    [InlineData("C:/Windows/x.png")]
    [InlineData("icons/../../x.png")]
    [InlineData("icons/x.png:oculto.png")]
    [InlineData("CON.png")]
    [InlineData("icons/nul.png")]
    [InlineData("icons/x .png /y.png")]
    [InlineData("a/b/c/d/e.png")]
    public void Recusa_caminhos_inseguros(string path)
    {
        using var lab = new Lab();
        Refused(lab, lab.Tamper(Exported(lab), (f, _) => f[path] = lab.Png()));
    }

    [Theory]
    [InlineData("x.exe")]
    [InlineData("x.dll")]
    [InlineData("instalar.bat")]
    [InlineData("a.ps1")]
    [InlineData("a.lnk")]
    [InlineData("a.svg")]
    [InlineData("a.html")]
    [InlineData("semextensao")]
    public void Recusa_tipos_fora_da_lista(string name)
    {
        using var lab = new Lab();
        Refused(lab, lab.Tamper(Exported(lab), (f, _) => f[name] = Encoding.ASCII.GetBytes("MZ conteúdo")));
    }

    [Fact]
    public void Recusa_executavel_disfarcado_de_icone()
    {
        using var lab = new Lab();
        Refused(lab, lab.Tamper(Exported(lab), (f, _) => f["icons/folder.generic.ico"] = [.. "MZ"u8, .. new byte[500]]));
    }

    [Fact]
    public void Recusa_arquivo_alterado_ou_nao_declarado()
    {
        using var lab = new Lab();
        var ok = Exported(lab);
        Refused(lab, lab.Tamper(ok, (f, _) => f["cover.png"] = lab.Png(64, "#FF0000"), fixInventory: false));
        Refused(lab, lab.Tamper(ok, (f, _) => f["extra.png"] = lab.Png(), fixInventory: false));
        Refused(lab, lab.Tamper(ok, (f, _) => f.Remove("cover.png"), fixInventory: false));
    }

    [Fact]
    public void Recusa_bomba_de_compactacao()
    {
        using var lab = new Lab();
        // 60 MB de zeros viram poucos KB no ZIP.
        var e = Refused(lab, lab.Tamper(Exported(lab), (f, _) => f["wallpapers/99.bmp"] = [.. "BM"u8, .. new byte[60 << 20]]));
        Assert.Contains("suspeita", e.Message);
    }

    [Fact]
    public void Recusa_imagem_com_dimensoes_gigantes()
    {
        using var lab = new Lab();
        var png = lab.Png();
        png[16] = 0x00; png[17] = 0x01; png[18] = 0x86; png[19] = 0xA0; // largura declarada: 100.000 px
        Refused(lab, lab.Tamper(Exported(lab), (f, _) => f["wallpapers/01.png"] = png));
    }

    [Fact]
    public void Recusa_excesso_de_arquivos()
    {
        using var lab = new Lab();
        Refused(lab, lab.Tamper(Exported(lab), (f, _) => { for (var i = 0; i < ThemePackage.MaxEntries + 1; i++) f[$"n{i}.txt"] = []; }));
    }

    [Fact]
    public void Recusa_vinculo_simbolico()
    {
        using var lab = new Lab();
        var file = Exported(lab);
        using (var zip = ZipFile.Open(file, ZipArchiveMode.Update)) zip.GetEntry("cover.png")!.ExternalAttributes = unchecked((int)0xA1FF0000);
        Refused(lab, file);
    }

    [Fact]
    public void Versao_futura_do_formato_tem_mensagem_propria()
    {
        using var lab = new Lab();
        Assert.Contains("versão mais nova", Refused(lab, lab.Tamper(Exported(lab), (_, m) => m.FormatVersion = 99)).Message);
        Assert.Contains("9.0.0", Refused(lab, lab.Tamper(Exported(lab), (_, m) => m.MinAppVersion = "9.0.0")).Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("isto não é um zip")]
    public void Recusa_arquivo_que_nao_e_pacote(string content)
    {
        using var lab = new Lab();
        Refused(lab, lab.Write("falso.nexotheme", Encoding.UTF8.GetBytes(content)));
    }

    [Fact]
    public void Manifesto_malformado_nao_derruba_o_aplicativo()
    {
        using var lab = new Lab();
        foreach (var json in new[] { "{}", "[]", "null", "{\"formatVersion\":1}", "{\"formatVersion\":1,\"name\":null}", "{\"formatVersion\":1,\"name\":\"x\",\"icons\":null,\"files\":[null]}", "{\"formatVersion\":1,\"name\":\"x\",\"palette\":{\"primary\":\"azul\"},\"files\":[]}" })
        {
            var file = lab.Temp[Guid.NewGuid() + ".nexotheme"];
            using (var zip = ZipFile.Open(file, ZipArchiveMode.Create)) using (var w = new StreamWriter(zip.CreateEntry("manifest.json").Open())) w.Write(json);
            Refused(lab, file);
        }
    }

    [Fact]
    public void Nome_do_esquema_de_cursores_e_higienizado()
    {
        using var lab = new Lab();
        var t = lab.Themes.Import(lab.Tamper(Exported(lab), (_, m) => m.Cursors!.Name = "mal\u0000,\nintencionado"));
        Assert.Equal("malintencionado", t.Manifest.Cursors!.Name);
    }
}
