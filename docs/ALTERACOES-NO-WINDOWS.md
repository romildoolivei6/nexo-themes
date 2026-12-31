# Alterações no Windows

Tudo que o Nexo Themes grava fora da própria pasta. Cada valor é lido e guardado antes de mudar.

| Item | Onde | Administrador |
|---|---|---|
| Ícone de pasta | `desktop.ini` da pasta: chaves `IconResource`, `IconFile` e `IconIndex` da seção `.ShellClassInfo`. O arquivo fica oculto e de sistema, e a pasta recebe o atributo somente leitura, que é o sinal que o Explorador procura | Não |
| Documentos, Downloads, Imagens, Músicas, Vídeos e Área de Trabalho | Além do `desktop.ini`, `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID\<pasta>\DefaultIcon`, porque o Explorador ignora o `desktop.ini` nessas pastas | Não |
| Todas as pastas | `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Shell Icons`, valores `3` (fechada) e `4` (aberta), a mesma chave em `WOW6432Node` e cópia do ícone em `%ProgramData%\NexoThemes\Unidades`. Vale para todos os usuários do computador. Nada é gravado dentro das pastas | Sim |
| Contatos, Favoritos, Links, Jogos Salvos e outras pastas do perfil | `desktop.ini` da pasta, como acima | Não |
| Ícone de unidade | `HKCU\Software\Classes\Applications\Explorer.exe\Drives\<letra>\DefaultIcon` | Não |
| Ícone de unidade para todos | `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\DriveIcons\<letra>\DefaultIcon` e cópia do ícone em `%ProgramData%\NexoThemes\Unidades` | Sim |
| Ícones do sistema, Início, Galeria e nuvens como o OneDrive | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID\<item>\DefaultIcon` | Não |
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
- Substituir o Explorador, ou reabri-lo sem perguntar.
- Instalar drivers, serviços ou tarefas em segundo plano.

O aplicativo recusa pastas do Windows, de programas e a raiz de unidades. Com um tema de contraste ativo, também não mexe nas cores.

## Reabertura do Explorador

O Explorador lê o ícone padrão de pasta uma vez, quando abre. Depois de aplicar ou restaurar esse ícone, o aplicativo pergunta se pode reabri-lo. Com a confirmação, ele anota as pastas abertas, pede ao Explorador que saia, abre-o de novo e reabre as pastas. Sem ela, a mudança aparece quando o computador for reiniciado.

## Como voltar ao original

- **Pelo aplicativo:** Início → Restaurar.
- **Pelo desinstalador:** ele pergunta se deve restaurar ou manter o tema.
- **Por comando:** `NexoThemes.exe --restaurar-tudo`. O código de saída é 0 quando tudo voltou. Com `--reabrir-explorador`, o Explorador também é reaberto.
