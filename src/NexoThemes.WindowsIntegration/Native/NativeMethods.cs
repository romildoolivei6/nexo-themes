using System.Runtime.InteropServices;
using System.Text;

namespace NexoThemes.WindowsIntegration.Native;

/// <summary>Assinaturas das APIs documentadas do Windows usadas pelo aplicativo.</summary>
static class NativeMethods
{
    // ---- Shell ----
    public const int SHCNE_ASSOCCHANGED = 0x08000000, SHCNE_UPDATEITEM = 0x00002000, SHCNE_UPDATEDIR = 0x00001000, SHCNE_UPDATEIMAGE = 0x00008000;
    public const uint SHCNF_IDLIST = 0, SHCNF_PATHW = 0x0005, SHCNF_FLUSHNOWAIT = 0x3000, SHCNF_FLUSH = 0x1000;

    [DllImport("shell32.dll")] public static extern void SHChangeNotify(int eventId, uint flags, nint item1, nint item2);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern void SHChangeNotify(int eventId, uint flags, string item1, nint item2);
    [DllImport("shell32.dll")] public static extern int SHGetKnownFolderPath(in Guid id, uint flags, nint token, out nint path);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    public static extern void SHCreateItemFromParsingName(string path, nint bindContext, in Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory item);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHParseDisplayName(string name, nint bindContext, out nint pidl, uint attributesIn, out uint attributesOut);
    [DllImport("shell32.dll")] public static extern int SHCreateShellItemArrayFromIDLists(uint count, [MarshalAs(UnmanagedType.LPArray)] nint[] pidls, [MarshalAs(UnmanagedType.Interface)] out IShellItemArray array);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHQueryRecycleBin(string? root, ref SHQUERYRBINFO info);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern nint SHGetFileInfo(string path, uint attributes, ref SHFILEINFO info, int size, uint flags);
    public const uint SHGFI_ICONLOCATION = 0x1000;

    [StructLayout(LayoutKind.Sequential)]
    public struct SHQUERYRBINFO { public int Size; public long Bytes; public long Items; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct SHFILEINFO
    {
        public nint Icon; public int IconIndex; public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string DisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string TypeName;
    }

    // ---- Usuário ----
    public const uint SPI_SETDESKWALLPAPER = 0x14, SPI_SETCURSORS = 0x57, SPI_GETHIGHCONTRAST = 0x42;
    public const uint SPIF_UPDATEINIFILE = 1, SPIF_SENDCHANGE = 2;
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool SystemParametersInfo(uint action, uint param, string? value, uint flags);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool SystemParametersInfo(uint action, uint param, nint value, uint flags);
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)] public static extern bool SystemParametersInfo(uint action, uint param, ref HIGHCONTRAST value, uint flags);
    [StructLayout(LayoutKind.Sequential)] public struct HIGHCONTRAST { public int Size; public uint Flags; public nint Scheme; }

    public const nint HWND_BROADCAST = 0xFFFF;
    public const uint WM_SETTINGCHANGE = 0x1A, SMTO_ABORTIFHUNG = 2;
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern nint SendMessageTimeout(nint window, uint message, nint w, string l, uint flags, uint timeout, out nint result);

    // ---- Discos ----
    public const uint IOCTL_STORAGE_QUERY_PROPERTY = 0x2D1400;
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle device, uint code, ref STORAGE_PROPERTY_QUERY input, int inputSize, byte[] output, int outputSize, out int returned, nint overlapped);
    [StructLayout(LayoutKind.Sequential)] public struct STORAGE_PROPERTY_QUERY { public int PropertyId; public int QueryType; public byte Extra; }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetPrivateProfileString(string section, string key, string? fallback, StringBuilder value, int size, string file);

    // ---- GDI, para ler miniaturas do Shell ----
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(nint handle);
    [DllImport("gdi32.dll")] public static extern int GetObject(nint handle, int size, out BITMAP bitmap);
    [DllImport("gdi32.dll")] public static extern int GetDIBits(nint dc, nint bitmap, uint start, uint lines, byte[]? bits, ref BITMAPINFOHEADER info, uint usage);
    [DllImport("user32.dll")] public static extern nint GetDC(nint window);
    [DllImport("user32.dll")] public static extern int ReleaseDC(nint window, nint dc);
    [StructLayout(LayoutKind.Sequential)] public struct BITMAP { public int Type, Width, Height, WidthBytes; public short Planes, BitsPixel; public nint Bits; }
    [StructLayout(LayoutKind.Sequential)]
    public struct BITMAPINFOHEADER
    {
        public int Size, Width, Height; public short Planes, BitCount;
        public int Compression, SizeImage, XPels, YPels, ClrUsed, ClrImportant;
    }
}

[StructLayout(LayoutKind.Sequential)] struct SIZE { public int Width, Height; }
[StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }

[ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out nint bitmap); }

[ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IShellItem
{
    void BindToHandler(nint pbc, in Guid bhid, in Guid riid, out nint ppv);
    void GetParent(out IShellItem parent);
    [PreserveSig] int GetDisplayName(uint form, out nint name);
    void GetAttributes(uint mask, out uint attributes);
    void Compare(IShellItem other, uint hint, out int order);
}

[ComImport, Guid("b63ea76d-1f85-456f-a19c-48159efa858b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IShellItemArray
{
    void BindToHandler(nint pbc, in Guid bhid, in Guid riid, out nint ppv);
    void GetPropertyStore(int flags, in Guid riid, out nint ppv);
    void GetPropertyDescriptionList(nint key, in Guid riid, out nint ppv);
    void GetAttributes(int flags, uint mask, out uint attributes);
    void GetCount(out uint count);
    void GetItemAt(uint index, out IShellItem item);
    void EnumItems(out nint enumerator);
}

[ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDesktopWallpaper
{
    void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitorId, [MarshalAs(UnmanagedType.LPWStr)] string wallpaper);
    [PreserveSig] int GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitorId, out nint wallpaper);
    [PreserveSig] int GetMonitorDevicePathAt(uint index, out nint monitorId);
    void GetMonitorDevicePathCount(out uint count);
    [PreserveSig] int GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitorId, out RECT rect);
    void SetBackgroundColor(uint color);
    void GetBackgroundColor(out uint color);
    void SetPosition(int position);
    void GetPosition(out int position);
    void SetSlideshow(IShellItemArray items);
    [PreserveSig] int GetSlideshow(out IShellItemArray? items);
    void SetSlideshowOptions(int options, uint tick);
    [PreserveSig] int GetSlideshowOptions(out int options, out uint tick);
    void AdvanceSlideshow([MarshalAs(UnmanagedType.LPWStr)] string? monitorId, int direction);
    [PreserveSig] int GetStatus(out int state);
    void Enable([MarshalAs(UnmanagedType.Bool)] bool enable);
}

[ComImport, Guid("C2CF3110-460E-4fc1-B9D0-8A1C12C9CC7B")] class DesktopWallpaperClass;

[ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IShellLinkW
{
    void GetPath([MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int max, nint findData, uint flags);
    void GetIDList(out nint pidl);
    void SetIDList(nint pidl);
    void GetDescription([MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, int max);
    void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
    void GetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] StringBuilder dir, int max);
    void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
    void GetArguments([MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int max);
    void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
    void GetHotkey(out short hotkey);
    void SetHotkey(short hotkey);
    void GetShowCmd(out int show);
    void SetShowCmd(int show);
    void GetIconLocation([MarshalAs(UnmanagedType.LPWStr)] StringBuilder icon, int max, out int index);
    void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string icon, int index);
    void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
    void Resolve(nint window, uint flags);
    void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
}

[ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLinkClass;
