# Fase 0 — dados verificados para o site "Registro"

Levantamento de 09/12/2026 a partir do código do app, da medição das fontes e dos manifests;
atualizado em 10/12/2026 com a 2.13.0.
Nenhuma linha desta tabela foi estimada: cada uma aponta o arquivo de origem ou a execução que a produziu.

## 1. As 14 fontes do app 2.13.0

Ordem de `src/SoloMangas/SourceRegistry.cs`: livres primeiro, +18 depois.
O registro do Android é o mesmo da 1.3.1, com as 14 fontes na mesma ordem.

| # | Fonte | Chave | Tipo | Acesso | Catálogo | Estado | Observação | Origem |
|---|-------|-------|------|--------|----------|--------|------------|--------|
| 01 | Mangeek | `mangeek` | livre | API JSON assinada (`http://`) | 2,2 s | ok | 28 obras; 1.055 capítulos na ficha; 16 páginas. `/home` entrega 126.249 B em ~520 ms | `SourceBench` 09/12 · `SourceLive` |
| 02 | Better Mangá | `bettermanga` | livre | API JSON aberta | 4,4 s | ok | 27 obras na página; 51 capítulos e 127 páginas na obra aberta. Catálogo completo: 1.030 obras | `SourceBench` 09/12 · `SourceLive` 7/7 |
| 03 | Manhastro | `manhastro` | livre | API JSON | 6,0 s | ok | 100 obras; 46 gêneros com obra; 0,58 s quando a janela de limite da API está livre | `SourceBench` 09/12 |
| 04 | MangaDex | `mangadex` | livre | API JSON + TLS próprio | 5,1 s | ok | Só `pt-br`; 28 obras, 4 capítulos, 18 páginas | `SourceBench` 09/12 |
| 05 | MangaFlix | `mangaflix` | livre | HTML + API | 3,8 s | ok | 24 obras, 3.863 capítulos na ficha, 6 páginas | `SourceBench` 09/12 |
| 06 | MangaLivre | `mangalivre` | livre | WordPress | 0,61 s | ok | 24 obras; 120 capítulos; lotes de 30 | `SourceBench` 09/12 |
| 07 | GoMangas | `gomangas` | livre | SSR (RSC) | 0,97 s | ok | 28 obras; 48 capítulos; variantes até 1080 px | `SourceBench` 09/12 |
| 08 | RebManga | `rebmanga` | livre | WordPress | >40 s | lento | Passou do limite de 40 s no catálogo e a medição foi cortada | `SourceBench` 09/12 |
| 09 | Hanami Heaven | `hanami` | +18 | Madara/WordPress | 3,6 s | ok | 25 obras, 76 capítulos, 51 páginas | `SourceBench` 09/12 |
| 10 | HQ Brasa | `hqbrasa` | +18 | HTML + CDN | 2,0 s | ok | 24 obras, 1 capítulo, 61 páginas | `SourceBench` 09/12 |
| 11 | Melhor Hentai | `melhorhentai` | +18 | HTML | 1,3 s | ok | 20 obras; one-shot com as páginas na própria página (46) | `SourceBench` 09/12 |
| 12 | Tia Manhwa | `tiamanhwa` | +18 | Madara/WordPress | 0,88 s | ok | 22 obras, 40 capítulos, 21 páginas | `SourceBench` 09/12 |
| 13 | HQ Desejo | `hqdesejo` | +18 | HTML + CDN | 0,51 s | ok | 27 obras, sempre 1 capítulo; 34 páginas. A mais rápida do dia | `SourceBench` 09/12 |
| 14 | MangaDex +18 | `mangadex18` | +18 | API JSON + TLS próprio | 2,0 s | ok | Mesmo adaptador, escopo adulto: 28 obras, 45 capítulos, 19 páginas | `SourceBench --adulto` 09/12 |

**Agregado:** mediana **2,2 s** (2.171 ms), média **5,2 s** (5.243 ms), **6 de 14** acima de 3 s.

### Como o estado foi medido

- Comando: `dotnet run --project tests\SourceBench -c Release -- --completo --adulto`.
- Passos por fonte: catálogo → ficha → capítulos → páginas, com **40 s de limite por passo** e sem cache.
- Saída bruta: `docs/medicao-fontes-2026-12-09.txt` (primeira passada, 13 fontes) e `docs/medicao-fontes-2026-12-09-v2.txt` (14 fontes, 2.12.2).
- O `--adulto` existe porque as fontes exclusivamente +18 recebem `Adult = true`; sem isso o adaptador busca a lista adulta e descarta tudo na saída, e o MangaDex +18 devolvia **0 obras** por erro do próprio medidor, não da fonte.
- O `MangeekSource` voltou ao projeto de teste: `tests/SourceBench/LogStub.cs` supre o `Log` do app, que arrastava o `UpdateService` e o WPF para dentro da medição.

