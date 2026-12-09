# Solo Mangás 1.3.0 (Android)

O APK passa a ter as mesmas 13 fontes do PC 2.12.0, com o Better Mangá em primeiro lugar. Instalar por cima da 1.2.0 preserva favoritos, histórico, progresso e posições — mesma chave de assinatura.

## O que entra

- **Better Mangá (`bettermanga.net`)** entra como fonte 01. É a única fonte do app com API JSON aberta e documentada pelo próprio site (`/api/rotas`, com o catálogo em `/api/obras`): catálogo, busca, ficha da obra, lista de capítulos, páginas de imagem e capítulos de texto. Na última consulta o catálogo tinha **1.026 obras** e a ficha já devolve todos os capítulos na mesma resposta — 51 capítulos numa obra de teste, 8 páginas no capítulo 1.
- **Filtro por formato**: são os 10 formatos que o servidor aceita de verdade — Shoujo, Yaoi, Yuri, Manga, Manhwa, Manhua, Webtoon, Comic, Novel, Hentai. Shounen, Seinen e Josei devolvem **0 obras** na API e ficaram de fora para não abrir um catálogo vazio.
- **Novels**: capítulo que vem como texto abre no leitor de texto, com o mesmo modo de leitura contínua das outras fontes.
- **Obras +18 do Better**: aparecem no catálogo, mas o site não entrega as páginas pela API. Ao abrir o capítulo, o leitor mostra o aviso do próprio site — *"Este capítulo é lido no site, com conta."* — em vez de uma tela vazia.
- **Mangeek e Suki saem do registro**. O Mangeek não resolve em DNS desde 09/12/2026; o Suki não respondeu nem o catálogo na mesma data. Os adaptadores continuam compilados, prontos para voltar se os sites voltarem.
- **Fonte padrão dinâmica**: quem tinha `mangeek` ou `suki` salvo como última fonte cai na primeira fonte visível do modo atual (Better), sem erro. Catálogo, ficha e leitor têm o mesmo fallback quando a fonte do extra não existe mais.
- **Referer do CDN de capas e páginas**: `cdn.mediocrescan.com` recebe `https://bettermanga.net/`, igual ao desktop.

## Ajustes

- `versionCode` 8 / `versionName` 1.3.0.
- Toolbar, chips de fonte e busca por nome usam o registro novo: 13 fontes, com as seis +18 no fim.
- **Home do Better em seções**: Atualizações, Manga, Manhwa, Comic, Novel, Yaoi e, com o modo +18 ligado, Hentai. Cada seção é uma consulta `formato=` disparada em paralelo — o catálogo puro não servia, porque vem ordenado por atualização e as 100 primeiras obras eram todas Shoujo. Medido: 3,4 s no primeiro carregamento (TLS frio) e 0,6 s nas cargas seguintes.

## Limites conhecidos

- **Better +18**: catálogo, ficha e capítulos listam; as páginas ficam no site, com conta. O app repete o aviso da fonte.
- **Mangeek**: fora do ar (DNS). **Suki**: fora do ar (sem resposta em 09/12/2026).
- **Hanami Heaven, Tia Manhwa, HQ Desejo**: em rede com DNS filtrado resolvem para `127.0.0.1` e o app mostra o erro de conexão da própria fonte.

## Instalação

Baixe o APK e instale por cima da versão atual — não é preciso desinstalar. Assinado com a mesma chave de sempre (`08a739cf…af12c8`), então o Android aceita a atualização e mantém os dados.
