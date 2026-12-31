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
P '0 original'; Tela '0'
function Def($k,$nome){ ni $k -Force|Out-Null; sp $k $nome "$ico,0" -Type ExpandString }
Def 'HKCU:\Software\Classes\Directory\DefaultIcon' '(default)'; P '1 HKCU Directory'; Aviso; Tela '1'; ri 'HKCU:\Software\Classes\Directory\DefaultIcon' -Recurse
Def 'HKCU:\Software\Classes\Folder\DefaultIcon' '(default)'; P '2 HKCU Folder'; ri 'HKCU:\Software\Classes\Folder\DefaultIcon' -Recurse
Def "$x\Shell Icons" '3'; sp "$x\Shell Icons" '4' "$ico,0"; P '3 HKCU Shell Icons'; Aviso; Tela '3'; ri "$x\Shell Icons" -Recurse
Aviso; P '3b removido'
$m='HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Shell Icons'
Def $m '3'; sp $m '4' "$ico,0"; P '4 HKLM Shell Icons'; Aviso; Tela '4'; ie4uinit.exe -show; Start-Sleep 3; Tela '4b'; ri $m -Recurse
foreach($c in '{f874310e-b6b7-47dc-bc84-b9e6b38f5903}','{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}',$n){ Def "$x\CLSID\$c\DefaultIcon" '(default)' }; P '5 HKCU Explorer CLSID'; Aviso; Tela '5'
Def 'HKCU:\Software\Classes\Directory\DefaultIcon' '(default)'; Get-Process explorer | Stop-Process -Force; Start-Sleep 6; Start-Process explorer.exe $u; Start-Sleep 8; P '6 tudo + reinicio'; Tela '6'
exit 0
