<#
  Compila o Nexo Themes no Windows: testes, aplicativo, instalador e versão portátil.
  Uso: .\build\compilar.ps1 [-SemTestes]
  Requer .NET SDK 10 e Inno Setup 6.3 ou mais novo.
#>
param([switch]$SemTestes)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot)

$versao = ([xml](Get-Content Directory.Build.props)).Project.PropertyGroup.Version
$saida = Join-Path (Get-Location) 'artifacts'
$app = Join-Path $saida 'app'
Remove-Item $saida -Recurse -Force -ErrorAction SilentlyContinue

if (-not $SemTestes) {
    dotnet test tests/NexoThemes.Tests -c Release --logger 'console;verbosity=normal' --logger 'trx;LogFileName=resultado.trx'
    if ($LASTEXITCODE) { throw 'Os testes falharam.' }
}

dotnet publish src/NexoThemes.UI -c Release -r win-x64 --self-contained true -p:PublishReadyToRun=true -p:DebugType=none -o $app
if ($LASTEXITCODE) { throw 'A publicação falhou.' }
Copy-Item LICENSE, THIRD-PARTY-NOTICES.md $app

$iscc = @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe", "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 não encontrado: https://jrsoftware.org/isdl.php' }
& $iscc /Qp "/DVersao=$versao" "/DOrigem=$app" "/DSaida=$saida" src/NexoThemes.Installer/NexoThemes.iss
if ($LASTEXITCODE) { throw 'O instalador não foi gerado.' }

# A presença de portatil.txt faz o aplicativo guardar a biblioteca ao lado do executável.
$portatil = Join-Path $saida 'Nexo Themes'
Copy-Item $app $portatil -Recurse
'Versão portátil do Nexo Themes. Mantenha este arquivo.' | Set-Content (Join-Path $portatil 'portatil.txt') -Encoding utf8
Compress-Archive $portatil (Join-Path $saida 'NexoThemes-Portatil.zip')
Remove-Item $portatil -Recurse -Force

Get-ChildItem $saida -File | ForEach-Object { '{0,-28} {1,8:N1} MB' -f $_.Name, ($_.Length / 1MB) }
