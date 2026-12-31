param($rotulo,$pasta)
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class S {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] public struct FI { public IntPtr h; public int i; public uint a; [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string d; [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)] public string t; }
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr SHGetFileInfo(string p,uint a,ref FI f,int s,uint fl);
 [ComImport,Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface IF { [PreserveSig] int GetImage(long size,int flags,out IntPtr b); }
 [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)] public static extern void SHCreateItemFromParsingName(string p,IntPtr c,[MarshalAs(UnmanagedType.LPStruct)] Guid g,[MarshalAs(UnmanagedType.Interface)] out IF i);
 public static string Loc(string p){ var f=new FI(); SHGetFileInfo(p,0,ref f,Marshal.SizeOf<FI>(),0x1000); return f.d+","+f.i; }
 public static IntPtr Img(string p,int fl){ IF i; SHCreateItemFromParsingName(p,IntPtr.Zero,typeof(IF).GUID,out i); IntPtr b; i.GetImage(96L|(96L<<32),fl,out b); return b; }
}
'@
$alvos=[ordered]@{ vazia="$env:USERPROFILE\comum"; cheia="$env:USERPROFILE\cheia"; inicio='::{f874310e-b6b7-47dc-bc84-b9e6b38f5903}'; galeria='::{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}'; nuvem='::{11111111-2222-3333-4444-555555555555}' }
foreach($k in $alvos.Keys){ foreach($fl in 4,0){ if($fl -eq 0 -and $k -ne 'cheia'){continue}
  $h=''; try { $b=[System.Drawing.Image]::FromHbitmap([S]::Img($alvos[$k],$fl)); $m=New-Object IO.MemoryStream; $b.Save($m,[System.Drawing.Imaging.ImageFormat]::Bmp); $b.Save("$pasta\$($rotulo.Split(' ')[0])-$k-$fl.png"); $h=[BitConverter]::ToString([Security.Cryptography.MD5]::HashData($m.ToArray())).Substring(0,11) } catch { $h="erro" }
  "{0,-30} {1,-8} {2} {3} img={4}" -f $rotulo,$k,$fl,([S]::Loc($alvos[$k])),$h } }
