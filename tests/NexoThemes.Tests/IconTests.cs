using System.Text;
using NexoThemes.Core.Abstractions;
using NexoThemes.Core.Common;
using NexoThemes.Core.Models;
using NexoThemes.IconManager;
using NexoThemes.ThemeEngine;
using NexoThemes.ThemeEngine.Art;

namespace NexoThemes.Tests;

public class IconTests
{
    [Fact]
    public void Ico_tem_todas_as_resolucoes()
    {
        using var lab = new Lab();
        var entries = IcoCodec.ReadEntries(lab.Ico(), cursor: false);
        Assert.Equal([16, 24, 32, 48, 64, 128, 256], entries.Select(e => e.Width));
        Assert.True(entries[^1].Png);
        Assert.False(entries[0].Png);
    }

    [Fact]
    public void Bmp_do_ico_preserva_os_pixels()
    {
        var im = RasterImage.Blank(16);
        (im.Rgba[0], im.Rgba[1], im.Rgba[2], im.Rgba[3]) = (10, 20, 30, 200);
        var last = im.Rgba.Length - 4;
        (im.Rgba[last], im.Rgba[last + 3]) = (99, 255);
        var ico = IcoCodec.EncodeIcon([im], _ => throw new InvalidOperationException());
        Assert.Equal(im.Rgba, IcoCodec.Extract(ico, 16).Raster!.Rgba);
    }

    [Fact]
    public void Converte_png_svg_e_mantem_ico()
    {
        using var lab = new Lab();
        Assert.Equal(7, IcoCodec.ReadEntries(lab.Factory.FromBytes(lab.Png(300)), false).Count);
        Assert.Equal(7, IcoCodec.ReadEntries(lab.Factory.FromBytes(Encoding.UTF8.GetBytes(Lab.Svg())), false).Count);
        var ico = lab.Ico();
        Assert.Same(ico, lab.Factory.FromBytes(ico));
    }

    [Theory]
    [InlineData("<svg xmlns='http://www.w3.org/2000/svg'><script>alert(1)</script></svg>")]
    [InlineData("<svg xmlns='http://www.w3.org/2000/svg' onload='x()'><rect/></svg>")]
    [InlineData("<svg xmlns='http://www.w3.org/2000/svg' xmlns:xlink='http://www.w3.org/1999/xlink'><use xlink:href='http://exemplo.com/a.svg#b'/></svg>")]
    [InlineData("<svg xmlns='http://www.w3.org/2000/svg'><image href='file:///C:/x.png'/></svg>")]
    [InlineData("<svg xmlns='http://www.w3.org/2000/svg'><rect fill='url(http://exemplo.com/x)'/></svg>")]
    [InlineData("<svg xmlns='http://www.w3.org/2000/svg'><rect></svg>")]
    public void Recusa_svg_perigoso(string svg) => Assert.Throws<NexoException>(() => SvgGuard.Check(Encoding.UTF8.GetBytes(svg)));

    [Fact]
    public void Entidades_xml_nao_sao_expandidas()
    {
        var bomb = "<!DOCTYPE svg [<!ENTITY a 'xxxxxxxxxx'><!ENTITY b '&a;&a;&a;'>]><svg xmlns='http://www.w3.org/2000/svg'><title>&b;</title></svg>";
        Assert.Throws<NexoException>(() => SvgGuard.Check(Encoding.UTF8.GetBytes(bomb)));
    }

    [Fact]
    public void Recusa_icones_corrompidos()
    {
        using var lab = new Lab();
        var ico = lab.Ico();
        for (var cut = 0; cut < 400; cut += 7) Assert.Throws<NexoException>(() => IcoCodec.ReadEntries(ico.AsSpan(0, cut), false));
        var rnd = new Random(1);
        for (var i = 0; i < 400; i++) // bytes trocados ao acaso: ou é aceito, ou recusado com a mensagem certa
        {
            var bad = ico.ToArray();
            for (var k = 0; k < 6; k++) bad[rnd.Next(0, 200)] = (byte)rnd.Next(256);
            try { foreach (var s in IcoCodec.IconSizes) IcoCodec.Extract(bad, s); } catch (NexoException) { }
        }
    }

