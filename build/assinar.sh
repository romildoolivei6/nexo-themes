#!/usr/bin/env bash
# Gera atualizacao.json e a assinatura que o aplicativo confere antes de instalar uma versão nova.
# Uso: CHAVE=/caminho/chave.pem build/assinar.sh artifacts 1.0.0
set -euo pipefail
pasta="$1"; versao="$2"; arquivo=NexoThemesSetup.exe
tamanho=$(wc -c < "$pasta/$arquivo" | tr -d ' ')
hash=$(sha256sum "$pasta/$arquivo" | cut -d' ' -f1)
printf '{"version":"%s","file":"%s","size":%s,"sha256":"%s"}' "$versao" "$arquivo" "$tamanho" "$hash" > "$pasta/atualizacao.json"
openssl dgst -sha256 -sign "$CHAVE" "$pasta/atualizacao.json" | base64 | tr -d '\r\n' > "$pasta/atualizacao.json.sig"
echo "Assinado: $arquivo $versao"
