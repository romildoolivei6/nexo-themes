# Publicar uma versão no GitHub

## Uma única vez

1. **Tornar o repositório público.** O botão "Verificar atualizações" consulta o GitHub sem senha nem token, então só enxerga versões públicas. Para manter o código privado, publique as versões em outro repositório público e ajuste `RepositoryOwner` e `RepositoryName` em `src/NexoThemes.Core/Common/AppInfo.cs`.
2. **Cadastrar a chave de assinatura.** Em Settings → Secrets and variables → Actions, crie o segredo `NEXO_CHAVE_ATUALIZACAO` com o conteúdo inteiro do arquivo `.pem`.

Guarde o `.pem` em lugar seguro e fora do repositório. Sem ele, as cópias já instaladas não aceitam versões novas. Quem o tiver pode assinar atualizações.

### Trocar a chave

```bash
openssl ecparam -name prime256v1 -genkey -noout | openssl pkcs8 -topk8 -nocrypt -out chave.pem
openssl pkey -in chave.pem -pubout -outform DER | base64 -w0
```

O segundo comando mostra a chave pública, que vai em `PublicKey`, no arquivo `src/NexoThemes.Updater/UpdateService.cs`. Publique uma versão com a chave nova assinada pela antiga antes de abandonar a antiga.

## A cada versão

1. Atualize `Version` em `Directory.Build.props`.
2. Descreva as mudanças no `CHANGELOG.md`, em uma seção `## [x.y.z]`. Esse texto aparece no aplicativo.
3. Envie para `main` e espere a compilação passar.
4. Crie a versão, de um destes modos:
   - no GitHub, em Releases → Draft a new release, com a tag `v1.0.0`, e toque em **Publish release**;
   - ou pelo terminal: `git tag v1.0.0` e `git push origin v1.0.0`.

O GitHub Actions compila, testa, assina e anexa o instalador, a versão portátil, `atualizacao.json` e a assinatura. Leva cerca de sete minutos.

Sem o segredo da chave, os arquivos são publicados sem assinatura: servem para instalar, mas o botão "Verificar atualizações" não os oferece.

## Como o aplicativo confere

1. Lê a versão mais recente e continua só se ela for maior que a instalada.
2. Baixa `atualizacao.json` e confere a assinatura com a chave pública embutida.
3. Pede confirmação e baixa o instalador.
4. Confere tamanho e SHA-256 com o arquivo assinado. Se algo não bate, descarta o download.

## Certificado de assinatura de código

A assinatura acima protege as atualizações, mas não remove o aviso do SmartScreen. Para isso é preciso um certificado de assinatura de código emitido em nome do responsável.