### O tempo é do site, não do código

Três execuções no mesmo dia, mesmo binário:

| Fonte | Execução 1 | Execução 2 | Execução 3 |
|---|---|---|---|
| Manhastro | 6,1 s | 0,73 s | 6,0 s |
| Hanami Heaven | 1,9 s | 6,3 s | 3,6 s |
| MangaLivre (ficha) | 0,65 s | 13,1 s | 0,85 s |
| RebManga | 13,7 s | 40 s (falhou) | >40 s (falhou) |

Por isso o site não promete tempo: mostra o valor de uma execução datada e, para o RebManga, a consequência visível — cronômetro a partir de 0,8 s e "Próxima fonte" a partir de 4 s.

### Fontes fora do registro em 09/12/2026

| Fonte | O que aconteceu | Estado no app |
|---|---|---|
| Mangeek | **Voltou.** A primeira medição estava errada: testei `https://` (porta 443 fechada) e a rota sem `nonce`, que devolve `{"error":"Not Found","statusCode":404}`. Em `http://` com a assinatura do app original, `/home` devolve **126.249 B** | **Registrado em 01** desde a 2.12.2 / 1.3.1 |
| Suki Mangás | Em 04/12/2026 o site cifrou as URLs de página; em 09/12/2026 três tentativas de 20 s sem resposta nem no catálogo | Fora do `SourceRegistry`; adaptador compilado |

`SourceRegistry.DefaultKey` devolve a primeira fonte visível do modo atual, então quem tinha `suki` salvo cai no Mangeek sem perder favoritos nem histórico.

## 2. Universos — exemplo real da captura

Fonte: `site/assets/screenshots/universos.png` (tela do app 2.11.0).

- Universo: **Blue Lock**
- Cabeçalho: `4 obras · 4 relações · criado em 20/11/2026`
- Descrição no app: "Projeto Blue Lock: o programa que transforma trezentos atacantes em um único egoísta. As obras contam o mesmo universo por ângulos diferentes."
- Ordens nas abas: **Lançamento · Cronológica · Recomendada · Personalizada**
- Linha 1: `Blue Lock` — MangaLivre — selo **Principal** — "Comece por aqui"
- Linha 2: `Blue Lock: Episode Nagi` — MangaLivre — selo **Spin-off**
- Linha 3: capa visível na captura, sem selo legível no recorte

As 8 relações vêm de `docs/releases/v2.11.0.md` + `site/index.html` (seção 002):
principal · sequência · prequel · spin-off · história paralela · alternativa · adaptação · extra.

## 3. Atalhos

### Leitor — `src/SoloMangas/Pages/ReaderPage.cs:1309`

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

### Janela — `src/SoloMangas/MainWindow.cs:436`

| Tecla | Ação |
|---|---|
| `F11` | Tela cheia |
| `Esc` | Sai da tela cheia |
| `Alt`+`←` | Voltar |
| `Ctrl`+`F` / `Ctrl`+`K` | Catálogo com a busca focada |
| `Ctrl`+`H` | Histórico |
| `Ctrl`+`,` / `Ctrl`+`?` | Configurações |

## 4. Changelog — sete versões

