; Instalador do Nexo Themes (Inno Setup 6.3 ou mais novo).
; Uso: ISCC /DVersao=1.0.0 /DOrigem=<pasta publicada> /DSaida=<pasta de saída> NexoThemes.iss

#ifndef Versao
  #define Versao "1.0.0"
#endif
#ifndef Origem
  #define Origem "..\..\artifacts\app"
#endif
#ifndef Saida
  #define Saida "..\..\artifacts"
#endif

[Setup]
AppId={{6B0E1C52-9A47-4B8E-9C0B-7F1D2E5A3C94}
AppName=Nexo Themes
AppVersion={#Versao}
AppVerName=Nexo Themes {#Versao}
AppPublisher=Nexo Themes
VersionInfoVersion={#Versao}
; Instala no perfil do usuário: não pede administrador.
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\Nexo Themes
DefaultGroupName=Nexo Themes
DisableProgramGroupPage=yes
DisableDirPage=auto
MinVersion=10.0.17763
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#Saida}
OutputBaseFilename=NexoThemesSetup
SetupIconFile=..\NexoThemes.UI\Assets\NexoThemes.ico
UninstallDisplayIcon={app}\NexoThemes.exe
UninstallDisplayName=Nexo Themes
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ChangesAssociations=yes
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
ptbr.Atalho=Criar atalho na área de trabalho
en.Atalho=Create a desktop shortcut
ptbr.Associar=Abrir arquivos .nexotheme com o Nexo Themes
en.Associar=Open .nexotheme files with Nexo Themes
ptbr.Abrir=Abrir o Nexo Themes
en.Abrir=Open Nexo Themes
ptbr.Tema=Tema do Nexo Themes
en.Tema=Nexo Themes theme
ptbr.Aberto=O Nexo Themes está aberto. Feche-o e clique em OK para continuar.
en.Aberto=Nexo Themes is open. Close it and click OK to continue.
ptbr.Restaurar=Deseja devolver o Windows à aparência original?%n%nSim: restaura ícones, papel de parede, cursores e cores alterados pelo Nexo Themes.%nNão: remove o programa e mantém o tema aplicado.
en.Restaurar=Do you want Windows back to its original look?%n%nYes: restores the icons, wallpaper, cursors and colors changed by Nexo Themes.%nNo: removes the program and keeps the applied theme.
ptbr.Reabrir=O ícone padrão das pastas só volta na tela depois que o Explorador for reaberto. Reabrir agora?%n%nA barra de tarefas some por alguns segundos. Se houver cópia de arquivos em andamento, espere terminar antes de escolher Sim.
en.Reabrir=The default folder icon only comes back on screen after Explorer restarts. Restart it now?%n%nThe taskbar disappears for a few seconds. If files are being copied, wait for them to finish before choosing Yes.
ptbr.RestaurarFalhou=Alguns itens não puderam ser restaurados. Deseja remover o programa mesmo assim?%n%nEscolha Não para abrir o Nexo Themes e ver a tela Restauração.
en.RestaurarFalhou=Some items could not be restored. Remove the program anyway?%n%nChoose No to open Nexo Themes and check the Restore page.
ptbr.Biblioteca=Apagar também seus temas, ícones e imagens salvos no Nexo Themes?
en.Biblioteca=Also delete the themes, icons and images you saved in Nexo Themes?

[Tasks]
Name: "atalho"; Description: "{cm:Atalho}"
Name: "associar"; Description: "{cm:Associar}"

[InstallDelete]
; Remove arquivos de versões anteriores que não existem mais.
Type: filesandordirs; Name: "{app}\Recursos"
Type: files; Name: "{app}\*.dll"

[Files]
Source: "{#Origem}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Nexo Themes"; Filename: "{app}\NexoThemes.exe"
Name: "{userdesktop}\Nexo Themes"; Filename: "{app}\NexoThemes.exe"; Tasks: atalho

[Registry]
Root: HKCU; Subkey: "Software\Classes\.nexotheme"; ValueType: string; ValueData: "NexoThemes.Tema"; Flags: uninsdeletevalue; Tasks: associar
Root: HKCU; Subkey: "Software\Classes\.nexotheme"; Flags: uninsdeletekeyifempty; Tasks: associar
Root: HKCU; Subkey: "Software\Classes\NexoThemes.Tema"; ValueType: string; ValueData: "{cm:Tema}"; Flags: uninsdeletekey; Tasks: associar
Root: HKCU; Subkey: "Software\Classes\NexoThemes.Tema\DefaultIcon"; ValueType: string; ValueData: "{app}\NexoThemes.exe,0"; Tasks: associar
Root: HKCU; Subkey: "Software\Classes\NexoThemes.Tema\shell\open\command"; ValueType: string; ValueData: """{app}\NexoThemes.exe"" ""%1"""; Tasks: associar

[Run]
Filename: "{app}\NexoThemes.exe"; Description: "{cm:Abrir}"; Flags: nowait postinstall skipifsilent
; Depois de uma atualização pedida pelo próprio aplicativo, ele volta a abrir.
Filename: "{app}\NexoThemes.exe"; Flags: nowait; Check: DeveRelancar

[Code]
function TemParametro(Nome: String): Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), Nome) = 0 then
      Result := True;
end;

function DeveRelancar: Boolean;
begin
  Result := TemParametro('/RELANCAR');
end;

function EstaAberto: Boolean;
begin
  Result := CheckForMutexes('NexoThemes.Instancia.' + GetUserNameString);
end;

{ Espera o aplicativo fechar; durante a atualização ele se encerra sozinho. }
function EsperarFechar(Silencioso: Boolean): Boolean;
var
  I: Integer;
begin
  I := 0;
  while EstaAberto and (I < 50) do
  begin
    if (I = 6) and (not Silencioso) then
      if MsgBox(CustomMessage('Aberto'), mbInformation, MB_OKCANCEL) = IDCANCEL then
      begin
        Result := False;
        Exit;
      end;
    Sleep(300);
    I := I + 1;
  end;
  Result := not EstaAberto;
end;

function InitializeSetup: Boolean;
begin
  Result := EsperarFechar(WizardSilent);
end;

function InitializeUninstall: Boolean;
begin
  Result := EsperarFechar(UninstallSilent);
end;

procedure CurUninstallStepChanged(Etapa: TUninstallStep);
var
  Codigo: Integer;
  Restaurar: Boolean;
  Dados, Opcoes, Icone: String;
begin
  if Etapa <> usUninstall then
    Exit;
  Dados := ExpandConstant('{localappdata}\NexoThemes');
  if UninstallSilent then
    Restaurar := TemParametro('/RESTAURAR')
  else
    Restaurar := FileExists(Dados + '\historico.db') and (MsgBox(CustomMessage('Restaurar'), mbConfirmation, MB_YESNO) = IDYES);

  if Restaurar then
  begin
    Opcoes := '--restaurar-tudo';
    { O ícone padrão das pastas só volta na tela com o Explorador reaberto. }
    if not UninstallSilent then
      if RegQueryStringValue(HKLM64, 'SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Shell Icons', '3', Icone) then
        if Pos('nexothemes', Lowercase(Icone)) > 0 then
          if MsgBox(CustomMessage('Reabrir'), mbConfirmation, MB_YESNO) = IDYES then
            Opcoes := Opcoes + ' --reabrir-explorador';
    if (not Exec(ExpandConstant('{app}\NexoThemes.exe'), Opcoes, '', SW_HIDE, ewWaitUntilTerminated, Codigo)) or (Codigo <> 0) then
    begin
      if not UninstallSilent then
        if MsgBox(CustomMessage('RestaurarFalhou'), mbError, MB_YESNO) = IDNO then
          Abort;
    end
    else
    begin
      { Nada mais aponta para estas pastas. }
      DelTree(Dados + '\Aplicados', True, True, True);
      DelTree(Dados + '\Originais', True, True, True);
      DeleteFile(Dados + '\historico.db');
      DeleteFile(Dados + '\historico.db-wal');
      DeleteFile(Dados + '\historico.db-shm');
    end;
  end;
  DelTree(Dados + '\Cache', True, True, True);
  DelTree(Dados + '\Atualizacoes', True, True, True);
  if not UninstallSilent then
    if DirExists(Dados + '\Biblioteca') then
      if MsgBox(CustomMessage('Biblioteca'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      begin
        DelTree(Dados + '\Biblioteca', True, True, True);
        DelTree(Dados + '\Registros', True, True, True);
        DeleteFile(Dados + '\configuracoes.json');
        RemoveDir(Dados);
      end;
end;
