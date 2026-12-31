$ico=(Resolve-Path "$PSScriptRoot\n.ico").Path
New-Item "$PSScriptRoot\..\saida" -ItemType Directory -Force|Out-Null
$pr="$env:TEMP\p.ps1"
@'
param($d)
Add-Type -AssemblyName System.Drawing
Add-Type "using System;using System.Runtime.InteropServices;public class S{[StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]public struct F{public IntPtr h;public int i;public uint a;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string N;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)]public string t;}[DllImport(`"shell32.dll`",CharSet=CharSet.Unicode)]public static extern IntPtr SHGetFileInfo(string p,uint a,ref F f,int c,uint g);}"
$f=New-Object S+F;[S]::SHGetFileInfo($d,0,[ref]$f,[Runtime.InteropServices.Marshal]::SizeOf($f),0x1000)|Out-Null
$g=New-Object S+F;[S]::SHGetFileInfo($d,0,[ref]$g,[Runtime.InteropServices.Marshal]::SizeOf($g),0x100)|Out-Null
$b=[Drawing.Icon]::FromHandle($g.h).ToBitmap(); "$($f.N),$($f.i) pixel $($b.GetPixel(5,16)) $($b.GetPixel(16,16)) $($b.GetPixel(16,27))"
'@ | Set-Content $pr
$fav=[Environment]::GetFolderPath('Favorites')
function P($n){ "RES $n => " + (powershell -NoProfile -File $pr $fav) }
"RES descricao"; gp "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FolderDescriptions\{1777F761-68AD-4D8A-87BD-30B759FA33DD}" | Out-String | % { $_ -split "`n" } | ? { $_ -match ' : ' -and $_ -notmatch '^PS' } | % { "RES $_" }
"RES comum => " + (powershell -NoProfile -File $pr $PSScriptRoot)
P 'original'
$ini="$fav\desktop.ini"
if(Test-Path $ini){ gc $ini -Force | % { "RES ini $_" }; attrib -h -s $ini }
"[.ShellClassInfo]`r`nIconResource=$ico,0`r`n" | Set-Content $ini -Encoding unicode; attrib +h +s $ini; attrib +r $fav
P 'so com desktop.ini'
$x='HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID'
foreach($c in '{323CA680-C24D-4099-B94D-446DD2D7249E}','{1777F761-68AD-4D8A-87BD-30B759FA33DD}','{d34a6ca6-62c2-4c34-8a7c-14709c1ad938}'){ ni "$x\$c\DefaultIcon" -Force|Out-Null; sp "$x\$c\DefaultIcon" '(default)' "$ico,0"; P "CLSID $c"; ri "$x\$c" -Recurse }
$m='HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Shell Icons'; ni $m -Force|Out-Null
foreach($v in '43','3','4','5'){ sp $m $v "$ico,0"; P "Shell Icons $v"; rp $m $v }
ri $m
