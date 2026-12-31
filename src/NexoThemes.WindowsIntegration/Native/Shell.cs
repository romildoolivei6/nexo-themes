using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using static NexoThemes.WindowsIntegration.Native.NativeMethods;

namespace NexoThemes.WindowsIntegration.Native;

/// <summary>Envoltório das chamadas do Shell, com liberação correta de memória e objetos COM.</summary>
static class Shell
{
    public static void NotifyItem(string path)
    {
        SHChangeNotify(SHCNE_UPDATEITEM, SHCNF_PATHW | SHCNF_FLUSHNOWAIT, path, 0);
        if (Path.GetDirectoryName(path) is { } parent) SHChangeNotify(SHCNE_UPDATEDIR, SHCNF_PATHW | SHCNF_FLUSHNOWAIT, parent, 0);
    }

    /// <summary>Pede ao Explorador que releia os ícones, sem reiniciá-lo.</summary>
    public static void NotifyIconsChanged() => SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST | SHCNF_FLUSHNOWAIT, 0, 0);

    public static void BroadcastSetting(string area) =>
        SendMessageTimeout(HWND_BROADCAST, WM_SETTINGCHANGE, 0, area, SMTO_ABORTIFHUNG, 1000, out _);

    public static string? TakeString(nint p)
    {
        if (p == 0) return null;
        try { return Marshal.PtrToStringUni(p); }
        finally { Marshal.FreeCoTaskMem(p); }
    }

    public static string? KnownFolder(Guid id) => SHGetKnownFolderPath(id, 0x4000 /* não verificar */, 0, out var p) == 0 ? TakeString(p) : null;

    /// <summary>Local do ícone que o Explorador resolveria para o caminho.</summary>
    public static (string File, int Index) IconLocation(string path)
    {
        var info = new SHFILEINFO();
        SHGetFileInfo(path, 0, ref info, Marshal.SizeOf<SHFILEINFO>(), SHGFI_ICONLOCATION);
        return (info.DisplayName ?? "", info.IconIndex);
    }

    public static void UseShortcut(string path, bool write, Action<IShellLinkW> action)
    {
        var link = (IShellLinkW)new ShellLinkClass();
        try
        {
            var file = (IPersistFile)link;
            file.Load(path, write ? 2 : 0);
            action(link);
            if (write) file.Save(path, true);
        }
        finally { Marshal.FinalReleaseComObject(link); }
    }

    public static (string Icon, int Index) ShortcutIcon(string path)
    {
        var sb = new StringBuilder(1024);
        var index = 0;
        UseShortcut(path, false, l => l.GetIconLocation(sb, sb.Capacity, out index));
        return (sb.ToString(), index);
    }

    /// <summary>Imagem que o Explorador mostra para o item, em BGRA de cima para baixo.</summary>
    public static (int Width, int Height, byte[] Bgra)? ItemImage(string parsingName, int size)
    {
        IShellItemImageFactory? factory = null;
        nint bitmap = 0;
        try
        {
            SHCreateItemFromParsingName(parsingName, 0, typeof(IShellItemImageFactory).GUID, out factory);
            // SIIGBF_ICONONLY: o ícone, nunca a miniatura do conteúdo.
            if (factory.GetImage(new SIZE { Width = size, Height = size }, 0x4, out bitmap) != 0 || bitmap == 0) return null;
            return ReadBitmap(bitmap);
        }
        catch (Exception e) when (e is COMException or FileNotFoundException or DirectoryNotFoundException or UnauthorizedAccessException or ArgumentException) { return null; }
        finally
        {
            if (bitmap != 0) DeleteObject(bitmap);
            if (factory is not null) Marshal.ReleaseComObject(factory);
        }
    }

    static (int, int, byte[])? ReadBitmap(nint bitmap)
    {
        if (GetObject(bitmap, Marshal.SizeOf<BITMAP>(), out var b) == 0 || b.Width <= 0) return null;
        int w = b.Width, h = Math.Abs(b.Height);
        var info = new BITMAPINFOHEADER { Size = Marshal.SizeOf<BITMAPINFOHEADER>(), Width = w, Height = -h, Planes = 1, BitCount = 32 };
        // GetDIBits grava também a tabela de cores depois do cabeçalho em alguns formatos; em 32 bits BI_RGB, não.
        var bits = new byte[w * h * 4];
        var dc = GetDC(0);
        try { return GetDIBits(dc, bitmap, 0, (uint)h, bits, ref info, 0) == 0 ? null : (w, h, bits); }
        finally { ReleaseDC(0, dc); }
    }
}
