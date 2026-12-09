# Fontes

Todas as fontes implementam o mesmo contrato (`ISource`) e devolvem modelos
normalizados (`Manga`, `Chapter`, `PageSet`). A interface nunca conhece detalhes
de HTML ou de API: cada adaptador resolve catálogo, busca, gêneros, obra,
capítulos e páginas.

## Contrato

```csharp
public interface ISource
{
    string Key { get; }
    string Name { get; }
    bool SupportsLogin { get; }
    bool AdultOnly { get; }

    Task<CatalogResult> CatalogAsync(SourceQuery query);
    Task<Manga> MangaAsync(string id, bool adult);
    Task<List<Chapter>> ChaptersAsync(string id);
    Task<PageSet> PagesAsync(string token, bool adult);
    Task<List<string>> GenresAsync();
}
```

- `CatalogAsync` recebe página, limite, termo de busca, gênero e o modo adulto.
- `PagesAsync` recebe um token opaco (id do capítulo, URL ou slug) definido pelo
  próprio adaptador.
- `AdultOnly` mantém a fonte fora da lista até o modo +18 ser ligado.

## Estado em 09/12/2026

Medição com os adaptadores reais (`tests/SourceBench`), sem cache, uma
requisição de catálogo por fonte, limite de 40 s por passo.

| # | Fonte | Chave | Acesso | Catálogo | Obras |
|---|---|---|---|---|---|
| 01 | **Better Mangá** | `bettermanga` | API JSON aberta | 1,2–2,0 s | 1.024 |
| 02 | **Manhastro** | `manhastro` | API JSON | 0,58 s | 42.204 |
| 03 | **MangaDex** | `mangadex` | API JSON + TLS próprio | 2,9 s | pt-br |
| 04 | **MangaFlix** | `mangaflix` | HTML + API | 2,9 s | — |
| 05 | **MangaLivre** | `mangalivre` | WordPress | 0,59 s | — |
| 06 | **GoMangas** | `gomangas` | SSR (RSC) | 0,77 s | — |
| 07 | **RebManga** | `rebmanga` | WordPress | **15,4 s** (40 s no pior caso) | — |
| 08 | **Hanami Heaven** | `hanami` | Madara/WordPress | 2,9 s | — |
| 09 | **HQ Brasa** | `hqbrasa` | HTML + CDN | 1,6 s | — |
| 10 | **Melhor Hentai** | `melhorhentai` | HTML | 1,5 s | — |
| 11 | **Tia Manhwa** | `tiamanhwa` | Madara/WordPress | 0,46 s | — |
| 12 | **HQ Desejo** | `hqdesejo` | HTML + CDN | 0,66 s | — |

Mediana 1,6 s; média 2,7 s. As fontes 8 a 12 são exclusivamente +18 e só
aparecem com o modo adulto ligado.

O RebManga é lento no **site**, não no código: a home tem ~140 KB e o servidor
levou de 15 s a mais de 40 s entre duas execuções. Por isso a tela inicial mostra
um cronômetro depois de 0,8 s e oferece "Próxima fonte" depois de 4 s — o ganho
nessa fonte é de percepção e de saída, não de velocidade.

## Fontes incluídas

### Better Mangá (`BetterMangaSource`)

- API JSON aberta em `bettermanga.net/api`, com as próprias rotas publicadas em
  `/api/rotas`:
  - `GET /api/obras?limite=1..50&pagina=N&busca=termo&formato=Shoujo`
  - `GET /api/obras/{slug}` — ficha + lista de capítulos
  - `GET /api/obras/{slug}/capitulos/{n}/{nome}` — páginas ou texto
- 1.026 obras em 09/12/2026 (o total cresce durante o dia), 141 gêneros distintos
  por obra. O servidor **não** filtra por gênero: o parâmetro aceito é `formato`.
  Medido hoje: só 10 formatos têm obra — Shoujo (240), Yaoi (61), Yuri (3),
  Manga (246), Manhwa (108), Manhua (32), Webtoon (7), Comic (185), Novel (39) e
  Hentai (71). **Shounen, Seinen e Josei retornam `total: 0`** e não deveriam
  virar chip de filtro.
  - Corrigido no desktop 2.12.1 e já fora do APK 1.3.0: `GenresAsync` e a
    validação do `formato` usam a mesma lista de 10, então não existe chip que
    abra catálogo vazio.
