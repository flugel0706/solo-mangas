# Solo Mangás Android 1.3.1

O Mangeek volta ao APK, na posição 01. Ele nunca esteve fora do ar — a medição que
o tirou de lá estava errada.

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
(`08a739cf…af12c8`), então o Android aceita a atualização sem desinstalar.
