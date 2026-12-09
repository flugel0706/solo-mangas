# Fase 0 — dados verificados para o site "Registro"

Levantamento feito em 09/12/2026 a partir do código do app, dos releases e dos manifests.
Nenhuma linha desta tabela foi estimada: cada uma aponta o arquivo de origem.

## 1. As 14 fontes

Ordem do `SourceRegistry.kt` (linhas 21–39): livres primeiro, +18 depois, igual ao app desktop.

| # | Fonte | key | Tipo | Acesso | Estado em 09/12/2026 | Observação | Origem |
|---|-------|-----|------|--------|----------------------|------------|--------|
| 01 | Mangeek | `mangeek` | livre | conta Google opcional | ok | Única fonte com conta e sincronização. Sessão em `%APPDATA%\MangeekPC\session.json` | `docs/fontes.md` 33–41 |
| 02 | Manhastro | `manhastro` | livre | público | ok | API JSON `api.manhastro.net`; escopo `/adulta` no modo +18; 46 gêneros com obra | `docs/fontes.md` 43–48 |
| 03 | MangaDex | `mangadex` | livre | público | ok | Só capítulos em `pt-br`; UA de cliente; ≈230 ms entre requisições, 3 tentativas em 429/5xx | `docs/fontes.md` 50–59 |
| 04 | MangaFlix | `mangaflix` | livre | público | ok | Catálogo SSR + API pública; categorias adultas ocultas até ligar +18 | `docs/fontes.md` 61–67 |
| 05 | MangaLivre | `mangalivre` | livre | público | ok | WordPress; capítulos pelo REST `slimeread`, 30 por requisição | `docs/fontes.md` 69–75 |
| 06 | Suki Mangás | `suki` | livre | público, sem login | catálogo ok · páginas fora | O site removeu as URLs de página do JSON e passou a servir por endpoint de sessão com URLs cifradas | `docs/releases/android-1.2.0.md:22` |
| 07 | GoMangas | `gomangas` | livre | público | ok | SSR Next.js; variantes `m750`/`m1080`, teto de 1080 px | `docs/fontes.md` 87–97 |
| 08 | RebManga | `rebmanga` | livre | público | ok | Tema MangaVerse; nonce público; a sinopse do site é texto de SEO e o app não a usa | `sources/RebMangaSource.kt` 32–40 |
| 09 | Hanami Heaven | `hanami` | +18 | público | DNS filtrado nesta rede | Madara/WordPress; `ric.openbld.net` → `127.0.0.1` | `sources/HanamiSource.kt` 8–12 |
| 10 | HQ Brasa | `hqbrasa` | +18 | público | ok | `hqbrasa.com`; imagens em CDN próprio | `docs/fontes.md` 104 |
| 11 | Melhor Hentai | `melhorhentai` | +18 | público | ok | One-shot: todas as páginas na própria página | `docs/fontes.md` 105 |
| 12 | Tia Manhwa | `tiamanhwa` | +18 | público | DNS filtrado nesta rede | Madara/WordPress; paginação tinha 19 repetidas em 47 — dedupe ativo | `v2.9.8.md` verificação |
| 13 | HQ Desejo | `hqdesexo` | +18 | público | DNS filtrado nesta rede | História única, sempre 1 capítulo; pranchas em `static.hqdesexo.com` | `sources/HQDesejoSource.kt` 7–15 |
| 14 | MangaDex +18 | `mangadex18` | +18 | público | ok | Mesmo adaptador do MangaDex com escopo adulto | `docs/fontes.md` 59 |

### De onde vem o "estado"

- **Catálogo:** `docs/releases/v2.9.8.md`, seção Verificação — `all --deep` em 30/11/2026, **14/14 fontes respondendo**.
- **Páginas do Suki:** `docs/releases/android-1.2.0.md` (04/12/2026) — o site tirou os links do JSON público.
- **DNS das três +18:** a rede local devolve `127.0.0.1` para o domínio de imagem; não é falha do app. O site já documenta isso no FAQ.

A tabela do site vai carregar a data **30/11/2026** como data da varredura e **04/12/2026** como data da mudança do Suki. Nada de "sempre atualizado".

## 2. Universos — exemplo real da captura

Fonte: `site/assets/screenshots/universos.png` (tela do app 2.11.0).

