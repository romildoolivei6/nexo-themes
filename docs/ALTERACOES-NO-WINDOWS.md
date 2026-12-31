# Alterações no Windows

Tudo que o Nexo Themes grava fora da própria pasta. Cada valor é lido e guardado antes de mudar.

| Item | Onde | Administrador |
|---|---|---|
| Ícone de pasta | `desktop.ini` da pasta: chaves `IconResource`, `IconFile` e `IconIndex` da seção `.ShellClassInfo`. O arquivo fica oculto e de sistema, e a pasta recebe o atributo somente leitura, que é o sinal que o Explorador procura | Não |
| Documentos, Downloads, Imagens, Músicas, Vídeos e Área de Trabalho | Além do `desktop.ini`, `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID\<pasta>\DefaultIcon`, porque o Explorador ignora o `desktop.ini` nessas pastas | Não |
| Ícone de unidade | `HKCU\Software\Classes\Applications\Explorer.exe\Drives\<letra>\DefaultIcon` | Não |
| Ícone de unidade para todos | `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\DriveIcons\<letra>\DefaultIcon` e cópia do ícone em `%ProgramData%\NexoThemes\Unidades` | Sim |
| Ícones do sistema | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID\<item>\DefaultIcon` | Não |
| Ícone de atalho | O próprio `.lnk`, pela interface `IShellLink`, ou `IconFile` e `IconIndex` do `.url` | Não |
| Papel de parede | Interface `IDesktopWallpaper` | Não |
| Cursores | `HKCU\Control Panel\Cursors` e `SPI_SETCURSORS` | Não |
| Modo claro ou escuro, transparência | `HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize` | Não |
| Cor de destaque | `AccentColor`, `ColorizationColor`, `ColorizationAfterglow` e `ColorPrevalence` em `HKCU\Software\Microsoft\Windows\DWM`; `AccentPalette`, `AccentColorMenu` e `StartColorMenu` em `...\Explorer\Accent`; `AutoColorization` em `HKCU\Control Panel\Desktop` | Não |
| Abrir com o Windows (opcional) | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, valor `NexoThemes` | Não |
| Arquivos `.nexotheme` (opcional, no instalador) | `HKCU\Software\Classes\.nexotheme` e `NexoThemes.Tema` | Não |

## O que nunca é feito

- Alterar DLLs, executáveis ou arquivos em `Windows` e `Program Files`.
- Desligar o Defender, o UAC ou qualquer proteção.
- Mudar permissões de arquivos do usuário.
- Reiniciar ou substituir o Explorador.
- Instalar drivers, serviços ou tarefas em segundo plano.

O aplicativo recusa pastas do Windows, de programas e a raiz de unidades. Com um tema de contraste ativo, também não mexe nas cores.

## Como voltar ao original

- **Pelo aplicativo:** Início → Restaurar.
- **Pelo desinstalador:** ele pergunta se deve restaurar ou manter o tema.
- **Por comando:** `NexoThemes.exe --restaurar-tudo`. O código de saída é 0 quando tudo voltou.
