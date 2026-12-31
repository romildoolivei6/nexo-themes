<p><img src="assets/logo.svg" width="88" alt=""></p>

# Nexo Themes

Personalização visual para Windows 10 e 11: ícones, papéis de parede, cursores e cores, com tudo reversível.

O aplicativo usa apenas mecanismos do próprio Windows. Não troca DLLs, não substitui o Explorador, não roda em segundo plano e não precisa de internet nem de conta.

![Windows com o tema Aurora aplicado](docs/capturas/windows-aurora.jpg)

| | |
|---|---|
| ![Início](docs/capturas/inicio.jpg) | ![Temas](docs/capturas/temas.jpg) |
| ![Comparação antes e depois](docs/capturas/tema.jpg) | ![Pastas](docs/capturas/pastas.jpg) |
| ![Ícones](docs/capturas/icones.jpg) | ![Restauração](docs/capturas/restauracao.jpg) |

As imagens são do aplicativo em execução. [Mais telas](docs/capturas).

## O que faz

- **Todas as pastas:** cada tema troca o ícone padrão de pasta do Windows, em qualquer disco ou rede.
- **Pastas escolhidas:** estilo, cor e símbolo próprios, em uma ou em centenas de pastas.
- **Discos e unidades:** ícone próprio por letra.
- **Sistema e atalhos:** Este Computador, Lixeira, Rede, Início, Galeria, OneDrive, Arquivos do usuário e atalhos da área de trabalho.
- **Papéis de parede:** por monitor, em coleções ou em apresentação de slides.
- **Cursores:** 12 conjuntos prontos ou os seus arquivos CUR e ANI.
- **Cores:** claro ou escuro, destaque e transparência.
- **Temas:** 12 incluídos, editor completo e troca por arquivo `.nexotheme`. Aplique só as partes que quiser.
- **Restauração:** o estado original é guardado antes de cada mudança.

## Instalar

Baixe em [Releases](https://github.com/romildoolivei6/nexo-themes/releases/latest).

Requisitos: Windows 10 versão 1809 ou mais novo, ou Windows 11, em 64 bits.

| Arquivo | Para quê |
|---|---|
| `NexoThemesSetup.exe` | Instalação no perfil do usuário, sem administrador |
| `NexoThemes-Portatil.zip` | Extraia e abra `NexoThemes.exe`; a biblioteca fica na mesma pasta |

O instalador ainda não tem certificado de assinatura de código. Por isso o SmartScreen pode mostrar um aviso na primeira execução.

## Limitações do Windows

- O ícone de uma unidade acompanha a letra, não o dispositivo.
- O Windows não oferece API pública para o tema claro ou escuro e a cor de destaque. O aplicativo grava as mesmas preferências que a tela Configurações → Cores grava. Algumas partes do sistema podem só acompanhar depois de sair e entrar na conta.
- Se o fundo original era o Destaque do Windows (Spotlight), a restauração devolve a última imagem, mas a rotação precisa ser religada em Configurações.
- Atalhos da área de trabalho pública são listados, mas não alterados.
- O ícone padrão de pasta vale para todos os usuários do computador e exige permissão de administrador. O Explorador só o lê ao abrir, por isso o aplicativo oferece reabri-lo.
- A pasta Favoritos do perfil, herdada do Internet Explorer, tem ícone fixo no Windows.
- Pastas que já têm ícone próprio, definido por você ou por outro programa, continuam com ele.
- O Explorador guarda ícones em cache; às vezes a troca aparece só depois de atualizar a pasta com F5.

A lista completa do que é alterado está em [docs/ALTERACOES-NO-WINDOWS.md](docs/ALTERACOES-NO-WINDOWS.md).

## Compilar

No Windows, com .NET SDK 10 e Inno Setup 6.3 ou mais novo:

```powershell
.\build\compilar.ps1
```

O resultado vai para `artifacts`. O GitHub Actions faz o mesmo a cada envio para `main` e ainda instala, abre, fotografa e desinstala o programa.

## Documentação

- [Arquitetura](docs/ARQUITETURA.md)
- [Alterações no Windows](docs/ALTERACOES-NO-WINDOWS.md)
- [Formato .nexotheme](docs/FORMATO-NEXOTHEME.md)
- [Testes](docs/TESTES.md)
- [Publicar uma versão](docs/PUBLICACAO.md)
- [Novidades](CHANGELOG.md)
