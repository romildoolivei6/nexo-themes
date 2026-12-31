# Arquitetura

C# e .NET 10, WPF com MVVM. Sem framework de interface: os estilos ficam em `src/NexoThemes.UI/Styles`.

```
UI ──► ThemeEngine ──► IconManager ──► Infrastructure ──► Core
 ├───► Backup ─────────────────────────────────────────────►│
 ├───► WindowsIntegration ─────────────────────────────────►│
 └───► Updater ────────────────────────────────────────────►│
```

| Módulo | Responsabilidade |
|---|---|
| `Core` | Modelos, contratos (`IChangeProvider`, `IChangeJournal`, `IImageRenderer`), tradução |
| `Infrastructure` | Pastas, configurações em JSON, SQLite do Windows, registro local |
| `Backup` | `PersonalizationEngine`: único caminho que altera o Windows. Backup da biblioteca |
| `IconManager` | ICO, CUR e ANI, conversão com Skia, validação de SVG, biblioteca de ícones |
| `ThemeEngine` | Arte dos temas, pacote `.nexotheme`, bibliotecas, `ThemePlanner` |
| `WindowsIntegration` | Um provedor por tipo de alteração, consultas ao sistema, processo elevado |
| `Updater` | Consulta ao GitHub Releases, assinatura e download |
| `UI` | Telas, controles e composição dos serviços |
| `Installer` | Script do Inno Setup |

## Como uma alteração acontece

1. A tela pede ao `ThemePlanner` uma lista de `ChangeRequest`. Ele copia os arquivos para `Aplicados`, com nome derivado do conteúdo.
2. O motor percorre a lista. Para cada item: captura o estado, grava no diário, aplica e confirma.
3. Se um item falha, só ele é desfeito, e o lote continua.
4. No fim, o Explorador é avisado uma única vez.

## Diário

`%LOCALAPPDATA%\NexoThemes\historico.db`, em SQLite com sincronização completa em disco.

- `original`: o primeiro estado de cada alvo, antes de qualquer contato com o aplicativo. A restauração completa usa esta tabela.
- `operacao` e `mudanca`: histórico, com o estado anterior e o posterior. Desfazer usa estas tabelas.

Uma operação que ficou em andamento indica queda. Na abertura seguinte, a janela oferece desfazer ou manter.

Ao restaurar, o valor atual é comparado com o que o aplicativo deixou. Se alguém o mudou por fora, ele é mantido e a tela oferece forçar.

## Onde ficam os dados

| Pasta em `%LOCALAPPDATA%\NexoThemes` | Conteúdo |
|---|---|
| `Aplicados` | Arquivos que o Windows está usando |
| `Originais` | Cópias de papéis de parede e ícones originais |
| `Biblioteca` | Temas, ícones, imagens e cursores do usuário. Pode ser movida |
| `Cache` | Arte gerada dos temas; pode ser apagada |
| `Registros` | Registro local, apagado após 14 dias |

Na versão portátil, a biblioteca e as configurações ficam em `Dados`, ao lado do executável. `Aplicados` e o diário continuam no computador, porque dizem respeito a ele.

## Decisões

- **SQLite do Windows:** `winsqlite3.dll` existe em todo Windows 10 e 11, então não há biblioteca nativa extra.
- **Skia:** garante SVG e WebP em qualquer instalação, sem depender de codecs da Microsoft Store.
- **Arte por código:** os ícones são SVG gerados por estilo e paleta. É isso que permite trocar a cor de uma pasta.
- **Elevação:** o aplicativo roda sem administrador. Só o ícone padrão de pasta e o ícone de unidade para todos os usuários abrem um processo elevado, que aceita quatro comandos fixos e valida os argumentos.
- **Tradução:** o texto em português é a própria chave. O inglês está em `src/NexoThemes.Core/Localization/en-US.json`, e um teste acusa qualquer texto sem tradução.
