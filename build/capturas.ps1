<#
  Abre o aplicativo compilado e fotografa cada tela real. Grava em docs\capturas.
  Uso: .\build\capturas.ps1 -App artifacts\app\NexoThemes.exe
#>
param([Parameter(Mandatory)][string]$App, [string]$Destino = 'docs\capturas', [string]$Tema = 'Dark', [string]$Aplicar = '')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class Janela {
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h, int x, int y, int w, int a, bool r);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
  [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int s);
  public struct RECT { public int L, T, R, B; }
}
'@
[Janela]::SetProcessDPIAware() | Out-Null
$App = (Resolve-Path $App).Path
New-Item $Destino -ItemType Directory -Force | Out-Null
if ($Aplicar) {
    # Usa os dados reais do usuário, para o desinstalador ter o que restaurar.
    $dados = Join-Path $env:LOCALAPPDATA 'NexoThemes'
    Remove-Item Env:NEXOTHEMES_DADOS -ErrorAction SilentlyContinue
} else {
    $dados = Join-Path ([IO.Path]::GetTempPath()) ('nexo-capturas-' + [guid]::NewGuid().ToString('N'))
    $env:NEXOTHEMES_DADOS = $dados
}
New-Item $dados -ItemType Directory -Force | Out-Null
@{ theme = $Tema.ToLower(); windowWidth = 1280; windowHeight = 820 } | ConvertTo-Json | Set-Content (Join-Path $dados 'configuracoes.json') -Encoding utf8
$p = Start-Process $App -PassThru
for ($i = 0; $i -lt 60 -and -not $p.MainWindowHandle; $i++) { Start-Sleep -Milliseconds 500; $p.Refresh(); if ($p.HasExited) { throw "O aplicativo encerrou ao abrir (código $($p.ExitCode))." } }
if (-not $p.MainWindowHandle) { throw 'A janela não apareceu.' }
[Janela]::MoveWindow($p.MainWindowHandle, 40, 30, 1280, 820, $true) | Out-Null

[Janela]::SetCursorPos(1910, 1070) | Out-Null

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
if ($Aplicar) {
    # Clica no botão da janela, como uma pessoa faria.
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
    # Pasta com nomes comuns, aberta antes, para conferir se volta depois que o Explorador reabre.
    $comuns = Join-Path $env:USERPROFILE 'Projetos'
    '01. Cursos', '02. Contratos', '03. Laudos', '04. Fotos da obra', '05. Notas fiscais' | ForEach-Object { New-Item (Join-Path $comuns $_) -ItemType Directory -Force | Out-Null }
    Set-Content (Join-Path $comuns '01. Cursos\leia.txt') 'conteúdo'
    Start-Process explorer.exe $comuns
    Start-Sleep 5
    Start-Process $App -ArgumentList '--pagina', "tema:$Aplicar" -Wait
    Start-Sleep 6
    $janela = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
    function Clicar($nome) {
        $c = New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::NameProperty), $nome
        $b = $janela.FindAll([System.Windows.Automation.TreeScope]::Descendants, $c) | Where-Object { $_.Current.ControlType -eq [System.Windows.Automation.ControlType]::Button } | Select-Object -First 1
        if (-not $b) { throw "Botão não encontrado: $nome" }
        $b.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    }
    Clicar 'Aplicar tema'
    # O aviso abre em uma janela própria, depois que o tema termina de ser aplicado.
    $raiz = [System.Windows.Automation.AutomationElement]::RootElement
    $doApp = New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::ProcessIdProperty), $p.Id
    $nome = New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::NameProperty), 'Reabrir agora'
    $reabrir = $null
    for ($i = 0; $i -lt 90 -and -not $reabrir; $i++) {
        Start-Sleep 1
        foreach ($w in $raiz.FindAll([System.Windows.Automation.TreeScope]::Children, $doApp)) { if (-not $reabrir) { $reabrir = $w.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $nome) } }
    }
    if (-not $reabrir) { throw 'O aviso para reabrir o Explorador não apareceu.' }
    Foto 'reabrir' 500
    $antes = (Get-Process explorer).Id
    $reabrir.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep 14
    $agora = Get-Process explorer -ErrorAction SilentlyContinue
    if (-not $agora -or ($agora.Id | Where-Object { $_ -in $antes })) { throw 'O Explorador não foi reaberto.' }
    $voltou = @((New-Object -ComObject Shell.Application).Windows() | Where-Object { $_.LocationURL -like '*Projetos' }).Count
    if ($voltou -ne 1) { throw "A pasta aberta deveria voltar uma vez; voltou $voltou." }
    (New-Object -ComObject Shell.Application).Windows() | ForEach-Object { [Janela]::ShowWindow([IntPtr]$_.HWND, 6) | Out-Null }
    Foto 'aplicado' 1500
    Start-Process $App -ArgumentList '--pagina', 'inicio' -Wait
    Foto 'aplicado-inicio' 4000
    Start-Process $App -ArgumentList '--pagina', 'restauracao' -Wait
    Foto 'aplicado-restauracao' 3000
    [Janela]::ShowWindow($p.MainWindowHandle, 6) | Out-Null
    (New-Object -ComObject Shell.Application).MinimizeAll()
    Start-Sleep 1
    function Tela($nome) {
        $tela = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
        $bmp = New-Object System.Drawing.Bitmap $tela.Width, $tela.Height
        $g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen(0, 0, 0, 0, $bmp.Size)
        $bmp.Save((Join-Path (Resolve-Path $Destino) "$nome.png"))
    }
    Start-Process explorer.exe $env:USERPROFILE
    Start-Sleep 7
    Tela 'aplicado-windows'
    (New-Object -ComObject Shell.Application).MinimizeAll()
    Start-Process explorer.exe $comuns
    Start-Sleep 6
    Tela 'aplicado-pastas'
    $p.CloseMainWindow() | Out-Null
    if (-not $p.WaitForExit(8000)) { $p.Kill() }
    $registro = Get-ChildItem (Join-Path $dados 'Registros') -Filter *.log | Get-Content
    $registro
    if ($registro -match ' ERRO ') { throw 'O registro do aplicativo contém erros.' }
    return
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
