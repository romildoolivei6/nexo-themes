using System.Text;
using NexoThemes.WindowsIntegration;
using NexoThemes.WindowsIntegration.Providers;

namespace NexoThemes.Tests;

public class DesktopIniTests
{
    const string Documents = "\r\n[.ShellClassInfo]\r\nLocalizedResourceName=@%SystemRoot%\\system32\\shell32.dll,-21770\r\nIconResource=%SystemRoot%\\system32\\imageres.dll,-112\r\nIconFile=%SystemRoot%\\system32\\shell32.dll\r\nIconIndex=-235\r\n[ViewState]\r\nMode=\r\n";
    static byte[] Utf16(string s) => [0xFF, 0xFE, .. Encoding.Unicode.GetBytes(s)];

    [Fact]
    public void Troca_so_o_icone_e_devolve_igual()
    {
        var ini = DesktopIni.Parse(Utf16(Documents));
        var before = ini.IconValues();
        ini.SetIcon(@"C:\Usuários\José\ícone.ico");
        var changed = DesktopIni.Parse(ini.ToBytes());
        Assert.Equal(@"C:\Usuários\José\ícone.ico,0", changed.Get("iconresource"));
        Assert.Null(changed.Get("IconFile"));
        Assert.NotNull(changed.Get("LocalizedResourceName"));
        changed.SetIconValues(before);
        Assert.Equal(before, DesktopIni.Parse(changed.ToBytes()).IconValues());
        Assert.Contains("[ViewState]", Encoding.Unicode.GetString(changed.ToBytes()));
    }

    [Fact]
    public void Arquivo_novo_fica_vazio_ao_remover()
    {
        var ini = DesktopIni.Parse(null);
        ini.SetIcon("x.ico");
        Assert.False(ini.IsEmpty);
        ini.SetIconValues([]);
        Assert.True(ini.IsEmpty);
    }

    [Fact]
    public void Atalho_de_internet_preserva_bytes_desconhecidos()
    {
        byte[] original = [.. "[InternetShortcut]\r\nURL=https://exemplo.com/"u8, 0xE7, 0xE3, .. "\r\nIconIndex=3\r\n[Outra]\r\nX=1\r\n"u8];
        var u = UrlFile.Parse(original);
        u.Set("IconFile", @"C:\x.ico");
        u.Set("IconIndex", "0");
        u.Set("IconFile", null);
        u.Set("IconIndex", "3");
        Assert.Equal(original, u.ToBytes());
    }

    [Fact]
    public void Paleta_de_destaque_tem_oito_cores()
    {
        var p = AppearanceProvider.BuildPalette(NexoThemes.Core.Common.Rgb.Parse("#0078D4"));
        Assert.Equal(32, p.Length);
        Assert.Equal([0x00, 0x78, 0xD4, 0xFF], p[12..16]);
    }
}
