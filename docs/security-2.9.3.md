# Solo Mangás 2.9.3 — correções de segurança

Versão de teste local. **Não publicada** no site, no GitHub nem nas releases.

## O que mudou

### Conta e transporte

- O login só é gravado depois de o servidor confirmar o token em `/me`.
  Token inválido, expirado ou resposta diferente de 200 não viram sessão
  (`src/Shared/MangeekApi.cs`).
- Limite de 6 tentativas de login por minuto no cliente.
- A URL de consentimento do Google é validada por esquema e host
  (`https://accounts.google.com`), não por prefixo de texto.
- A base da API ficou configurável em **Configurações > Segurança**.
  Quando o servidor oferecer TLS, troque para `https://...` sem recompilar.
- A opção **Exigir HTTPS para a conta** bloqueia o envio do token enquanto a
  base for `http://`. O servidor atual do Mangeek não responde na porta 443,
  então essa opção fica desligada por padrão para o app continuar funcionando.
- A tela de login avisa quando a conexão não usa TLS.

### Sessão local

- `%APPDATA%\MangeekPC\session.json` passou a ser criptografado com DPAPI
  (escopo do usuário). O arquivo antigo em texto puro é lido uma vez e
  regravado criptografado (`src/Shared/SessionStore.cs`).
- O formato novo começa com `DPAPI1:` e não contém o JWT em claro.

### Atualizações

- Manifesto e executável só são aceitos por **HTTPS**. `http://` é recusado.
- O manifesto precisa de `update.json.sig` (RSA-2048/SHA-256/PKCS#1). Sem
  assinatura válida, a atualização é recusada antes de qualquer download.
- O SHA-256 do executável é obrigatório e sempre conferido.
- `--apply-update` só substitui um `.exe` existente cujo `ProductName` seja
  `Solo Mangás` (ou `OriginalFilename` `SoloMangas.exe`). Qualquer outro alvo
  é recusado e registrado em `%TEMP%\SoloMangas-update\alvo-recusado.txt`.

### Entradas locais

- Backup importado: limite de 20 MB, 5.000 favoritos/histórico, 20.000 lidos,
  2.000 buscas e 20.000 posições.
- "Abrir site" só aceita `http(s)`; `file:`, `ms-*`, UNC e outros esquemas
  são recusados.
- Imagens baixadas: teto de 64 MB por arquivo e recusa de AVIF acima de
  20.000 px em qualquer dimensão.

## O que ainda depende do servidor

Estes itens não podem ser corrigidos só no cliente:

1. **TLS no Mangeek.** O host `geekstations.com.br` não aceita conexão na
   porta 443. Enquanto isso, o token ainda pode ser interceptado em HTTP.
   Opções: habilitar TLS no servidor ou colocar um proxy/CDN com HTTPS na
   frente e trocar a base da API nas configurações.
2. **Rate limit e expiração do `code` OAuth** no servidor. O cliente limita
   tentativas, mas o servidor é quem precisa validar uso único e TTL.
3. **Assinatura dos webhooks de pagamento**, se houver pagamento no Mangeek.
4. **Autorização de admin, IDOR e entitlement premium** no backend.
5. **Certificado Authenticode** para o executável. Sem ele, o SmartScreen
   continua avisando.

## Como testar

1. Rode `dist\2.9.3\SoloMangas.exe`.
2. Abra **Configurações > Segurança** e confira os dois controles novos.
3. Entre com uma conta: o login só deve concluir se o `/me` responder 200.
4. Feche e abra o app: a sessão deve continuar ativa (agora criptografada).
5. Confira `%APPDATA%\MangeekPC\session.json`: deve começar com `DPAPI1:`.
6. Em **Configurações > Atualizações**, aponte para um `update.json` local
   acompanhado de `update.json.sig`; sem a assinatura, a checagem falha.

## Assinatura do manifesto

A chave privada fica fora do repositório, em
`%APPDATA%\SoloMangas\update-signing-key.dpapi` (DPAPI, escopo do usuário).

```powershell
# uma vez, se a chave não existir
.\scripts\new-update-key.ps1

# sempre que publicar um manifesto novo
.\scripts\sign-update.ps1 -Manifest .\site\update.json
```

O arquivo gerado é `site\update.json.sig` e precisa ser publicado junto do
`update.json`. A chave pública correspondente está em
`UpdateService.UpdatePublicKeyXml`.
