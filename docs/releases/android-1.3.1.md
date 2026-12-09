# Solo Mangás Android 1.3.1

O Mangeek volta ao APK, na posição 01 — ele nunca esteve fora do ar; a medição que o tirou de lá estava errada.

## O erro

A primeira medição de 09/12/2026 testou `https://geekstations.com.br` (porta 443
fechada, e o adaptador usa `http://`) e a rota sem a assinatura que o app original
gera (`{"error":"Not Found","statusCode":404}`).

Com nonce e `md5("M<" + nonce + "#MANG33K>D")` na URL, como o `MangeekApi.kt` já
fazia, a `GET /api/v2/pt/home/{nonce}/{key}` devolve **126.249 B** com 9
categorias, 12 `tops`, 10 `trending`, 12 `news` e 12 obras em leitura. A ficha
traz a lista de capítulos junto: 1.055 capítulos na obra medida.

## O que muda no APK

- **14 fontes**, com o Mangeek em 01 e o Better Mangá em 02. As seis +18 continuam
  no fim e só aparecem com o modo +18 ligado.
- Home do Mangeek monta as seções a partir da resposta da `/home` (banner, tops,
  trending, news, lendo) — a rota já entrega tudo numa chamada, então é a home mais
  barata do app: ~520 ms de servidor.
- Quem tinha `suki` salvo como última fonte cai na primeira fonte visível, que
  agora é o Mangeek. Quem tinha `mangeek` salvo volta a ele.
- Nada mais muda: leitor, favoritos, histórico, download e o `store.json` são os
  mesmos da 1.3.0.

## Instalação

`versionCode 9`. Instala por cima da 1.3.0 e preserva favoritos, histórico e
posições de leitura. Assinado com o mesmo certificado das versões anteriores
(`08A739CFA76E1ED386C209D09545D87AE2322D787F9599F977E30CE737AF12C8`, conferido no
`keystore.properties`/`solo-mangas.jks`), então o Android aceita a atualização sem
desinstalar.

## Ficha do arquivo

| Campo | Valor |
|---|---|
| Arquivo | `Solo-Mangas-1.3.1-android.apk` |
| Tamanho | 3.856.182 bytes |
| SHA-256 | `86C7138BE84EF4FE5D42DC6DD3545FE6FDA4F3BBF78F4EC605FF2C094A52B305` |
| Build | `assembleRelease`, 28m03s, exit 0 |
| Prova da ordem | bytecode do release: `new MangeekSource` no offset 18, `new BetterMangaSource` no 35 |