    [Fact]
    public void Cursor_guarda_o_ponto_ativo_por_tamanho()
    {
        using var lab = new Lab();
        var cur = lab.Themes.RenderCursor("Crosshair", "minimal", BuiltInRecipes.All[4].Palette);
        foreach (var e in IcoCodec.ReadEntries(cur, cursor: true)) Assert.Equal((e.Width / 2, e.Width / 2), (e.HotX, e.HotY));
    }

    [Fact]
    public void Cursor_animado_ida_e_volta_e_recusa_cabecalho_falso()
    {
        using var lab = new Lab();
        var ani = lab.Themes.RenderCursor("Wait", "neon", BuiltInRecipes.All[9].Palette);
        var (frames, jiffies) = AniCodec.Decode(ani);
        Assert.Equal((CursorArt.AnimationFrames, 4), (frames.Count, jiffies));
        var bad = ani.ToArray();
        bad[16] = 200; // tamanho do bloco "anih" diferente de 36: técnica usada em ataques antigos
        Assert.Throws<NexoException>(() => AniCodec.Decode(bad));
        Assert.Throws<NexoException>(() => AniCodec.Decode(ani[..100]));
    }

    [Theory]
    [MemberData(nameof(Styles))]
    public void Todo_estilo_desenha_todas_as_posicoes(string style)
    {
        var p = BuiltInRecipes.All.First(r => r.Id == style).Palette;
        foreach (var small in new[] { true, false })
        {
            foreach (var s in IconSlots.All) SvgGuard.Check(Encoding.UTF8.GetBytes(IconArt.Slot(s.Id, style, p, small)));
            foreach (var g in Glyphs.All) SvgGuard.Check(Encoding.UTF8.GetBytes(IconArt.Folder(style, IconPainter.PaletteFor(style, Rgb.Parse("#C8553D")), g.Id, small)));
            SvgGuard.Check(Encoding.UTF8.GetBytes(IconArt.Tile(style, p, small)));
        }
        foreach (var c in CursorRoles.All) SvgGuard.Check(Encoding.UTF8.GetBytes(CursorArt.Draw(c.Id, style, p)));
    }
    public static IEnumerable<object?[]> Styles => ArtStyles.All.Select(s => new object?[] { s.Id });

    [Fact]
    public void Biblioteca_importa_favorita_e_remove()
    {
        using var lab = new Lab();
        var lib = new IconLibrary(lab.Paths, () => lab.Index, lab.Factory, lab.Renderer);
        var icon = lib.Import(lab.Write("Meu ícone é ótimo.png", lab.Png(128)));
        lib.SetFavorite(icon.Id, true);
        File.Delete(lab.Temp["Meu ícone é ótimo.png"]); // a origem pode sumir
        var stored = Assert.Single(lib.Imported());
        Assert.True(stored.Favorite && File.Exists(stored.Path));
        Assert.Equal("Meu ícone é ótimo", stored.Name);
        lib.Remove(stored);
        Assert.Empty(lib.Imported());
        Assert.False(File.Exists(stored.Path));
    }

    [Fact]
    public void Papel_de_parede_webp_e_convertido()
    {
        using var lab = new Lab();
        var lib = new WallpaperLibrary(lab.Paths, "", lab.Renderer, () => lab.Index);
        // WebP sem perdas de 1 × 1 pixel.
        var webp = Convert.FromBase64String("UklGRhoAAABXRUJQVlA4TA0AAAAvAAAAEAcQERGIiP4HAA==");
        var w = lib.Import(lab.Write("a.webp", webp));
        Assert.Equal(".jpg", Path.GetExtension(w.Path));
        Assert.Equal(".jpg", ImageProbe.Detect(File.ReadAllBytes(w.Path)));
        Assert.Throws<NexoException>(() => lib.Import(lab.Write("falso.jpg", Encoding.ASCII.GetBytes("não é imagem"))));
    }
}