- Universo: **Blue Lock**
- Cabeçalho: `4 obras · 4 relações · criado em 20/11/2026`
- Descrição no app: "Projeto Blue Lock: o programa que transforma trezentos atacantes em um único egoísta. As obras contam o mesmo universo por ângulos diferentes."
- Ordens nas abas: **Lançamento · Cronológica · Recomendada · Personalizada**
- Linha 1: `Blue Lock` — MangaLivre — selo **Principal** — "Comece por aqui"
- Linha 2: `Blue Lock: Episode Nagi` — MangaLivre — selo **Spin-off**
- Linha 3: capa visível na captura, sem selo legível no recorte

As 8 relações vêm de `docs/releases/v2.11.0.md` + `site/index.html:208`:
principal · sequência · prequel · spin-off · história paralela · alternativa · adaptação · extra.

## 3. Atalhos

### Leitor — `src/SoloMangas/Pages/ReaderPage.cs` 1307–1381

| Tecla | Ação |
|---|---|
| `F11` | Tela cheia |
| `Esc` | Sai da tela cheia; fecha a gaveta; volta |
| `C` | Abre/fecha a gaveta de capítulos |
| `M` | Alterna contínuo ↔ página a página |
| `←` / `→` | Página anterior / próxima |
| `PageDown` · `Space` | Avança 0,88 de tela |
| `PageUp` | Volta 0,88 de tela |
| `Home` | Início do capítulo |
| `End` | Fim do capítulo |

### Janela — `src/SoloMangas/MainWindow.cs` 415–455

| Tecla | Ação |
|---|---|
| `F11` | Tela cheia |
| `Esc` | Sai da tela cheia |
| `Alt`+`←` | Voltar |
| `Ctrl`+`F` / `Ctrl`+`K` | Catálogo com a busca focada |
| `Ctrl`+`H` | Histórico |
| `Ctrl`+`,` / `Ctrl`+`?` | Configurações |

## 4. Changelog — quatro versões

| Versão | Data | Assunto | Verificação publicada |
|---|---|---|---|
| 2.11.0 | 04/12/2026 | Universos, relações e ordem de leitura | `66` asserções no `StoreTests`, `--selftest` com 11 telas, build 0 avisos |
| 2.10.0 | 04/12/2026 | Novidades nos favoritos, coleções, filtros, tema Azul marinho | `27` asserções novas; teste ponta a ponta contra o MangaLivre com **13 capítulos novos** |
| 2.9.9 | 30/11/2026 | `update.json.sig` publicado, manifesto assinado | Manifesto de 943 bytes e assinatura de 256 bytes verificados com a chave pública embutida |
| 2.9.8 | 30/11/2026 | Repetição de obras, `store.json` atômico, `crash.log`, circuit breaker de imagens | `all --deep` com 14/14 fontes; paginação 60/0, 81/0, 84/0, 75/0… |

## 5. Ficha de download — dos manifests

| Campo | Windows | Android |
|---|---|---|
| Versão | 2.11.0 | 1.2.0 (versionCode 7) |
| Arquivo | `Solo-Mangas-2.11.0.exe` | `Solo-Mangas-1.2.0-android.apk` |
| Tamanho | 83.893.219 bytes | 3.856.182 bytes |
| SHA-256 | `579CD063AF29BAD0C59286E1929A59BEF7FA734CE7F0FC4C2D79C997644C6912` | `1A33E6226318B7157643C7FFC211B630AF31015C34DD4502DEBB262CD06219CF` |
| Requisitos | Windows 10/11, x64 | Android 7.0+, universal |
| Origem | `site/update.json` | `site/update-android.json` |

Nota: o executável de 2.11.0 é **83,9 MB**, não os 83,9 MB arredondados de outra versão. O site atual já publica 83.893.219 bytes.

## 6. `store.json` — o que a página pode afirmar

Campos confirmados em `src/SoloMangas/LocalStore.cs`: favoritos, histórico, buscas, coleções e itens de universo. A gravação passou a `File.Replace` com backup na 2.9.8 (`store.json` atômico). Isso permite a frase "o `store.json` é gravado de forma atômica, com backup" — e nada além disso.

## 7. O que NÃO será afirmado

- Número de usuários, downloads ou estrelas.
- Tempo de abertura medido em máquina de terceiro.
- "Funciona em todas as redes" — o próprio app documenta o bloqueio por DNS.
- "Suki completo" — as páginas estão fora desde 04/12/2026.
- Qualquer data de verificação posterior a 30/11/2026 para as 14 fontes.
