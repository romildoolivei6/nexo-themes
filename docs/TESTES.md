# Testes

```powershell
dotnet test tests/NexoThemes.Tests
```

| Requisito | Onde |
|---|---|
| Aplicação de temas | `ThemeTests`, `WindowsIntegrationTests.Tema_completo_aplica_e_volta` |
| Pastas, unidades, sistema, atalhos | `WindowsIntegrationTests`: confere o ícone que o próprio Explorador resolve |
| Importação e exportação | `PackageTests` |
| Restauração, desfazer, mudança externa | `EngineTests` |
| Lote | `Lote_de_120_pastas` |
| Permissões administrativas | `Unidade_para_todos_os_usuarios`, `Processo_elevado_recusa_argumentos_estranhos` |
| Arquivos inválidos e pacotes maliciosos | `PackageTests`, `IconTests` |
| Vários monitores | `Um_monitor_por_vez_nao_mexe_nos_outros` (lógica, com dois monitores simulados) |
| Espaços e caracteres especiais | Todos os testes usam uma pasta temporária com espaço, acento, `&` e colchetes |
| Atualização | `UpdaterTests` |
| Interrupção inesperada | `EngineTests.Queda_no_meio_*` |
| Instalação e desinstalação | Etapas "Instalar, abrir e fotografar" e "Desinstalar e conferir" do GitHub Actions |

Os testes em `Windows/` alteram o perfil do usuário e o restauram ao final. Fora do Windows, são pulados.

## Limites da verificação automática

O GitHub oferece Windows Server, não Windows 10 ou 11. O Server 2025 tem o núcleo do Windows 11 24H2. O Server 2022 é anterior ao Windows 11 e serve de aproximação para o Windows 10. Antes de uma versão pública, convém conferir em uma máquina com cada sistema:

- dois monitores com imagens diferentes e apresentação de slides;
- pendrive e unidade de rede;
- confirmação do UAC no ícone para todos os usuários;
- mudança de claro para escuro com aplicativos abertos;
- desinstalação com as respostas Sim e Não.