- O catálogo vem ordenado por atualização e é dominado por Shoujo: as duas
  primeiras páginas (100 obras) eram todas Shoujo em 09/12/2026. Por isso a home
  do Android consulta cada formato com `formato=` em paralelo, em vez de fatiar
  a lista.
- Obras com `classificacao` 18 existem no catálogo, mas o site não entrega as
  páginas pela API ("lidas no site, com conta"). O adaptador mantém essas obras
  fora da lista com o modo +18 desligado e, ao abrir um capítulo, mostra o aviso
  do próprio site em vez de uma tela vazia.
- Capas e páginas vêm de `cdn.mediocrescan.com`, que responde 200 com ou sem
  `Referer`. O app manda `https://bettermanga.net/`, igual ao desktop.
- A ficha guarda `título`, `sinopse`, `situação`, `nota`, `capa`, `banner`,
  `autor`, `artista` e `títulos alternativos`.

### Manhastro (`ManhastroSource`)

- API pública `api.manhastro.net`.
- Catálogo paginado, ordenação, busca, detalhe, capítulos e páginas.
- Escopo `/adulta` para o modo +18.
- A API limita a 100 itens por página e aplica 429 acima de ~1 req/s; o cliente
  tem fila serial com intervalo mínimo de 900 ms e recuo progressivo. O tempo
  cai de ~7 s (com retry) para 0,58 s quando a janela de rate-limit está livre.
- A lista de gêneros é montada apenas com valores que retornam obras (46).

### MangaDex (`MangaDexSource`)

- API pública `api.mangadex.org`, somente obras com capítulos em `pt-br`.
- A API recusa User-Agent de navegador; o app aplica o UA de cliente por requisição.
- Cliente TLS próprio (`MangaDexHttp`) para os endpoints que exigem HTTP/2 e
  TLS 1.3 com as suites aceitas pela API.
- Requisições espaçadas (≈230 ms), até três tentativas em 429/5xx e respeito ao
  `Retry-After`; catálogo e capítulos são sempre em `pt-br`, sem fallback para
  inglês.
- A variante `mangadex18` reutiliza o mesmo adaptador com o escopo adulto.

### MangaFlix (`MangaFlixSource`)

- Catálogo SSR em `mangaflix.net/br/browse` e `/br/categories/<id>?page=N`.
- Busca, detalhe, capítulos e páginas pela API pública `api.mangaflix.net/v1`
  com `selected_language=pt-BR`.
- Categorias adultas (Hentai, Bara, Adulto, +18, Maduro) ficam ocultas até o
  modo +18 ser ligado.

### MangaLivre (`MangaLivreSource`)

- Catálogo WordPress em `mangalivre.blog/manga/?ordem=popular` (paginado).
- Busca em `/?s=`; gêneros em `/genre/<slug>/page/N/`.
- Metadados na página da obra; capítulos pelo REST público
  `/wp-json/slimeread/v1/chapters/<id>?offset=N` (30 por requisição).
- O leitor lê as imagens de `/capitulo/<slug>/`.

### GoMangas (`GoMangasSource`)

- Catálogo SSR em `gomangas.com/mangas?page=N`, busca em `/busca?q=` e filtro
  de gênero em `/mangas?genre=<slug>`.
- A página da obra traz todos os capítulos num payload RSC
  (`"chapters":[["N","Capítulo N"],…]`); o detalhe usa o JSON-LD `Book` para
  capa, sinopse e gêneros.
- O leitor lê o array `"pages"` do payload e escolhe a maior variante até
  1080 px (`m750`/`m1080`) para reduzir banda sem perder legibilidade.
- Obras sem capa usam o placeholder local do card, porque a imagem "no-cover"
  do site responde 403 com o Referer do GoMangas.

### RebManga (`RebMangaSource`)

- WordPress com o tema MangaVerse em `rebmanga.com/pt`.
- Catálogo por `?page=N`, busca por `?s=`; obra em `/pt/manga/<slug>.html`;
  capítulos em `/pt/<slug>/<slug>-capitulo-N.html`.
- A página da obra mostra só os 10 capítulos mais recentes; o resto vem do
  `admin-ajax.php` do tema (`action=mangaverse_load_more`), com o nonce público
  da própria página e sem cookie.
- O nonce é reaproveitado por 8 minutos para não rebaixar a home a cada página.
- **Fonte lenta por culpa do servidor** (15–40 s para a home). O app não mascara
  isso: mostra o relógio de espera e oferece trocar de fonte.

### Fontes exclusivamente +18

