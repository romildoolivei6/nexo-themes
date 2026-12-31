$ErrorActionPreference='Continue'
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class N { [DllImport("shell32.dll")] public static extern void SHChangeNotify(int e,uint f,IntPtr a,IntPtr b); [DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint a,uint b,IntPtr c,uint d); [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr SendMessageTimeout(IntPtr w,uint m,IntPtr p,string l,uint f,uint t,out IntPtr r); }
'@
$ico=(Resolve-Path diag\n.ico).Path; $s=(mkdir s -Force).FullName; $u=$env:USERPROFILE
mkdir "$u\comum","$u\cheia" -Force|Out-Null; copy docs\capturas\temas.jpg "$u\cheia\"; copy docs\capturas\pastas.jpg "$u\cheia\"
$x='HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer'
foreach($c in '{f874310e-b6b7-47dc-bc84-b9e6b38f5903}','{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}'){ "$c"; (Get-ItemProperty "Registry::HKEY_CLASSES_ROOT\CLSID\$c\DefaultIcon" -EA SilentlyContinue).'(default)'; Test-Path "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace\$c","$x\Desktop\NameSpace\$c","HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace_36354489\$c" }
"Directory: $((Get-ItemProperty Registry::HKEY_CLASSES_ROOT\Directory\DefaultIcon).'(default)')  Folder: $((Get-ItemProperty Registry::HKEY_CLASSES_ROOT\Folder\DefaultIcon).'(default)')"
# item de nuvem de mentira, registrado como o OneDrive registra
$n='{11111111-2222-3333-4444-555555555555}'; $k="HKCU:\Software\Classes\CLSID\$n"
ni "$k\DefaultIcon" -Force|Out-Null; sp "$k" '(default)' 'Nuvem - empresa'; sp "$k\DefaultIcon" '(default)' 'C:\Windows\System32\imageres.dll,-1043'; ni "$k\InProcServer32" -Force|Out-Null; sp "$k\InProcServer32" '(default)' 'C:\Windows\system32\shell32.dll'
sp $k 'System.IsPinnedToNameSpaceTree' 1 -Type DWord; ni "$k\Instance\InitPropertyBag" -Force|Out-Null; sp "$k\Instance" 'CLSID' '{0E5AAE11-A475-4c5b-AB00-C66DE400274E}'; sp "$k\Instance\InitPropertyBag" 'Attributes' 17 -Type DWord; sp "$k\Instance\InitPropertyBag" 'TargetFolderPath' "$u\comum"; ni "$k\ShellFolder" -Force|Out-Null; sp "$k\ShellFolder" 'FolderValueFlags' 0x28 -Type DWord; sp "$k\ShellFolder" 'Attributes' ([int]0xF080004D) -Type DWord
ni "$x\Desktop\NameSpace\$n" -Force|Out-Null; sp "$x\Desktop\NameSpace\$n" '(default)' 'Nuvem - empresa'
function P($r){ pwsh -NoProfile -File diag\probe.ps1 $r $s }
function Aviso { [N]::SHChangeNotify(0x08000000,0x1000,0,0); [N]::SystemParametersInfo(0x58,0,0,2)|Out-Null; $o=[IntPtr]::Zero; [N]::SendMessageTimeout(0xffff,0x1A,0x2A,'WindowMetrics',2,2000,[ref]$o)|Out-Null; Start-Sleep 3 }
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
function Tela($n){ $b=[System.Windows.Forms.Screen]::PrimaryScreen.Bounds; $m=New-Object System.Drawing.Bitmap $b.Width,$b.Height; [System.Drawing.Graphics]::FromImage($m).CopyFromScreen(0,0,0,0,$m.Size); $m.Save("$s\tela-$n.png") }
(New-Object -ComObject Shell.Application).MinimizeAll()
Start-Process explorer.exe $u; Start-Sleep 8

$m='HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Shell Icons'
function Def($k,$nome){ ni $k -Force|Out-Null; sp $k $nome "$ico,0" -Type ExpandString }
function Metricas { $o=[IntPtr]::Zero; [N]::SendMessageTimeout(0xffff,0x1A,0x2A,'WindowMetrics',2,5000,[ref]$o)|Out-Null }
function Reconstruir { $w='HKCU:\Control Panel\Desktop\WindowMetrics'; $v=(gp $w).'Shell Icon Size'; if(-not $v){$v='32'}; "tamanho $v"; sp $w 'Shell Icon Size' ([string]([int]$v+1)); Metricas; Start-Sleep -m 700; sp $w 'Shell Icon Size' $v; Metricas; [N]::SHChangeNotify(0x08000000,0x1000,0,0); Start-Sleep 4 }
function Grande { foreach($w in (New-Object -ComObject Shell.Application).Windows()){ try{ $w.Document.CurrentViewMode=1; $w.Document.IconSize=96 }catch{"$_"} }; Start-Sleep 4 }
Tela 'a0'
Def $m '3'; sp $m '4' "$ico,0" -Type ExpandString
foreach($c in '{f874310e-b6b7-47dc-bc84-b9e6b38f5903}','{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}',$n){ Def "$x\CLSID\$c\DefaultIcon" '(default)' }
Reconstruir; Tela 'a1-tamanho'; Grande; Tela 'a2-tamanho-grande'
Add-Type @"
using System; using System.Runtime.InteropServices; using System.Diagnostics;
public static class RM { [StructLayout(LayoutKind.Sequential)] public struct UP { public int id; public System.Runtime.InteropServices.ComTypes.FILETIME t; }
 [DllImport("rstrtmgr.dll",CharSet=CharSet.Unicode)] static extern int RmStartSession(out uint h,int f,System.Text.StringBuilder k); [DllImport("rstrtmgr.dll")] static extern int RmEndSession(uint h);
 [DllImport("rstrtmgr.dll")] static extern int RmRegisterResources(uint h,uint nf,string[] f,uint na,UP[] a,uint ns,string[] s); [DllImport("rstrtmgr.dll")] static extern int RmShutdown(uint h,uint f,IntPtr c); [DllImport("rstrtmgr.dll")] static extern int RmRestart(uint h,int f,IntPtr c);
 [DllImport("kernel32.dll")] static extern bool GetProcessTimes(IntPtr p,out System.Runtime.InteropServices.ComTypes.FILETIME a,out System.Runtime.InteropServices.ComTypes.FILETIME b,out System.Runtime.InteropServices.ComTypes.FILETIME c,out System.Runtime.InteropServices.ComTypes.FILETIME d);
 public static string Go(){ uint h; var k=new System.Text.StringBuilder(64); int r=RmStartSession(out h,0,k); var ps=Process.GetProcessesByName("explorer"); var u=new UP[ps.Length]; for(int i=0;i<ps.Length;i++){ System.Runtime.InteropServices.ComTypes.FILETIME a,b,c,d; GetProcessTimes(ps[i].Handle,out a,out b,out c,out d); u[i].id=ps[i].Id; u[i].t=a; }
  int g=RmRegisterResources(h,0,null,(uint)u.Length,u,0,null); int s=RmShutdown(h,0,IntPtr.Zero); int t=RmRestart(h,0,IntPtr.Zero); RmEndSession(h); return ps.Length+" explorer; inicio "+r+" registro "+g+" encerrar "+s+" reiniciar "+t; } }
"@
$t=[Diagnostics.Stopwatch]::StartNew(); [RM]::Go(); "levou $($t.ElapsedMilliseconds) ms"; Start-Sleep 8; "explorers: $((Get-Process explorer -EA SilentlyContinue).Count)"; Tela 'b0-rm'
if(-not (New-Object -ComObject Shell.Application).Windows().Count){ Start-Process explorer.exe $u; Start-Sleep 7 }; Tela 'b1-rm-janela'; Grande; Tela 'b2-rm-grande'
ri $m -Recurse; Reconstruir; Tela 'c-removido-tamanho'
exit 0
