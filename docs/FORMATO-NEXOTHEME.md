# Formato .nexotheme

Um arquivo ZIP com `manifest.json` na raiz. Versão atual do formato: **1**.

```
manifest.json
cover.jpg
icons/folder.documents.ico
wallpapers/01.jpg
cursors/arrow.cur
```

## Manifesto

| Campo | Conteúdo |
|---|---|
| `formatVersion` | Versão do formato. Uma versão maior que a suportada é recusada com aviso próprio |
| `minAppVersion` | Menor versão do Nexo Themes que abre o tema |
| `id`, `name`, `description`, `author`, `version`, `createdAt` | Metadados |
| `license` | `name`, `url` e `notes` |
| `cover` | Imagem de capa |
| `artStyle`, `palette` | Estilo e cores usados para redesenhar ícones |
| `icons` | Posição → arquivo `.ico` |
| `shortcutTiles` | Se o tema oferece moldura para atalhos |
| `wallpapers`, `wallpaperPosition`, `slideshowMinutes` | Uma imagem ou apresentação de slides |
| `cursors` | `name` e `files`: papel → `.cur` ou `.ani` |
| `appearance` | `apps`, `system`, `accent`, `transparency`, `accentOnTitleBars`, `accentOnTaskbar`. Campo ausente significa não alterar |
| `files` | Lista obrigatória com `path`, `size` e `sha256` de cada arquivo |

**Posições de ícone:** `folder.generic`, `folder.documents`, `folder.downloads`, `folder.pictures`, `folder.music`, `folder.videos`, `folder.desktop`, `folder.projects`, `folder.work`, `drive.system`, `drive.ssd`, `drive.hdd`, `drive.external`, `drive.usb`, `drive.network`, `system.thispc`, `system.recycle.empty`, `system.recycle.full`, `system.network`, `system.userfiles`. A partir da versão 1.1: `system.home`, `system.gallery`, `system.cloud`.

**Papéis de cursor:** os nomes do Registro do Windows, como `Arrow`, `Hand`, `Wait` e `SizeNS`.

## Validação na importação

O pacote é tratado como hostil. Qualquer falha cancela a importação sem deixar arquivos.

- **Caminhos:** só relativos, com `/`, sem `..`, `:`, barras invertidas, nomes reservados ou vínculos simbólicos.
- **Tipos:** `.ico`, `.cur`, `.ani`, `.png`, `.jpg`, `.bmp`, `.webp` e `.txt`. Não há scripts, executáveis nem SVG.
- **Conteúdo:** precisa corresponder à extensão. ICO, CUR e ANI têm a estrutura inteira conferida.
- **Integridade:** tamanho e SHA-256 iguais aos do manifesto. Arquivo não declarado, repetido ou ausente é recusado.
- **Limites:** 300 MB no pacote, 600 MB extraídos, 400 arquivos, 120 megapixels por imagem e razão de compactação de até 200 vezes. A leitura para no limite, mesmo que o ZIP declare outro tamanho.

O SHA-256 detecta corrupção e adulteração parcial. Ele não prova quem criou o tema.