| Fonte | Site | Tipo |
|---|---|---|
| **Hanami Heaven** | Madara/WordPress em português | catálogo "todas-as-obras", busca e gênero por querystring |
| **HQ Brasa** | `hqbrasa.com` | catálogo em `/lista`, busca em `/busca?q=`, imagens em CDN próprio |
| **Melhor Hentai** | `melhorhentai.com` | cada obra é um one-shot com as páginas na própria página |
| **Tia Manhwa** | `tiamanhwa.com` | Madara/WordPress em português; capítulos em `/manhwa/<slug>/capitulo-<n>/` |
| **HQ Desejo** | `hqdesexo.com` | HQs brasileiras em história única; pranchas no CDN `static.hqdesexo.com` |
| **MangaDex +18** | `api.mangadex.org` | mesma API, escopo adulto |

## Fontes que voltaram ou saíram do registro

### Mangeek (`MangeekSource`) — **de volta ao registro**, primeiro lugar

A primeira medição de 09/12/2026 estava errada em dois pontos, e os dois
escondiam uma fonte que funciona:

| O que eu testei antes | Por que deu "fora do ar" | Como o app realmente fala |
|---|---|---|
| `https://geekstations.com.br` | a porta 443 está fechada mesmo (2,5 s sem resposta) | `MangeekApi` usa `http://`, porta 80 |
| `/api/v2/pt/home` | rota sem assinatura devolve `{"error":"Not Found","statusCode":404}` | a rota é `/home/{nonce}/{md5("M<"+nonce+"#MANG33K>D")}` |

Medido de novo em 09/12/2026, com a assinatura que o app original usa:

- `GET http://geekstations.com.br/api/v2/pt/home/{nonce}/{key}` → **126.249 B
  em ~520 ms**, com 9 categorias, 12 `tops`, 10 `trending`, 12 `news` e 12 em
  leitura.
- `GET …/manga/{nonce}/86/{key}` → ficha de *Tales Of Demons and Gods*,
  **43.174 B, 1.055 capítulos**, em 183 ms.
- `SourceBench --completo`: catálogo **2.171 ms** (28 obras), ficha 356 ms,
  1.055 capítulos, 16 páginas por capítulo. É a fonte mais rápida do dia entre
  as que usam API (o Better marcou 4.389 ms).
- `geekstation.com.br` (singular) continua sem DNS — quem mudou de endereço foi
  o domínio, e ele é o plural desde sempre.
- `GET /api/v1/oauth/google/callback` devolve **403** (rota existe, falta o
  `code`), não 404: o login Google do app original continua publicado.

Consequência no app: o Mangeek declara `SupportsLogin => true`, então o botão
**Conta** volta a ser montado — é a única fonte com conta Google e sincronização
entre aparelhos. Sem login, catálogo, busca, ficha e páginas funcionam.

### Suki Mangás (`SukiSource`) — fora do ar desde 09/12/2026

Em 04/12/2026 o site cifrou as URLs de página; em 09/12/2026 não respondeu nem o
catálogo: três tentativas de 20 s sem resposta. O adaptador permanece compilado,
fora do registro.

O app migra sozinho quem tinha `suki` salvo como última fonte:
`SourceRegistry.DefaultKey` devolve a primeira fonte visível do modo atual — hoje
o Mangeek.

## Adicionar uma fonte

1. Crie `Sources/MinhaFonteSource.cs` implementando `ISource`.
2. Registre em `SourceRegistry` com uma `Key` estável (ela é gravada no
   histórico e nos favoritos).
3. Defina `AdultOnly = true` se a fonte for exclusivamente adulta.
4. Use `HttpUtil` (shared) ou `HtmlHttp` para as requisições, com User-Agent de
   navegador quando o site exigir.
5. Normalize os campos em `Manga`, `Chapter` e `PageSet`; a UI não deve precisar
   de casos especiais.
6. Prove o adaptador com `tests/SourceLive` (contrato completo contra a rede) e
   meça com `tests/SourceBench` antes de registrar.

## Limitações

- As fontes são sites públicos e podem mudar sem aviso; um adaptador quebrado
  não derruba o app, mas aquela fonte para de responder.
- Cloudflare e bloqueios regionais podem exigir ajustes no cliente HTTP.
- O app não contorna paywall, login pago ou assinatura.
- Tempo de catálogo é do site, não do código: RebManga levou 15,4 s numa medição
  e mais de 40 s na seguinte, com o mesmo binário.
