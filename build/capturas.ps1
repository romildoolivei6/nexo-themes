<#
  Abre o aplicativo compilado e fotografa cada tela real. Grava em docs\capturas.
  Uso: .\build\capturas.ps1 -App artifacts\app\NexoThemes.exe
#>
param([Parameter(Mandatory)][string]$App, [string]$Destino = 'docs\capturas', [string]$Tema = 'Dark')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class Janela {
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h, int x, int y, int w, int a, bool r);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int s);
  public struct RECT { public int L, T, R, B; }
}
'@
[Janela]::SetProcessDPIAware() | Out-Null
$App = (Resolve-Path $App).Path
New-Item $Destino -ItemType Directory -Force | Out-Null
$dados = Join-Path ([IO.Path]::GetTempPath()) ('nexo-capturas-' + [guid]::NewGuid().ToString('N'))
New-Item $dados -ItemType Directory | Out-Null
$env:NEXOTHEMES_DADOS = $dados
@{ theme = $Tema.ToLower(); windowWidth = 1280; windowHeight = 820 } | ConvertTo-Json | Set-Content (Join-Path $dados 'configuracoes.json') -Encoding utf8
$p = Start-Process $App -PassThru
for ($i = 0; $i -lt 60 -and -not $p.MainWindowHandle; $i++) { Start-Sleep -Milliseconds 500; $p.Refresh(); if ($p.HasExited) { throw "O aplicativo encerrou ao abrir (código $($p.ExitCode))." } }
if (-not $p.MainWindowHandle) { throw 'A janela não apareceu.' }
[Janela]::MoveWindow($p.MainWindowHandle, 40, 30, 1280, 820, $true) | Out-Null

function Foto($nome, $espera) {
    Start-Sleep -Milliseconds $espera
    [Janela]::SetForegroundWindow($p.MainWindowHandle) | Out-Null
    Start-Sleep -Milliseconds 300
    $r = New-Object Janela+RECT
    [Janela]::DwmGetWindowAttribute($p.MainWindowHandle, 9, [ref]$r, 16) | Out-Null
    $bmp = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($r.L, $r.T, 0, 0, $bmp.Size)
    $bmp.Save((Join-Path (Resolve-Path $Destino) "$nome.png"))
    $g.Dispose(); $bmp.Dispose()
}
Foto 'inicio' 5000
$p.Refresh(); "Memória na tela inicial: {0:N0} MB em uso, {1:N0} MB privados" -f ($p.WorkingSet64 / 1MB), ($p.PrivateMemorySize64 / 1MB)
$telas = [ordered]@{ temas = 3000; 'tema:aurora' = 6000; pastas = 3000; unidades = 2500; icones = 20000; papeis = 4000; cursores = 4000; 'meus-temas' = 2000; editor = 6000; restauracao = 2000; configuracoes = 2000 }
foreach ($t in $telas.Keys) {
    Start-Process $App -ArgumentList '--pagina', $t -Wait
    Foto ($t -replace 'tema:.*', 'tema') $telas[$t]
}
$p.Refresh(); "Memória após abrir todas as telas: {0:N0} MB em uso, {1:N0} MB privados" -f ($p.WorkingSet64 / 1MB), ($p.PrivateMemorySize64 / 1MB)
$p.CloseMainWindow() | Out-Null
if (-not $p.WaitForExit(8000)) { $p.Kill() }
$registro = Get-ChildItem (Join-Path $dados 'Registros') -Filter *.log | Get-Content
$registro
if ($registro -match ' ERRO ') { throw 'O registro do aplicativo contém erros.' }
Remove-Item $dados -Recurse -Force -ErrorAction SilentlyContinue