| Versão | Data | Assunto | Verificação publicada |
|---|---|---|---|
| 2.13.0 | 10/12/2026 | Universo com prova dupla: regras de título + arestas tipadas da MangaDex | `UniverseTest` 63/63 (25 regras, 17 resolver, 13 store, 8 MangaDex viva) · `--selftest` 12 telas (exit 0) · build 0 avisos · 83.919.829 bytes |
| 2.12.4 | 09/12/2026 | Universo descoberto na fonte (qualquer fonte) e índice em cartão | `UniverseTest` 19/19 (11 regras, 7 fontes vivas, 7 de junção) · `LayoutShot` com 3/3 irmãs · `--selftest` 12 telas (exit 0) · build 0 avisos |
| 2.12.3 | 09/12/2026 | Índice de capítulos vira lista de leitura: faixas de 100, trilho no ponto de retomada | `LayoutShot` no visual montado: 120 linhas de 46 px, 2 cabeças, 1 trilho · `--selftest` 12 telas (exit 0) · build 0 avisos |
| 2.12.2 | 09/12/2026 | Mangeek de volta em 01: a medição anterior estava errada | Build 0 avisos/0 erros · `--selftest` 12 telas (exit 0) · `SourceBench --completo --adulto` com **14 fontes** medidas |
| 2.12.1 | 09/12/2026 | Filtros de gênero do Better só com formato que tem obra | Build 0 avisos/0 erros · `--selftest` 12 telas (exit 0) · `SourceLive` 7/7, com a contagem por formato conferida na API |
| 2.12.0 | 09/12/2026 | Better Mangá no lugar de duas fontes fora do ar; movimento; relógio de espera | Build 0 avisos/0 erros · `--selftest` 12 telas · `MotionTest` 13 medidas · `StoreTests` todos · `SourceLive` 7/7 · `SourceBench` 13 fontes |
| 2.11.0 | 04/12/2026 | Universos, relações e ordem de leitura | `66` asserções no `StoreTests`, `--selftest` com 11 telas, build 0 avisos |
| 2.10.0 | 04/12/2026 | Novidades nos favoritos, coleções, filtros, tema Azul marinho | `27` asserções novas; teste ponta a ponta contra o MangaLivre com **13 capítulos novos** |
| 2.9.9 | 30/11/2026 | `update.json.sig` publicado, manifesto assinado | Manifesto de 943 bytes e assinatura de 256 bytes verificados com a chave pública embutida |
| 2.9.8 | 30/11/2026 | Repetição de obras, `store.json` atômico, `crash.log`, circuit breaker de imagens | `all --deep` com 14/14 fontes; paginação 60/0, 81/0, 84/0, 75/0… |

## 5. Ficha de download — dos manifests

| Campo | Windows | Android |
|---|---|---|
| Versão | 2.13.0 | 1.3.1 (versionCode 9) |
| Arquivo | `Solo-Mangas-2.13.0.exe` | `Solo-Mangas-1.3.1-android.apk` |
| Tamanho | 83.919.829 bytes | 3.856.182 bytes |
| SHA-256 | `F07089DCB890C54435F25D0D795FF4CFD5E714E0BD3334C257755BBDA0DE1AAE` | `86C7138BE84EF4FE5D42DC6DD3545FE6FDA4F3BBF78F4EC605FF2C094A52B305` |
| Requisitos | Windows 10/11, x64 | Android 7.0+, universal |
| Origem | `site/update.json` | `site/update-android.json` |

Na publicação da 2.13.0 (10/12/2026), o manifesto tem **1108 bytes** e a assinatura **344 bytes**, com SHA-256 do manifesto `1634C0E851453CDC1155130F992C9D30AE9AFFAEF9D3CFA95D1269F11EC4BF01`; na 2.12.4 eram **891 bytes** e **344 bytes**. A verificação é feita com a chave pública embutida em `UpdateService.cs` (`VerifyData` → `True`), sobre os bytes do `update.json` baixado de `solo-mangas.pages.dev`.

O APK 1.3.1 sai com as **14 fontes do PC**, na mesma ordem: Mangeek em 01, Better Mangá em 02 e as seis +18 no fim. (A 1.3.0 tinha 13 e a 1.2.0 listava 14 em outra ordem.)

## 6. `store.json` — o que a página pode afirmar

Campos confirmados em `src/SoloMangas/LocalStore.cs`: favoritos, histórico, buscas, coleções, itens de universo e preferências (tema, movimento, modo do leitor). A gravação passou a `File.Replace` com backup na 2.9.8. Isso permite a frase "o `store.json` é gravado de forma atômica, com backup" — e nada além disso.

## 7. O que NÃO será afirmado

- Número de usuários, downloads ou estrelas.
- Tempo de abertura medido em máquina de terceiro.
- "Funciona em todas as redes" — o próprio app documenta o bloqueio por DNS.
- Que o Mangeek nunca saiu do ar sem prova: ele saiu na 2.12.0 por medição errada e voltou na 2.12.2, com o número da `/home` (126.249 B) e o do `SourceBench` (2.171 ms).
- Que o Suki voltou — ele não atende nem o catálogo desde 09/12/2026.
- Tempo estável para qualquer fonte: a seção 1 mostra a mesma fonte variando de 0,47 s a 7,6 s entre execuções.
- Que o Android tem as 14 fontes sem dizer a versão — só a 1.3.1 tem; a 1.3.0 tinha 13 e a 1.2.0 listava 14 com outra ordem.
